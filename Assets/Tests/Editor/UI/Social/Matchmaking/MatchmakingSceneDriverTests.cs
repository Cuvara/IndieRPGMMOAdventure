namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI.Matchmaking;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>
    /// <see cref="MatchmakingSceneDriver"/>: an M press calls the matchmaking toggle, except while a
    /// text field has focus or the navigator is busy. Input and focus come through the driver's seams.
    /// </summary>
    public sealed class MatchmakingSceneDriverTests
    {
        private CountingToggle toggle;
        private BusyNavigator navigator;
        private bool pressed;
        private bool typing;
        private MatchmakingSceneDriver driver;

        [SetUp]
        public void SetUp()
        {
            this.toggle = new CountingToggle();
            this.navigator = new BusyNavigator();
            this.pressed = false;
            this.typing = false;
            this.driver = new MatchmakingSceneDriver(this.toggle, this.navigator, () => this.typing, () => this.pressed);
        }

        [Test]
        public void Press_CallsTheToggle()
        {
            this.pressed = true;

            this.driver.Tick();

            Assert.That(this.toggle.Calls, Is.EqualTo(1));
        }

        [Test]
        public void NoPress_DoesNothing()
        {
            this.driver.Tick();

            Assert.That(this.toggle.Calls, Is.EqualTo(0));
        }

        [Test]
        public void Press_WhileATextFieldHasFocus_IsSkipped()
        {
            this.pressed = true;
            this.typing = true;

            this.driver.Tick();

            Assert.That(this.toggle.Calls, Is.EqualTo(0));
        }

        [Test]
        public void Press_WhileTheNavigatorIsBusy_IsSkipped()
        {
            this.pressed = true;
            this.navigator.IsBusy = true;

            this.driver.Tick();

            Assert.That(this.toggle.Calls, Is.EqualTo(0));
        }

        [Test]
        public void EachPressedFrame_CallsTheToggleOnce()
        {
            this.pressed = true;
            this.driver.Tick();
            this.driver.Tick();

            Assert.That(this.toggle.Calls, Is.EqualTo(2));
        }

        [Test]
        public void NullDependencies_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new MatchmakingSceneDriver(null, this.navigator));
            Assert.Throws<ArgumentNullException>(() => new MatchmakingSceneDriver(this.toggle, null));
        }

        private sealed class CountingToggle : IMatchmakingScreenToggle
        {
            public int Calls;

            public void Toggle() => this.Calls++;
        }

        /// <summary>A navigator the driver only asks whether it is busy and what is on top.</summary>
        private sealed class BusyNavigator : IScreenNavigator
        {
            public int Depth => 0;

            public IUIToolkitScreenPresenter Top => null;

            public bool IsBusy { get; set; }

            public RootBackPolicy RootBackPolicy { get; set; }

            public event Action RootBackRequested
            {
                add { }
                remove { }
            }

            public event Action<IUIToolkitScreenPresenter> ScreenActivated
            {
                add { }
                remove { }
            }

            public event Action<IUIToolkitScreenPresenter> ScreenDeactivated
            {
                add { }
                remove { }
            }

            public UniTask<TPresenter> PushAsync<TPresenter>() where TPresenter : class, IUIToolkitScreenPresenter =>
                throw new NotSupportedException();

            public UniTask<TPresenter> PushAsync<TPresenter, TModel>(TModel model)
                where TPresenter : class, IUIToolkitScreenPresenter<TModel> => throw new NotSupportedException();

            public UniTask<TPresenter> ReplaceAsync<TPresenter>()
                where TPresenter : class, IUIToolkitScreenPresenter => throw new NotSupportedException();

            public UniTask<TPresenter> ReplaceAsync<TPresenter, TModel>(TModel model)
                where TPresenter : class, IUIToolkitScreenPresenter<TModel> => throw new NotSupportedException();

            public UniTask PopAsync() => throw new NotSupportedException();

            public UniTask PopToRootAsync() => throw new NotSupportedException();

            public UniTask PopAllAsync() => throw new NotSupportedException();

            public ScreenLifecycleState? StateOf<TPresenter>() where TPresenter : class, IUIToolkitScreenPresenter =>
                throw new NotSupportedException();

            public bool HandleBack() => false;
        }
    }
}
