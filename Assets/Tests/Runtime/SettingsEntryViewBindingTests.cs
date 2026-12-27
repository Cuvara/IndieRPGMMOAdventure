namespace Tests.Runtime
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Managers;
    using Cuvara.UIToolkit.TestSupport;
    using Cuvara.UIToolkit.View;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;

    /// <summary>The shipped entry and Settings screen, live bindings and real navigator.</summary>
    public sealed class SettingsEntryViewBindingTests
    {
        private const int MaxSettleFrames = 60;
        private GameObject documentObject;
        private PanelSettings panelSettings;
        private SettingsEntryView entryView;
        private ScreenNavigator navigator;
        private FakeScopeFactory scopes;
        private VisualElement root;

        [TearDown]
        public void TearDown()
        {
            this.entryView?.DestroySelf();
            this.navigator?.Dispose();
            if (this.documentObject != null) UnityEngine.Object.DestroyImmediate(this.documentObject);
            if (this.panelSettings != null) UnityEngine.Object.DestroyImmediate(this.panelSettings);
            this.entryView = null;
            this.navigator = null;
            this.documentObject = null;
            this.panelSettings = null;
            this.scopes = null;
            this.root = null;
        }

        [UnityTest]
        public IEnumerator TwoClicks_AfterTheFirstPushCompletes_KeepSettingsOpen_UntilBackIsClicked() =>
            UniTask.ToCoroutine(async () =>
            {
                var button = this.BuildBoundEntry();
                await SettleUntil(() => button.enabledInHierarchy && button.resolvedStyle.display == DisplayStyle.Flex);
                Assert.That(button.panel, Is.Not.Null, "the real entry must be in a live UIDocument");
                Assert.That(button.enabledInHierarchy, Is.True);
                Assert.That(button.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));

                LogAssert.Expect(LogType.Log, "[Settings] entry pressed: opening");
                Click(button);
                await SettleUntil(() => this.navigator.Top is SettingsViewModel && !this.navigator.IsBusy);
                Assert.That(this.navigator.Depth, Is.EqualTo(1), "one click opens Settings");
                Assert.That(this.navigator.IsBusy, Is.False, "the duplicate is delivered AFTER the push completes");
                var screen = this.navigator.Top;
                Assert.That(screen, Is.TypeOf<SettingsViewModel>());

                LogAssert.Expect(LogType.Log, "[Settings] entry pressed: ignored (already open)");
                Click(button);
                await SettleUntil(() => !this.navigator.IsBusy);
                Assert.That(this.navigator.Depth, Is.EqualTo(1));
                Assert.That(this.navigator.Top, Is.SameAs(screen), "a second click cannot toggle Settings closed");
                Assert.That(this.scopes.Created, Is.EqualTo(1), "Settings was pushed only once");
                Assert.That(this.scopes.Disposed, Is.Zero, "the duplicate must never pop Settings");

                var back = this.root.Q<Button>("close");
                Assert.That(back, Is.Not.Null, "the real Settings Back button is bound");
                Click(back);
                await SettleUntil(() => this.navigator.Depth == 0 && !this.navigator.IsBusy);
                Assert.That(this.navigator.Depth, Is.Zero, "Back returns to the HUD");
                Assert.That(this.scopes.Disposed, Is.EqualTo(1));
            });

        private Button BuildBoundEntry()
        {
            var settings = Resources.Load<PanelSettings>(SettingsEntryPoint.PanelSettingsResource);
            Assert.That(settings, Is.Not.Null);
            // Reuse the shipped theme without altering the shared Resources asset or hiding errors.
            this.panelSettings = UnityEngine.Object.Instantiate(settings);
            this.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            this.documentObject = new GameObject(nameof(SettingsEntryViewBindingTests));
            this.documentObject.SetActive(false);
            var document = this.documentObject.AddComponent<UIDocument>();
            document.panelSettings = this.panelSettings;
            this.documentObject.SetActive(true);
            this.root = document.rootVisualElement;
            Assert.That(this.root, Is.Not.Null);
            this.root.style.width = 720;
            this.root.style.height = 1600;
            this.root.pickingMode = PickingMode.Ignore;

            var layout = Resources.Load<VisualTreeAsset>(SettingsEntryView.AssetKey);
            var screenLayout = Resources.Load<VisualTreeAsset>(SettingsView.AssetKey);
            Assert.That(layout, Is.Not.Null, "Assets/UI/Settings/Resources/Settings/SettingsEntry.uxml");
            Assert.That(screenLayout, Is.Not.Null);
            var loader = new FakeVisualTreeAssetLoader();
            loader.Add(SettingsView.AssetKey, screenLayout);
            this.scopes = new FakeScopeFactory();
            this.scopes.Bind<SettingsViewModel>(() =>
                new SettingsViewModel(new SettingsModel(), new FakeSession(), new FakeRuntime()));
            var registry = new ScreenRegistry();
            registry.Register(typeof(SettingsViewModel), typeof(SettingsView), SettingsView.AssetKey, ScreenOptions.Modal);
            var show = new VisualElement { pickingMode = PickingMode.Ignore };
            var hidden = new VisualElement { pickingMode = PickingMode.Ignore };
            var overlay = new VisualElement { pickingMode = PickingMode.Ignore };
            this.root.Add(show);
            this.root.Add(hidden);
            this.root.Add(overlay);
            this.navigator = new ScreenNavigator(registry, this.scopes, new UIToolkitViewFactory(loader),
                new ViewLayers(new VisualElementViewLayer(show), new VisualElementViewLayer(hidden),
                    new VisualElementViewLayer(overlay)));

            this.entryView = new SettingsEntryView(layout);
            this.root.Add(this.entryView.Root);
            var entry = new SettingsEntryViewModel(new SettingsScreenOpener(this.navigator));
            this.entryView.Bind(entry);
            this.entryView.Show();
            entry.Refresh(true);
            return this.entryView.Root.Q<Button>("open-settings");
        }

        private static void Click(Button button)
        {
            // Same real Button.clicked route used by the GameplayPanel/Shop binding tests.
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static async UniTask SettleUntil(Func<bool> condition)
        {
            for (var i = 0; i < 3; i++) await UniTask.Yield();
            for (var i = 0; i < MaxSettleFrames && !condition(); i++) await UniTask.Yield();
        }

        private sealed class FakeSession : ISettingsSession
        {
            public bool HasSession => true;
            public UniTask LogoutAsync(CancellationToken cancellationToken) => UniTask.CompletedTask;
        }

        private sealed class FakeRuntime : ISettingsRuntime
        {
            public IReadOnlyList<string> QualityNames { get; } = new[] { "Mobile", "PC" };
            public float CurrentMasterVolume => 1f;
            public int CurrentQualityLevel => 0;
            public void ApplyMasterVolume(float masterVolume) { }
            public void ApplyQualityLevel(int qualityLevel) { }
        }
    }
}
