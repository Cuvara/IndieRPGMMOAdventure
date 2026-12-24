namespace Tests.Editor.Inventory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Inventory;
    using Scripts.UI.Inventory;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using WireView = Shared.GameLogic.Gameplay.InventoryView;

    /// <summary>
    /// <see cref="InventoryViewModel"/> on the real <see cref="InventoryService"/> over a fake
    /// <see cref="IGameplayCommandChannel"/>, so every command is checked as the opcode and
    /// payload that would leave the client, and every row as what the server's view says.
    /// </summary>
    /// <remarks>
    /// The screen opens through <see cref="InventoryViewModel.OpenAsync"/> with a test-owned
    /// <see cref="ScreenSubscriptions"/> and token standing for the navigator's;
    /// <see cref="InventoryViewModel.Confirm"/>, <see cref="InventoryViewModel.PopScreen"/> and
    /// <see cref="InventoryViewModel.Items"/> are replaced, so no navigator, dialog or download
    /// is needed. The service announces a new view only from <c>Pump</c>, as the gameplay panel
    /// driver calls it once per frame. The synchronization context is cleared so completions
    /// resume inline, on the test thread.
    /// </remarks>
    public sealed class InventoryViewModelTests
    {
        private static readonly ContentDatabase Items = new ContentDatabase(
            new[]
            {
                new ItemDefinition("rusty_sword", "Rusty Sword", ItemSlot.Weapon, ItemRarity.Common, 1, 3, 0, 1),
                new ItemDefinition("health_potion", "Health Potion", ItemSlot.None, ItemRarity.Common, 20, 0, 0, 1),
                new ItemDefinition("leather_cap", "Leather Cap", ItemSlot.Head, ItemRarity.Common, 1, 0, 1, 1),
            },
            "test");

        private SynchronizationContext saved;
        private FakeChannel channel;
        private InventoryService service;
        private InventoryViewModel viewModel;
        private ScreenSubscriptions subscriptions;
        private CancellationTokenSource lifetime;
        private List<string> questions;
        private bool confirmAnswer;
        private int pops;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.channel = new FakeChannel();
            this.service = new InventoryService(this.channel);
            this.subscriptions = new ScreenSubscriptions();
            this.lifetime = new CancellationTokenSource();
            this.questions = new List<string>();
            this.confirmAnswer = true;
            this.pops = 0;

            this.viewModel = new InventoryViewModel(this.service, null)
            {
                Items = () => Items,
                Confirm = question =>
                {
                    this.questions.Add(question);
                    return UniTask.FromResult(this.confirmAnswer);
                },
                PopScreen = () =>
                {
                    ++this.pops;
                    return UniTask.CompletedTask;
                },
            };
        }

        [TearDown]
        public void TearDown()
        {
            this.subscriptions.Dispose();
            this.service.Dispose();
            this.lifetime.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        private static ItemStack Stack(string instance, string item, uint quantity, string container, string slot = "", uint bagIndex = 0) =>
            new ItemStack { InstanceId = instance, ItemId = item, Quantity = quantity, Container = container, Slot = slot, BagIndex = bagIndex };

        private static WireView View(params ItemStack[] stacks)
        {
            var view = new WireView();
            view.Items.AddRange(stacks);
            return view;
        }

        /// <summary>A bag of four: a worn sword, a cap, an item the content does not know, potions.</summary>
        private static WireView Bag() => View(
            Stack("p", "health_potion", 5, ItemContainers.Bag, bagIndex: 2),
            Stack("s", "rusty_sword", 1, ItemContainers.Equipped, "weapon"),
            Stack("c", "leather_cap", 1, ItemContainers.Bag, bagIndex: 0),
            Stack("m", "mystery_item", 1, ItemContainers.Bag, bagIndex: 1));

        /// <summary>Opens the screen with the server answering opcode 1 with <paramref name="view"/>, then pumps.</summary>
        private void OpenWith(WireView view)
        {
            this.channel.Next = new GameplayCommandResult(true, null, view.ToByteArray());
            var open = this.viewModel.OpenAsync(this.subscriptions, this.lifetime.Token);
            Assert.That(open.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            this.service.Pump();
            this.channel.Next = new GameplayCommandResult(true, null, null);
            this.channel.Sent.Clear();
        }

        private void Push(WireView view)
        {
            this.channel.Push(GameplayOpcodes.InventoryChanged, new InventoryChanged { View = view }.ToByteArray());
            this.service.Pump();
        }

        private InventoryRow Row(string instanceId) => this.viewModel.Rows.Single(row => row.InstanceId == instanceId);

        private uint[] Opcodes() => this.channel.Sent.Select(sent => sent.Opcode).ToArray();

        // ---- open ----

        [Test]
        public void Open_SendsExactlyOneRefresh()
        {
            Assert.That(this.channel.Sent, Is.Empty, "nothing is sent before the screen opens");

            var open = this.viewModel.OpenAsync(this.subscriptions, this.lifetime.Token);

            Assert.That(open.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.Opcodes(), Is.EqualTo(new[] { GameplayOpcodes.Inventory }));
            Assert.That(this.channel.Sent[0].Payload, Is.Empty, "InventoryRequest encodes to zero bytes");
            Assert.That(this.viewModel.Busy, Is.False, "the answer arrived");
            Assert.That(this.viewModel.Refresh.CanExecute, Is.True);
        }

        [Test]
        public void ServerView_IsRendered_InInventoryRowsOrder_WithContentNames()
        {
            this.channel.Next = new GameplayCommandResult(true, null, Bag().ToByteArray());
            this.viewModel.OpenAsync(this.subscriptions, this.lifetime.Token);

            Assert.That(this.viewModel.Rows, Is.Empty, "rows change only when the service announces the view");

            this.service.Pump();

            var expected = InventoryRows.Build(Bag(), Items).Select(row => row.InstanceId).ToArray();
            Assert.That(expected, Is.EqualTo(new[] { "s", "c", "m", "p" }), "control: equipped first, then the bag by index");
            Assert.That(this.viewModel.Rows.Select(row => row.InstanceId).ToArray(), Is.EqualTo(expected));
            Assert.That(this.viewModel.Rows.Select(row => row.Name).ToArray(), Is.EqualTo(new[] { "Rusty Sword", "Leather Cap", "mystery_item", "Health Potion" }));
            Assert.That(this.Row("p").Quantity, Is.EqualTo(5), "the server's count");
            Assert.That(this.viewModel.IsEmpty, Is.False);
            Assert.That(this.viewModel.EmptyCaption, Is.Empty);
        }

        [Test]
        public void Select_ShowsTheRowsDetails_AndItsCanFlagsDecideTheButtons()
        {
            this.OpenWith(Bag());
            Assert.That(this.viewModel.HasSelection, Is.False);
            Assert.That(this.viewModel.Use.CanExecute || this.viewModel.Equip.CanExecute || this.viewModel.Unequip.CanExecute, Is.False, "no selection, no action");

            this.viewModel.Select.Execute(this.Row("p"));
            Assert.That(this.viewModel.SelectedName, Is.EqualTo("Health Potion"));
            Assert.That(this.viewModel.SelectedItemId, Is.EqualTo("health_potion"));
            Assert.That(this.viewModel.SelectedQuantityText, Is.EqualTo("Quantity 5"));
            Assert.That(this.viewModel.SelectedSlotText, Is.EqualTo("Bag slot 3"));
            Assert.That(this.viewModel.Use.CanExecute && !this.viewModel.Equip.CanExecute && !this.viewModel.Unequip.CanExecute, Is.True);

            this.viewModel.Select.Execute(this.Row("c"));
            Assert.That(this.viewModel.SelectedSlotText, Is.EqualTo("Bag slot 1, fits head"));
            Assert.That(!this.viewModel.Use.CanExecute && this.viewModel.Equip.CanExecute && !this.viewModel.Unequip.CanExecute, Is.True);

            this.viewModel.Select.Execute(this.Row("s"));
            Assert.That(this.viewModel.SelectedSlotText, Is.EqualTo("Equipped: weapon"));
            Assert.That(!this.viewModel.Use.CanExecute && !this.viewModel.Equip.CanExecute && this.viewModel.Unequip.CanExecute, Is.True);
        }

        // ---- commands ----

        [Test]
        public void Use_SendsOneOpcode5WithTheInstanceId_OnlyAfterConfirm()
        {
            this.OpenWith(Bag());
            this.viewModel.Select.Execute(this.Row("p"));

            this.confirmAnswer = false;
            this.viewModel.Use.ExecuteAsync(CancellationToken.None);
            Assert.That(this.questions, Is.EqualTo(new[] { InventoryViewModel.UseQuestion("Health Potion") }));
            Assert.That(this.channel.Sent, Is.Empty, "a declined confirmation sends nothing");

            this.confirmAnswer = true;
            this.viewModel.Use.ExecuteAsync(CancellationToken.None);

            Assert.That(this.questions.Count, Is.EqualTo(2));
            Assert.That(this.Opcodes(), Is.EqualTo(new[] { GameplayOpcodes.UseItem }));
            Assert.That(UseItemRequest.TryRead(this.channel.Sent[0].Payload, out var use), Is.True);
            Assert.That(use.InstanceId, Is.EqualTo("p"));
        }

        [Test]
        public void EquipAndUnequip_BecomeOpcodes3And4_WithTheContentSlot()
        {
            this.OpenWith(Bag());

            this.viewModel.Select.Execute(this.Row("c"));
            this.viewModel.Equip.ExecuteAsync(CancellationToken.None);
            this.viewModel.Select.Execute(this.Row("s"));
            this.viewModel.Unequip.ExecuteAsync(CancellationToken.None);

            Assert.That(this.Opcodes(), Is.EqualTo(new[] { GameplayOpcodes.Equip, GameplayOpcodes.Unequip }));
            Assert.That(EquipRequest.TryRead(this.channel.Sent[0].Payload, out var equip), Is.True);
            Assert.That(equip.InstanceId, Is.EqualTo("c"));
            Assert.That(equip.Slot, Is.EqualTo("head"), "the item's content slot");
            Assert.That(UnequipRequest.TryRead(this.channel.Sent[1].Payload, out var unequip), Is.True);
            Assert.That(unequip.Slot, Is.EqualTo("weapon"));
            Assert.That(this.questions, Is.Empty, "only use asks first");
        }

        [Test]
        public void ARowThatDoesNotOfferAnAction_SendsNothing()
        {
            this.OpenWith(Bag());
            this.viewModel.Select.Execute(this.Row("s")); // worn: no use, no equip

            this.viewModel.Use.ExecuteAsync(CancellationToken.None);
            this.viewModel.Equip.ExecuteAsync(CancellationToken.None);

            Assert.That(this.channel.Sent, Is.Empty);
            Assert.That(this.questions, Is.Empty);
        }

        [Test]
        public void Commands_ChangeNoRow_BeforeTheServersViewArrives()
        {
            this.OpenWith(Bag());
            this.viewModel.Select.Execute(this.Row("p"));
            var before = this.viewModel.Rows.ToArray();
            var listChanges = 0;
            this.viewModel.Rows.Changed += _ => listChanges++;

            this.channel.Held = new UniTaskCompletionSource<GameplayCommandResult>();
            var run = this.viewModel.Use.ExecuteAsync(CancellationToken.None);

            Assert.That(this.Opcodes(), Is.EqualTo(new[] { GameplayOpcodes.UseItem }));
            Assert.That(this.viewModel.Busy, Is.True, "in flight");
            Assert.That(this.viewModel.Use.CanExecute || this.viewModel.Refresh.CanExecute, Is.False, "no second command while one is in flight");

            this.channel.Held.TrySetResult(new GameplayCommandResult(true, null, null));
            this.service.Pump();
            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(listChanges, Is.EqualTo(0), "the answer to use is empty; its effect is push 100");
            Assert.That(this.viewModel.Rows.ToArray(), Is.EqualTo(before));
            Assert.That(this.Row("p").Quantity, Is.EqualTo(5), "no local decrement");

            // The server's push carries the new count; the selection stays on the same stack.
            this.Push(View(
                Stack("p", "health_potion", 4, ItemContainers.Bag, bagIndex: 2),
                Stack("s", "rusty_sword", 1, ItemContainers.Equipped, "weapon"),
                Stack("c", "leather_cap", 1, ItemContainers.Bag, bagIndex: 0),
                Stack("m", "mystery_item", 1, ItemContainers.Bag, bagIndex: 1)));
            Assert.That(listChanges, Is.GreaterThan(0));
            Assert.That(this.Row("p").Quantity, Is.EqualTo(4));
            Assert.That(this.viewModel.SelectedQuantityText, Is.EqualTo("Quantity 4"));

            // The same view again does not re-feed the list.
            var changes = listChanges;
            this.Push(View(
                Stack("p", "health_potion", 4, ItemContainers.Bag, bagIndex: 2),
                Stack("s", "rusty_sword", 1, ItemContainers.Equipped, "weapon"),
                Stack("c", "leather_cap", 1, ItemContainers.Bag, bagIndex: 0),
                Stack("m", "mystery_item", 1, ItemContainers.Bag, bagIndex: 1)));
            Assert.That(listChanges, Is.EqualTo(changes));

            // A view without the stack (the last potion used) leaves nothing selected.
            this.Push(View(Stack("s", "rusty_sword", 1, ItemContainers.Equipped, "weapon")));
            Assert.That(this.viewModel.HasSelection, Is.False);
            Assert.That(this.viewModel.Rows.Count, Is.EqualTo(1));
        }

        // ---- empty state and refusals ----

        [Test]
        public void EmptyState_ForNoView_AndForAnEmptyView()
        {
            Assert.That(this.viewModel.IsEmpty, Is.True, "no view yet");
            Assert.That(this.viewModel.EmptyCaption, Is.EqualTo("Your bag is empty."));

            this.OpenWith(Bag());
            Assert.That(this.viewModel.IsEmpty, Is.False, "control: a view with stacks is not empty");
            Assert.That(this.viewModel.EmptyCaption, Is.Empty);

            // InventoryChanged without a view is "the inventory is empty".
            this.channel.Push(GameplayOpcodes.InventoryChanged, new InventoryChanged().ToByteArray());
            this.service.Pump();
            Assert.That(this.viewModel.Rows, Is.Empty);
            Assert.That(this.viewModel.IsEmpty, Is.True);
            Assert.That(this.viewModel.EmptyCaption, Is.EqualTo(InventoryViewModel.EmptyText));
        }

        [Test]
        public void Refusal_ShowsAShortLine_AndChangesNoRow()
        {
            this.OpenWith(Bag());
            this.viewModel.Select.Execute(this.Row("c"));
            Assert.That(this.viewModel.HasError, Is.False);

            this.channel.Next = new GameplayCommandResult(false, GameplayErrors.LevelTooLow, null);
            this.viewModel.Equip.ExecuteAsync(CancellationToken.None);
            this.service.Pump();

            Assert.That(this.viewModel.Error, Is.EqualTo("Your level is too low for that item."));
            Assert.That(this.viewModel.HasError, Is.True);
            Assert.That(this.Row("c").Equipped, Is.False, "a refusal changes nothing");

            this.channel.Next = new GameplayCommandResult(false, "brand_new_code", null);
            this.viewModel.Equip.ExecuteAsync(CancellationToken.None);
            this.service.Pump();
            Assert.That(this.viewModel.Error, Is.EqualTo("brand_new_code"), "an unknown code shows the code");

            // The next server view clears it.
            this.Push(Bag());
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.HasError, Is.False);
        }

        [Test]
        public void DescribeError_MapsKnownCodes_AndPassesUnknownOnes()
        {
            Assert.That(InventoryViewModel.DescribeError(null), Is.Empty);
            Assert.That(InventoryViewModel.DescribeError(string.Empty), Is.Empty);
            Assert.That(InventoryViewModel.DescribeError(GameplayErrors.InventoryFull), Is.EqualTo("Your bag is full."));
            Assert.That(InventoryViewModel.DescribeError(GameplayErrors.SlotMismatch), Is.EqualTo("That item does not fit that slot."));
            Assert.That(InventoryViewModel.DescribeError(GameplayErrors.NotFound), Is.EqualTo("That item is no longer in your inventory."));
            Assert.That(InventoryViewModel.DescribeError("command_failed"), Is.EqualTo("The request failed."));
            Assert.That(InventoryViewModel.DescribeError("timeout"), Is.EqualTo("timeout"));
        }

        // ---- close ----

        [Test]
        public void Close_PopsTheScreen()
        {
            this.OpenWith(Bag());
            this.viewModel.Close.Execute();
            Assert.That(this.pops, Is.EqualTo(1));
        }

        [Test]
        public void Dispose_Unsubscribes_CancelsPending_AndCommandsSendNothing()
        {
            this.OpenWith(Bag());
            this.viewModel.Select.Execute(this.Row("c"));

            this.channel.Held = new UniTaskCompletionSource<GameplayCommandResult>();
            this.viewModel.Equip.ExecuteAsync(CancellationToken.None);
            var pendingToken = this.channel.Sent.Single().Token;
            Assert.That(pendingToken.IsCancellationRequested, Is.False, "control: live while the screen is open");

            this.subscriptions.Dispose();

            Assert.That(pendingToken.IsCancellationRequested, Is.True, "closing cancels the pending request");
            this.channel.Held.TrySetResult(new GameplayCommandResult(true, null, null));
            this.channel.Held = null;
            Assert.That(this.viewModel.Busy, Is.False);

            this.Push(View(Stack("x", "health_potion", 9, ItemContainers.Bag)));
            Assert.That(this.viewModel.Rows.Select(row => row.InstanceId).ToArray(), Is.EqualTo(new[] { "s", "c", "m", "p" }), "no longer listening");

            this.channel.Sent.Clear();
            this.viewModel.Equip.ExecuteAsync(CancellationToken.None);
            this.viewModel.Refresh.ExecuteAsync(CancellationToken.None);
            Assert.That(this.channel.Sent, Is.Empty);
            Assert.That(this.viewModel.Equip.CanExecute || this.viewModel.Refresh.CanExecute, Is.False);
        }

        [Test]
        public void CancellingTheLifetime_EndsTheSessionToo()
        {
            this.OpenWith(Bag());
            this.channel.Held = new UniTaskCompletionSource<GameplayCommandResult>();
            this.viewModel.Refresh.ExecuteAsync(CancellationToken.None);
            var pendingToken = this.channel.Sent.Single().Token;

            this.lifetime.Cancel();

            Assert.That(pendingToken.IsCancellationRequested, Is.True, "the session token is linked to the screen's lifetime");
            this.channel.Held.TrySetResult(new GameplayCommandResult(true, null, Bag().ToByteArray()));
        }

        private sealed class FakeChannel : IGameplayCommandChannel
        {
            public readonly List<(uint Opcode, byte[] Payload, CancellationToken Token)> Sent = new List<(uint, byte[], CancellationToken)>();

            /// <summary>The answer to the next command, when <see cref="Held"/> is null.</summary>
            public GameplayCommandResult Next = new GameplayCommandResult(true, null, null);

            /// <summary>When set, every command waits for the test to complete this.</summary>
            public UniTaskCompletionSource<GameplayCommandResult> Held;

            public event Action<uint, byte[]> PushReceived;

            public UniTask<GameplayCommandResult> SendAsync(uint opcode, byte[] payload, CancellationToken cancellationToken)
            {
                this.Sent.Add((opcode, payload, cancellationToken));
                return this.Held != null ? this.Held.Task : UniTask.FromResult(this.Next);
            }

            public void Push(uint opcode, byte[] payload) => this.PushReceived?.Invoke(opcode, payload);
        }
    }
}
