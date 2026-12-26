namespace Tests.Editor.UI.Settings
{
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Settings;

    public sealed class SettingsScreenToggleTests : SettingsTestContext
    {
        [Test]
        public void Toggle_PushesSettingsWhenStackIsEmpty()
        {
            var navigator = new FakeNavigator();
            new SettingsScreenToggle(navigator).Toggle();
            Assert.That(navigator.Pushed, Is.EqualTo(new[] { typeof(SettingsViewModel) }));
            Assert.That(navigator.Pops, Is.Zero);
        }

        [Test]
        public void Toggle_PushesSettingsWhenAnotherScreenIsOnTop()
        {
            var navigator = new FakeNavigator { Top = new OtherScreen() };
            new SettingsScreenToggle(navigator).Toggle();
            Assert.That(navigator.Pushed, Is.EqualTo(new[] { typeof(SettingsViewModel) }));
            Assert.That(navigator.Pops, Is.Zero);
        }

        [Test]
        public void Toggle_PopsWhenSettingsIsOnTop()
        {
            var navigator = new FakeNavigator { Top = this.ViewModel };
            new SettingsScreenToggle(navigator).Toggle();
            Assert.That(navigator.Pops, Is.EqualTo(1));
            Assert.That(navigator.Pushed, Is.Empty);
        }

        [Test]
        public void Toggle_SkipsPushAndPopWhileNavigatorIsBusy()
        {
            var navigator = new FakeNavigator { IsBusy = true };
            var toggle = new SettingsScreenToggle(navigator);
            toggle.Toggle();
            navigator.Top = this.ViewModel;
            toggle.Toggle();
            Assert.That(navigator.Pushed, Is.Empty);
            Assert.That(navigator.Pops, Is.Zero);
        }

        [Test]
        public void Toggle_SkipsSecondPressDuringPushAndRecoversAfterCompletion()
        {
            var held = new UniTaskCompletionSource();
            var navigator = new FakeNavigator { Held = held };
            var toggle = new SettingsScreenToggle(navigator);
            try
            {
                toggle.Toggle();
                toggle.Toggle();
                Assert.That(navigator.Pushed.Count, Is.EqualTo(1));
            }
            finally { held.TrySetResult(); }
            navigator.Held = null;
            navigator.Top = this.ViewModel;
            toggle.Toggle();
            Assert.That(navigator.Pops, Is.EqualTo(1));
        }

        private sealed class OtherScreen : Cuvara.UIToolkit.Flow.BaseScreenViewModel { }
    }
}
