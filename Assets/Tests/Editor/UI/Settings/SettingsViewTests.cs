namespace Tests.Editor.UI.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Theme;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEditor;
    using UnityEngine.UIElements;

    public sealed class SettingsViewTests : SettingsTestContext
    {
        private SettingsView view;

        [SetUp]
        public void SetUpView()
        {
            var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Assets/UI/Settings/Resources/Settings/Settings.uxml");
            Assert.That(asset, Is.Not.Null);
            this.view = new SettingsView(asset);
        }

        [TearDown]
        public void TearDownView() => this.view?.DestroySelf();

        [Test]
        public void RealLayout_ContainsEveryNamedElementQueriedByView()
        {
            Assert.That(this.view.Root.Q<Slider>("master-volume"), Is.Not.Null, "known-name lookup control");
            Assert.That(this.view.Root.Q<Slider>("missing-control"), Is.Null, "negative lookup control");
            Assert.That(this.view.Root.Q<RadioButtonGroup>("graphics-quality"), Is.Not.Null);
            Assert.That(this.view.Root.Q<RadioButtonGroup>("language"), Is.Not.Null);
            foreach (var name in new[] { "close", "logout", "confirm-logout", "cancel-logout" })
                Assert.That(this.view.Root.Q<Button>(name), Is.Not.Null, name);
            Assert.That(this.view.Root.Q<VisualElement>("logout-confirmation"), Is.Not.Null);
            Assert.That(this.view.Root.Q<Label>("error"), Is.Not.Null);
            Assert.That(this.view.Root.Q<Label>("busy"), Is.Not.Null);
            Assert.DoesNotThrow(() => this.view.Bind(this.ViewModel), "OnBind must resolve all of its typed queries");
        }

        [Test]
        public void AndroidQualityChoices_AppearInTheRadioButtonGroupInRuntimeOrder()
        {
            this.Runtime.QualityNames = new[] { "Mobile", "Low" };
            this.ViewModel = new SettingsViewModel(this.Model, this.Session, this.Runtime);
            this.Open();
            this.view.Bind(this.ViewModel);
            var quality = this.view.Root.Q<RadioButtonGroup>("graphics-quality");
            Assert.That(quality.choices, Is.EqualTo(new[] { "Mobile", "Low" }));
            Assert.That(quality.enabledSelf, Is.True);
        }

        [Test]
        public void TwoWayBindings_AreOnlyOnTheThreeInputValues()
        {
            this.view.Bind(this.ViewModel);
            var inputs = new HashSet<VisualElement>
            {
                this.view.Root.Q<Slider>("master-volume"),
                this.view.Root.Q<RadioButtonGroup>("graphics-quality"),
                this.view.Root.Q<RadioButtonGroup>("language"),
            };
            var twoWay = 0;
            foreach (var element in this.view.Root.Query<VisualElement>().ToList())
            foreach (var info in element.GetBindingInfos())
            {
                if (!(info.binding is DataBinding binding) || binding.bindingMode != BindingMode.TwoWay) continue;
                twoWay++;
                Assert.That(inputs.Contains(element), Is.True, element.name + " must be an input");
                Assert.That(info.bindingId.ToString(), Is.EqualTo("value"));
            }
            Assert.That(twoWay, Is.EqualTo(3), "nonzero control: all three input bindings must be discovered");
        }

        [Test]
        public void Unbind_ReleasesBindingsAndStopsCommandStateFollowingViewModel()
        {
            this.Open();
            this.view.Bind(this.ViewModel);
            var bindings = this.view.Bindings;
            var confirm = this.view.Root.Q<Button>("confirm-logout");
            Assert.That(bindings.LiveCount, Is.GreaterThan(0));
            Assert.That(confirm.enabledSelf, Is.False);
            // Command observation is synchronous even without a panel: establish that it
            // follows before unbinding, so a disconnected observer cannot pass this test.
            this.ViewModel.RequestLogout.Execute();
            Assert.That(confirm.enabledSelf, Is.True);
            this.view.Unbind();
            Assert.That(bindings.LiveCount, Is.Zero);
            Assert.That(bindings.IsDisposed, Is.True);
            Assert.That(this.view.IsBound, Is.False);
            Assert.That(this.view.Root.dataSource, Is.Null);
            foreach (var element in this.view.Root.Query<VisualElement>().ToList())
                Assert.That(element.GetBindingInfos(), Is.Empty, element.name + " retains a binding");
            this.ViewModel.CancelLogout.Execute();
            Assert.That(this.ViewModel.Logout.CanExecute, Is.False);
            Assert.That(confirm.enabledSelf, Is.True, "released command observation leaves the view unchanged");
            var volume = this.view.Root.Q<Slider>("master-volume");
            var previous = volume.value;
            this.ViewModel.MasterVolume = 0.125f;
            Assert.That(volume.value, Is.EqualTo(previous));
            Assert.DoesNotThrow(() => this.view.Unbind());
        }

        [Test]
        public void SharedTheme_SwitchesSettingsFromDarkToLightAndStopsFollowingAfterUnbind()
        {
            var light = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Assets/UI/Settings/Resources/Settings/SettingsLight.uss");
            var dark = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Assets/UI/Settings/Resources/Settings/SettingsDark.uss");
            Assert.That(light, Is.Not.Null);
            Assert.That(dark, Is.Not.Null.And.Not.SameAs(light));
            var theme = new CuvaraThemeService();
            theme.RegisterModeSheets(light, dark);
            theme.SetModeSheet(dark);
            this.view.Bind(this.ViewModel);
            var bindings = this.view.Bindings;
            var navigator = new FakeNavigator();
            using var entry = new SettingsEntryPoint(this.Session, new SettingsScreenOpener(navigator),
                new UnusedLayoutLoader(), theme, navigator, this.Model, this.Runtime);
            // Drive the actual activation hook without starting a UIDocument in EditMode.
            var flow = typeof(BaseScreenViewModel).Assembly.GetType("Cuvara.UIToolkit.Flow.IFlowDriven", true);
            flow.GetMethod("AttachView").Invoke(this.ViewModel, new object[] { this.view });
            typeof(SettingsEntryPoint).GetMethod("OnScreenActivated", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(entry, new object[] { this.ViewModel });
            Assert.That(this.view.Root.styleSheets.Contains(dark), Is.True);
            Assert.That(this.view.Root.styleSheets.Contains(light), Is.False);
            theme.SetModeSheet(light);
            Assert.That(this.view.Root.styleSheets.Contains(light), Is.True);
            Assert.That(this.view.Root.styleSheets.Contains(dark), Is.False);
            this.view.Unbind();
            Assert.That(bindings.LiveCount, Is.Zero);
            Assert.That(this.view.Root.styleSheets.Contains(light), Is.False);
            theme.SetModeSheet(dark);
            Assert.That(this.view.Root.styleSheets.Contains(dark), Is.False, "unbind must remove theme tracking");
        }

        private sealed class UnusedLayoutLoader : IVisualTreeAssetLoader
        {
            public UniTask<VisualTreeAsset> LoadAsync(string key) =>
                throw new InvalidOperationException("The theme test must not start a UI document.");
        }
    }
}
