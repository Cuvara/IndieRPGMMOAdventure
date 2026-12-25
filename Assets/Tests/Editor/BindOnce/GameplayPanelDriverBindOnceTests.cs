namespace Tests.Editor.BindOnce
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Codec;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Gameplay.Content;
    using Scripts.Gameplay.Inventory;
    using Scripts.Session;
    using Scripts.UI.Gameplay;
    using Shared.GameLogic.Gameplay;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UIElements;
    using static Tests.Editor.ScriptedNetcode;

    /// <summary>
    /// <see cref="GameplayPanelDriver"/> binds the gameplay panel to one ViewModel, once (review
    /// finding on #195). Each <see cref="GameplayPanelViewModel"/> subscribes to the inventory in its
    /// constructor, so a second bind shows up as a second subscriber; the fake inventory counts them.
    /// </summary>
    public sealed class GameplayPanelDriverBindOnceTests
    {
        private const string PanelLayout = "Assets/Scripts/UI/Gameplay/Resources/GameplayPanelView.uxml";

        private sealed class CountingInventory : IInventoryService
        {
            private Action changed;

            // Derived from the delegate, like a real event: removing a handler that was never added
            // is a no-op, so a hand counter would go negative on the bound-path Dispose.
            public int Subscribers => this.changed?.GetInvocationList().Length ?? 0;

            public InventoryView Current { get; } = new InventoryView();

            public string LastError => string.Empty;

            public event Action Changed
            {
                add { this.changed += value; }
                remove { this.changed -= value; }
            }

            public UniTask<bool> RefreshAsync(CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> PickupAsync(string entityId, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> EquipAsync(string instanceId, string slot, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> UnequipAsync(string slot, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> UseAsync(string instanceId, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public void Pump()
            {
            }
        }

        private sealed class IdleInput : IGameplayInputSource
        {
            public void ReadMove(out float x, out float y)
            {
                x = 0f;
                y = 0f;
            }

            public bool JumpPressed() => false;

            public bool CastPressed() => false;

            public bool PickupPressed() => false;

            public bool InventoryTogglePressed() => false;

            public bool TryPointerPosition(out Vector2 position)
            {
                position = default;
                return false;
            }

            public bool TryAimPoint(Vector3 feet, out Vector3 aim)
            {
                aim = default;
                return false;
            }
        }

        private CountingInventory inventory;
        private GameplayPanelDriver driver;
        private VisualElement parent;
        private int viewsBuilt;
        private bool disposed;

        [SetUp]
        public void SetUp()
        {
            this.inventory = new CountingInventory();
            var client = new NetworkClient(
                FastSettings(), new ScriptedFactory(), new JsonWireCodec(), new RecordingLog(), new StubAuth());
            var backend = new BackendSettings
            {
                Value = new BackendCommandLine.Settings { MapId = "map_01", GatewayHost = "gw", GatewayPort = 1 },
            };

            this.parent = new VisualElement();
            this.viewsBuilt = 0;
            this.disposed = false;
            this.driver = new GameplayPanelDriver(
                client, new GameContentService(), backend, new IdleInput(), this.inventory)
            {
                PanelFactory = this.BuildView,
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (!this.disposed)
            {
                this.driver.Dispose();
            }
        }

        private GameplayPanelView BuildView()
        {
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PanelLayout);
            Assert.That(layout, Is.Not.Null, PanelLayout + " must exist");

            this.viewsBuilt++;
            var view = new GameplayPanelView(layout);
            this.parent.Add(view.Root);
            return view;
        }

        [Test]
        public void Start_BindsTheViewToOneViewModel()
        {
            this.driver.Start();

            Assert.That(this.viewsBuilt, Is.EqualTo(1));
            Assert.That(this.driver.View, Is.Not.Null);
            Assert.That(this.driver.View.IsBound, Is.True);
            Assert.That(this.driver.View.ViewModel, Is.SameAs(this.driver.ViewModel));
            Assert.That(this.inventory.Subscribers, Is.EqualTo(1), "one ViewModel, one inventory subscription");
            Assert.That(this.parent.childCount, Is.EqualTo(1));
        }

        [Test]
        public void Start_CalledAgain_KeepsTheFirstViewAndViewModel()
        {
            this.driver.Start();
            var view = this.driver.View;
            var viewModel = this.driver.ViewModel;

            this.driver.Start();
            this.driver.Start();

            Assert.That(this.viewsBuilt, Is.EqualTo(1), "a second Start must not build a second view");
            Assert.That(this.driver.View, Is.SameAs(view));
            Assert.That(this.driver.ViewModel, Is.SameAs(viewModel), "a second Start must not rebind the view to a new ViewModel");
            Assert.That(view.ViewModel, Is.SameAs(viewModel));
            Assert.That(this.inventory.Subscribers, Is.EqualTo(1), "an abandoned ViewModel would still hold a subscription");
            Assert.That(this.parent.childCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_NeverRebindsTheView()
        {
            this.driver.Start();
            var view = this.driver.View;
            var viewModel = this.driver.ViewModel;

            this.driver.Tick();
            this.driver.Tick();

            Assert.That(this.driver.View, Is.SameAs(view));
            Assert.That(this.driver.ViewModel, Is.SameAs(viewModel));
            Assert.That(view.ViewModel, Is.SameAs(viewModel));
            Assert.That(this.inventory.Subscribers, Is.EqualTo(1));
            Assert.That(this.viewsBuilt, Is.EqualTo(1));
        }

        [Test]
        public void Dispose_ReleasesTheBinding_AndAStartAfterItBindsNothing()
        {
            this.driver.Start();
            var view = this.driver.View;

            this.driver.Dispose();
            this.disposed = true;

            Assert.That(view.IsBound, Is.False, "dispose must unbind the view");
            Assert.That(this.driver.ViewModel, Is.Null);
            Assert.That(this.inventory.Subscribers, Is.EqualTo(0));
            Assert.That(this.parent.childCount, Is.EqualTo(0));

            this.driver.Start();

            Assert.That(this.viewsBuilt, Is.EqualTo(1), "a disposed driver must not bind again");
            Assert.That(this.driver.View, Is.Null);
            Assert.That(this.inventory.Subscribers, Is.EqualTo(0));
        }
    }
}
