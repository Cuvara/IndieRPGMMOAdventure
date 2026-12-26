namespace Tests.Runtime
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Inventory;
    using Scripts.Gameplay.Stats;
    using Scripts.UI.Gameplay;
    using Shared.GameLogic.Gameplay;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;

    /// <summary>
    /// The real <see cref="GameplayPanelView"/> over the real <c>Resources/GameplayPanelView.uxml</c>
    /// and a real <see cref="GameplayPanelViewModel"/> over a fake <see cref="IInventoryService"/>,
    /// under the real binding system: a live <see cref="UIDocument"/>, <c>SetBinding</c> paths,
    /// the virtualized inventory <see cref="ListView"/> and its <see cref="InventoryRowView"/> rows.
    /// </summary>
    /// <remarks>
    /// <para>The wiring half of the hybrid convention (docs/UI-ARCHITECTURE.md), following
    /// <see cref="HudViewBindingTests"/> and the uitoolkit package's own
    /// <c>ViewBindingsTests</c> / <c>ItemViewBindingsTests</c>. A button is clicked with a
    /// <see cref="NavigationSubmitEvent"/> — the path a gamepad or keyboard activation takes — so
    /// the test needs no pointer coordinates and no layout pass for the click itself.</para>
    /// <para>The panel loads the layout the way <c>GameplayPanelDriver</c> does
    /// (<c>Resources.Load</c>), so no Editor-only API is needed and the file is not guarded by
    /// <c>UNITY_EDITOR</c>.</para>
    /// </remarks>
    public class GameplayPanelViewBindingTests
    {
        private const string LayoutResource = "GameplayPanelView";
        private const int MaxSettleFrames = 60;

        private GameObject documentObject;
        private PanelSettings panelSettings;
        private GameplayPanelView view;
        private GameplayPanelViewModel viewModel;

        [TearDown]
        public void TearDown()
        {
            this.view?.DestroySelf();
            this.viewModel?.Dispose();
            if (this.documentObject != null) UnityEngine.Object.DestroyImmediate(this.documentObject);
            if (this.panelSettings != null) UnityEngine.Object.DestroyImmediate(this.panelSettings);

            this.view = null;
            this.viewModel = null;
            this.documentObject = null;
            this.panelSettings = null;
            LogAssert.ignoreFailingMessages = false;
        }

        private VisualElement BuildPanelRoot()
        {
            // A runtime panel with no theme style sheet logs about it; not what these tests are
            // about. Asserted here rather than in [SetUp] because [UnityTest] resets LogAssert
            // state after SetUp has already run.
            LogAssert.ignoreFailingMessages = true;

            this.panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            this.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;

            this.documentObject = new GameObject(nameof(GameplayPanelViewBindingTests));
            this.documentObject.SetActive(false);

            var uiDocument = this.documentObject.AddComponent<UIDocument>();
            uiDocument.panelSettings = this.panelSettings;

            this.documentObject.SetActive(true);

            var root = uiDocument.rootVisualElement;
            Assert.That(root, Is.Not.Null, "The UIDocument produced no root element.");

            // The view stretches to its parent, and a virtualized list only builds rows once it
            // has a size: give the panel one.
            root.style.width = 400;
            root.style.height = 600;
            return root;
        }

        private FakeInventory BuildBoundPanel(Func<string> nearestItem = null)
        {
            var root = this.BuildPanelRoot();

            var layout = Resources.Load<VisualTreeAsset>(LayoutResource);
            Assert.That(layout, Is.Not.Null, $"missing Resources/{LayoutResource}.uxml — did the gameplay panel layout move without this test following?");

            var inventory = new FakeInventory();
            this.viewModel = new GameplayPanelViewModel(inventory, null, nearestItem);
            this.view = new GameplayPanelView(layout);
            root.Add(this.view.Root);
            this.view.Show();

            // The list needs a definite height of its own; the stylesheet's flex rules are not
            // what is under test.
            this.view.GameplayInventoryList.style.height = 200;

            this.view.Bind(this.viewModel);
            return inventory;
        }

        /// <summary>Yields frames until <paramref name="condition"/> holds, so the panel's binding updater and the list's layout have run.</summary>
        private static async UniTask SettleUntil(Func<bool> condition)
        {
            for (var i = 0; i < 3; ++i) await UniTask.Yield();
            for (var i = 0; i < MaxSettleFrames && !condition(); ++i) await UniTask.Yield();
        }

        private static async UniTask Settle()
        {
            for (var i = 0; i < 3; ++i) await UniTask.Yield();
        }

        private static void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private List<string> RowCaptions() =>
            this.view.GameplayInventoryList.Query<Label>("item-label").ToList().Select(label => label.text).ToList();

        private VisualElement RowElement(string caption) =>
            this.view.GameplayInventoryList.Query<VisualElement>(className: "gameplay-panel__item").ToList()
                .FirstOrDefault(row => row.Q<Label>("item-label").text == caption);

        private static InventoryView TwoStacks()
        {
            var inventory = new InventoryView();
            inventory.Items.Add(new ItemStack { InstanceId = "bag-1", ItemId = "potion", Container = ItemContainers.Bag, Quantity = 3, BagIndex = 0 });
            inventory.Items.Add(new ItemStack { InstanceId = "worn-1", ItemId = "sword", Container = ItemContainers.Equipped, Slot = "weapon", Quantity = 1 });
            return inventory;
        }

        [UnityTest]
        public IEnumerator AssignQueries_ResolvesEveryNamedElement_OfTheCommittedUxml() => UniTask.ToCoroutine(async () =>
        {
            this.BuildBoundPanel();
            await Settle();

            // The generated half already threw in the constructor if any Require<T> failed;
            // these asserts name the elements a future edit must keep.
            Assert.That(this.view.GameplayPanel, Is.Not.Null);
            Assert.That(this.view.GameplayLevel, Is.Not.Null);
            Assert.That(this.view.GameplayMana, Is.Not.Null);
            Assert.That(this.view.GameplayStatuses, Is.Not.Null);
            Assert.That(this.view.GameplayInventory, Is.Not.Null);
            Assert.That(this.view.GameplayInventoryCaption, Is.Not.Null);
            Assert.That(this.view.GameplayInventoryList, Is.Not.Null);
            Assert.That(this.view.GameplayPickup, Is.Not.Null);
            Assert.That(this.view.GameplayRefresh, Is.Not.Null);
            Assert.That(this.view.IsBound, Is.True);
        });

        [UnityTest]
        public IEnumerator Captions_FollowTheViewModel() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel();
            await Settle();

            Assert.That(this.view.GameplayLevel.text, Is.EqualTo("Level —"));
            Assert.That(this.view.GameplayMana.text, Is.EqualTo("Mana —"));
            Assert.That(this.view.GameplayStatuses.text, Is.EqualTo("No status effects"));
            Assert.That(this.view.GameplayInventoryCaption.text, Is.EqualTo("Inventory"));

            this.viewModel.PushStats(new PlayerStatsSnapshot(true, 7, 42, "burning x2 (2.5s)"));
            inventory.Current = TwoStacks();
            inventory.LastError = "inventory_full";
            inventory.RaiseChanged();
            await Settle();

            Assert.That(this.view.GameplayLevel.text, Is.EqualTo("Level 7"), "a PushStats on the ViewModel must reach the label through the binding");
            Assert.That(this.view.GameplayMana.text, Is.EqualTo("Mana 42"));
            Assert.That(this.view.GameplayStatuses.text, Is.EqualTo("burning x2 (2.5s)"));
            Assert.That(this.view.GameplayInventoryCaption.text, Is.EqualTo("Inventory (2) — inventory_full"));
        });

        [UnityTest]
        public IEnumerator InventoryVisibility_FollowsTheViewModel_AndShowingAsksForAFreshView() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel();
            await Settle();
            Assert.That(this.view.GameplayInventory.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));

            this.viewModel.ToggleInventory();
            await Settle();

            Assert.That(this.view.GameplayInventory.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(inventory.Calls, Is.Empty, "hiding the inventory asks the server for nothing");

            this.viewModel.ToggleInventory();
            await Settle();

            Assert.That(this.view.GameplayInventory.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(inventory.Calls, Is.EqualTo(new[] { "refresh" }), "showing the inventory asks for a fresh view");
        });

        [UnityTest]
        public IEnumerator InventoryRows_AppearInTheListView_AndFollowTheViewModelList() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel();
            await Settle();
            Assert.That(this.view.GameplayInventoryList.itemsSource, Is.SameAs(this.viewModel.Rows), "the list is handed over as-is, not copied");
            Assert.That(this.RowCaptions(), Is.Empty);

            inventory.Current = TwoStacks();
            inventory.RaiseChanged();
            await SettleUntil(() => this.RowCaptions().Count >= 2);

            Assert.That(this.viewModel.Rows.Count, Is.EqualTo(2));
            Assert.That(this.view.GameplayInventoryList.itemsSource, Is.SameAs(this.viewModel.Rows), "new contents, same list instance");

            // Equipped items come first (InventoryRows.Build), the bag after.
            Assert.That(this.RowCaptions(), Is.EqualTo(new[] { "sword [weapon]", "potion x3" }));

            // A new server view with a different bag replaces the rows; the list refreshes.
            var next = new InventoryView();
            next.Items.Add(new ItemStack { InstanceId = "bag-2", ItemId = "elixir", Container = ItemContainers.Bag, Quantity = 1, BagIndex = 0 });
            inventory.Current = next;
            inventory.RaiseChanged();
            await SettleUntil(() => this.RowCaptions().SequenceEqual(new[] { "elixir" }));

            Assert.That(this.viewModel.Rows.Count, Is.EqualTo(1));
            Assert.That(this.RowCaptions(), Is.EqualTo(new[] { "elixir" }));
        });

        [UnityTest]
        public IEnumerator ARowButton_RunsTheViewModelCommand_WithThatRow() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel();
            inventory.Current = TwoStacks();
            inventory.RaiseChanged();
            await SettleUntil(() => this.RowCaptions().Count >= 2);

            // The content is unknown here (no ContentDatabase), so the bag stack is offered
            // "Use" and the worn stack "Unequip" — and only those.
            var bagRow = this.RowElement("potion x3");
            var wornRow = this.RowElement("sword [weapon]");
            Assert.That(bagRow, Is.Not.Null, "no list row shows the bag stack");
            Assert.That(wornRow, Is.Not.Null, "no list row shows the worn stack");

            Click(bagRow.Q<Button>("item-use"));
            Assert.That(inventory.Calls, Is.EqualTo(new[] { "use:bag-1" }), "the row's own stack must reach the service");

            Click(wornRow.Q<Button>("item-unequip"));
            Assert.That(inventory.Calls, Is.EqualTo(new[] { "use:bag-1", "unequip:weapon" }));

            // A row never offers what the ViewModel would refuse: the hidden buttons are not
            // the same buttons as the offered ones.
            Assert.That(bagRow.Q<Button>("item-unequip").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(wornRow.Q<Button>("item-use").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        });

        [UnityTest]
        public IEnumerator ThePickupAndRefreshButtons_RunTheViewModelCommands() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel(() => "item-entity-9");
            await Settle();

            Click(this.view.GameplayPickup);
            Click(this.view.GameplayRefresh);

            Assert.That(inventory.Calls, Is.EqualTo(new[] { "pickup:item-entity-9", "refresh" }));
        });

        [UnityTest]
        public IEnumerator PickupWithNothingInReach_ShowsItInTheCaption_AndAsksTheServerForNothing() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel(() => null);
            await Settle();

            Click(this.view.GameplayPickup);
            await Settle();

            Assert.That(inventory.Calls, Is.Empty);
            Assert.That(this.view.GameplayInventoryCaption.text, Is.EqualTo("Inventory (0) — nothing to pick up"));
        });

        [UnityTest]
        public IEnumerator Unbind_ReleasesEverything_AndTheViewStopsFollowing() => UniTask.ToCoroutine(async () =>
        {
            var inventory = this.BuildBoundPanel(() => "item-entity-9");
            this.viewModel.PushStats(new PlayerStatsSnapshot(true, 7, 42, string.Empty));
            inventory.Current = TwoStacks();
            inventory.RaiseChanged();
            await SettleUntil(() => this.RowCaptions().Count >= 2);

            var bindings = this.view.Bindings;
            var useButton = this.RowElement("potion x3").Q<Button>("item-use");
            Assert.That(bindings.LiveCount, Is.GreaterThan(0), "the view registered bindings to release");
            Assert.That(this.view.GameplayLevel.text, Is.EqualTo("Level 7"));

            this.view.Unbind();

            Assert.That(bindings.LiveCount, Is.Zero);
            Assert.That(this.view.IsBound, Is.False);
            Assert.That(this.view.Root.dataSource, Is.Null);
            Assert.That(this.view.GameplayInventoryList.itemsSource, Is.Null, "the list no longer shows the ViewModel's rows");

            // Captions: a ViewModel change no longer reaches the elements.
            this.viewModel.PushStats(new PlayerStatsSnapshot(true, 99, 1, "rooted"));
            inventory.LastError = "later_error";
            inventory.RaiseChanged();
            await Settle();

            Assert.That(this.viewModel.LevelCaption, Is.EqualTo("Level 99"), "the ViewModel itself still changes");
            Assert.That(this.view.GameplayLevel.text, Is.EqualTo("Level 7"), "an unbound view must not follow the ViewModel");
            Assert.That(this.view.GameplayStatuses.text, Is.EqualTo("No status effects"));
            Assert.That(this.view.GameplayInventoryCaption.text, Is.Not.EqualTo(this.viewModel.InventoryCaption));

            // Commands: a click on a released button reaches nothing.
            Click(this.view.GameplayPickup);
            Click(this.view.GameplayRefresh);
            Click(useButton);
            Assert.That(inventory.Calls, Is.Empty, "a released binding must not run its command");
        });

        /// <summary>The inventory service the panel talks to, recording what it was asked.</summary>
        private sealed class FakeInventory : IInventoryService
        {
            public readonly List<string> Calls = new List<string>();

            public InventoryView Current { get; set; }

            public string LastError { get; set; } = string.Empty;

            public event Action Changed;

            public void RaiseChanged() => this.Changed?.Invoke();

            public UniTask<bool> RefreshAsync(CancellationToken cancellationToken) => this.Record("refresh");

            public UniTask<bool> PickupAsync(string entityId, CancellationToken cancellationToken) => this.Record("pickup:" + entityId);

            public UniTask<bool> EquipAsync(string instanceId, string slot, CancellationToken cancellationToken) => this.Record("equip:" + instanceId + ":" + slot);

            public UniTask<bool> UnequipAsync(string slot, CancellationToken cancellationToken) => this.Record("unequip:" + slot);

            public UniTask<bool> UseAsync(string instanceId, CancellationToken cancellationToken) => this.Record("use:" + instanceId);

            public void Pump()
            {
            }

            private UniTask<bool> Record(string call)
            {
                this.Calls.Add(call);
                return UniTask.FromResult(true);
            }
        }
    }
}
