namespace Tests.Editor.Inventory
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Gameplay.Inventory;
    using Scripts.UI.Inventory;
    using VContainer;

    /// <summary>
    /// <see cref="InventoryScreenToggle"/> over a fake <see cref="IScreenNavigator"/>: the
    /// inventory key pushes the inventory screen when it is not on top, pops it when it is, and
    /// does nothing while a navigation is in flight; a failure is logged once and never thrown.
    /// Also checks that <see cref="MainSceneInstaller"/> registers the screen and the toggle.
    /// </summary>
    /// <remarks>
    /// The synchronization context is cleared so completions resume inline, on the test thread.
    /// </remarks>
    public sealed class InventoryScreenToggleTests
    {
        private SynchronizationContext saved;
        private InventoryService service;
        private InventoryViewModel inventoryScreen;
        private FakeNavigator navigator;
        private List<string> logs;
        private InventoryScreenToggle toggle;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.service = new InventoryService(new NullChannel());
            this.inventoryScreen = new InventoryViewModel(this.service, null);
            this.navigator = new FakeNavigator();
            this.logs = new List<string>();
            this.toggle = new InventoryScreenToggle(this.navigator) { Log = this.logs.Add };
        }

        [TearDown]
        public void TearDown()
        {
            this.service.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        [Test]
        public void Toggle_PushesTheInventoryScreen_WhenNoScreenIsOpen()
        {
            this.toggle.Toggle();

            Assert.That(this.navigator.Pushed, Is.EqualTo(new[] { typeof(InventoryViewModel) }));
            Assert.That(this.navigator.Pops, Is.EqualTo(0));
        }

        [Test]
        public void Toggle_PushesTheInventoryScreen_WhenAnotherScreenIsOnTop()
        {
            this.navigator.Top = new OtherScreen();

            this.toggle.Toggle();

            Assert.That(this.navigator.Pushed, Is.EqualTo(new[] { typeof(InventoryViewModel) }));
            Assert.That(this.navigator.Pops, Is.EqualTo(0));
        }

        [Test]
        public void Toggle_PopsTheInventoryScreen_WhenItIsOnTop()
        {
            this.navigator.Top = this.inventoryScreen;

            this.toggle.Toggle();

            Assert.That(this.navigator.Pops, Is.EqualTo(1));
            Assert.That(this.navigator.Pushed, Is.Empty);
        }

        [Test]
        public void Toggle_DoesNothing_WhileTheNavigatorIsBusy()
        {
            this.navigator.IsBusy = true;

            this.toggle.Toggle();
            this.navigator.Top = this.inventoryScreen;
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
            this.navigator.Top = this.inventoryScreen;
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
            Assert.That(this.logs[0], Does.Contain("did not open").And.Contain(nameof(InvalidOperationException)));
            Assert.That(this.logs[0], Does.Not.Contain("layout missing"), "the warning names the type only");
        }

        [Test]
        public void Cancellation_IsNeitherLoggedNorThrown()
        {
            this.navigator.Failure = new OperationCanceledException();

            Assert.DoesNotThrow(() => this.toggle.Toggle());

            Assert.That(this.logs, Is.Empty);
        }

        [Test]
        public void MainSceneInstaller_RegistersTheInventoryScreenAndTheToggle()
        {
            var builder = new ContainerBuilder();
            MainSceneInstaller.Install(builder);

            Assert.That(builder.Exists(typeof(InventoryViewModel), true), Is.True);
            Assert.That(builder.Exists(typeof(IInventoryScreenToggle), true), Is.True);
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

        /// <summary>A screen that is not the inventory screen.</summary>
        private sealed class OtherScreen : IUIToolkitScreenPresenter
        {
            public ScreenLifecycleState State => default;

            public ScreenOptions Options => ScreenOptions.Modal;

            public IUIToolkitView View => null;
        }

        /// <summary>A command channel that answers nothing; the toggle never sends a command.</summary>
        private sealed class NullChannel : IGameplayCommandChannel
        {
            public event Action<uint, byte[]> PushReceived
            {
                add { }
                remove { }
            }

            public UniTask<GameplayCommandResult> SendAsync(uint opcode, byte[] payload, CancellationToken cancellationToken) =>
                UniTask.FromResult(new GameplayCommandResult(true, null, null));
        }
    }
}
