namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>
    /// <see cref="MatchmakingScreenToggle"/> over a fake <see cref="IScreenNavigator"/>: a press pushes
    /// the matchmaking screen when it is not on top, pops it when it is, and does nothing while a
    /// navigation is in flight; a failure is logged once and never thrown.
    /// </summary>
    /// <remarks>
    /// The synchronization context is cleared so completions resume inline, on the test thread.
    /// The registration of the screen and the toggle in <c>MainSceneInstaller</c> is the DI
    /// layer's and is tested there.
    /// </remarks>
    public sealed class MatchmakingScreenToggleTests
    {
        private SynchronizationContext saved;
        private MatchmakingViewModel matchmakingScreen;
        private FakeNavigator navigator;
        private List<string> logs;
        private MatchmakingScreenToggle toggle;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.matchmakingScreen = new MatchmakingViewModel(new FakeMatchmakingClient(), new FakeMatchmakingContentCatalog());
            this.navigator = new FakeNavigator();
            this.logs = new List<string>();
            this.toggle = new MatchmakingScreenToggle(this.navigator) { Log = this.logs.Add };
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        [Test]
        public void Toggle_PushesTheMatchmakingScreen_WhenNoScreenIsOpen()
        {
            this.toggle.Toggle();

            Assert.That(this.navigator.Pushed, Is.EqualTo(new[] { typeof(MatchmakingViewModel) }));
            Assert.That(this.navigator.Pops, Is.EqualTo(0));
        }

        [Test]
        public void Toggle_PushesTheMatchmakingScreen_WhenAnotherScreenIsOnTop()
        {
            this.navigator.Top = new OtherScreen();

            this.toggle.Toggle();

            Assert.That(this.navigator.Pushed, Is.EqualTo(new[] { typeof(MatchmakingViewModel) }));
            Assert.That(this.navigator.Pops, Is.EqualTo(0));
        }

        [Test]
        public void Toggle_PopsTheMatchmakingScreen_WhenItIsOnTop()
        {
            this.navigator.Top = this.matchmakingScreen;

            this.toggle.Toggle();

            Assert.That(this.navigator.Pops, Is.EqualTo(1));
            Assert.That(this.navigator.Pushed, Is.Empty);
        }

        [Test]
        public void Toggle_DoesNothing_WhileTheNavigatorIsBusy()
        {
            this.navigator.IsBusy = true;

            this.toggle.Toggle();
            this.navigator.Top = this.matchmakingScreen;
            this.toggle.Toggle();

            Assert.That(this.navigator.Pushed, Is.Empty);
            Assert.That(this.navigator.Pops, Is.EqualTo(0));
        }

        [Test]
        public void Toggle_SkipsPresses_WhileItsOwnPushIsInFlight_ThenWorksAgain()
        {
            this.navigator.Held = new UniTaskCompletionSource();

            this.toggle.Toggle();
            this.toggle.Toggle();
            Assert.That(this.navigator.Pushed.Count, Is.EqualTo(1), "a second press during the push is skipped, not queued");

            this.navigator.Held.TrySetResult();
            this.navigator.Held = null;
            this.navigator.Top = this.matchmakingScreen;
            this.toggle.Toggle();

            Assert.That(this.navigator.Pops, Is.EqualTo(1), "the next press after the push closes the screen");
        }

        [Test]
        public void Failure_IsLoggedOnce_AndNeverThrown()
        {
            this.navigator.Failure = new InvalidOperationException("layout missing");

            Assert.DoesNotThrow(() => this.toggle.Toggle());
            Assert.DoesNotThrow(() => this.toggle.Toggle());

            Assert.That(this.navigator.Pushed.Count, Is.EqualTo(2), "a failed push does not block the next press");
            Assert.That(this.logs.Count, Is.EqualTo(1));
            Assert.That(this.logs[0], Does.Contain("[Matchmaking]").And.Contain("did not open").And.Contain(nameof(InvalidOperationException)));
            Assert.That(this.logs[0], Does.Not.Contain("layout missing"), "the warning names the type only");
        }

        [Test]
        public void FailedPop_IsLoggedAsDidNotClose()
        {
            this.navigator.Top = this.matchmakingScreen;
            this.navigator.Failure = new InvalidOperationException("boom");

            Assert.DoesNotThrow(() => this.toggle.Toggle());

            Assert.That(this.logs.Count, Is.EqualTo(1));
            Assert.That(this.logs[0], Does.Contain("did not close"));
        }

        [Test]
        public void Cancellation_IsNeitherLoggedNorThrown()
        {
            this.navigator.Failure = new OperationCanceledException();

            Assert.DoesNotThrow(() => this.toggle.Toggle());

            Assert.That(this.logs, Is.Empty);
        }

        /// <summary>Records pushes and pops; each completes at once unless <see cref="Held"/> or <see cref="Failure"/> is set.</summary>
        private sealed class FakeNavigator : IScreenNavigator
        {
            public readonly List<Type> Pushed = new List<Type>();
            public int Pops;
            public UniTaskCompletionSource Held;
            public Exception Failure;

            public int Depth => this.Top == null ? 0 : 1;

            public IUIToolkitScreenPresenter Top { get; set; }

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

            public async UniTask<TPresenter> PushAsync<TPresenter>() where TPresenter : class, IUIToolkitScreenPresenter
            {
                this.Pushed.Add(typeof(TPresenter));
                await this.Complete();
                return null;
            }

            public UniTask<TPresenter> PushAsync<TPresenter, TModel>(TModel model)
                where TPresenter : class, IUIToolkitScreenPresenter<TModel> => throw new NotSupportedException();

            public UniTask<TPresenter> ReplaceAsync<TPresenter>()
                where TPresenter : class, IUIToolkitScreenPresenter => throw new NotSupportedException();

            public UniTask<TPresenter> ReplaceAsync<TPresenter, TModel>(TModel model)
                where TPresenter : class, IUIToolkitScreenPresenter<TModel> => throw new NotSupportedException();

            public async UniTask PopAsync()
            {
                this.Pops++;
                await this.Complete();
            }

            public UniTask PopToRootAsync() => throw new NotSupportedException();

            public UniTask PopAllAsync() => throw new NotSupportedException();

            public ScreenLifecycleState? StateOf<TPresenter>() where TPresenter : class, IUIToolkitScreenPresenter =>
                throw new NotSupportedException();

            public bool HandleBack() => false;

            private UniTask Complete()
            {
                if (this.Failure != null) throw this.Failure;
                return this.Held != null ? this.Held.Task : UniTask.CompletedTask;
            }
        }

        /// <summary>A screen that is not the matchmaking screen.</summary>
        private sealed class OtherScreen : IUIToolkitScreenPresenter
        {
            public ScreenLifecycleState State => default;

            public ScreenOptions Options => ScreenOptions.Modal;

            public IUIToolkitView View => null;
        }
    }
}
