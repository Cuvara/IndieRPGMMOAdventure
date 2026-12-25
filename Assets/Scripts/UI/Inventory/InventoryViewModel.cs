namespace Scripts.UI.Inventory
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Content;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using Unity.Properties;

    /// <summary>
    /// The inventory screen's ViewModel (MVVM on com.cuvara.uitoolkit): the server's inventory
    /// view as rows, the selected row's details, and the use / equip / unequip intents. The
    /// screen has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>The server's view is the only state (ADR-10).</b> Every command only calls the
    /// matching <see cref="IInventoryService"/> method, which sends it over the
    /// <c>IGameplayCommandChannel</c>; nothing here changes a row, a count or an effect.
    /// <see cref="Rows"/> change only when the service raises <see cref="IInventoryService.Changed"/>
    /// with the server's new view (the opcode 1 answer, or push 100 after equip, unequip and
    /// use), and a refusal shows in <see cref="Error"/>. The <c>Can*</c> flags of the row
    /// (<see cref="InventoryRows.Build"/>) only decide which buttons are enabled; the server
    /// decides whether a request succeeds.</para>
    /// <para><b>There is no drop.</b> The gameplay protocol has no drop opcode
    /// (<c>Shared.GameLogic</c> <c>GameplayOpcodes</c> 1-8: inventory, pickup, equip, unequip,
    /// use, shop list, buy, sell), so this screen offers no Drop button and fakes none. A drop
    /// needs a server opcode first (wire-contract).</para>
    /// <para><b>Lifetime.</b> <see cref="OnInitializeAsync"/> subscribes to the inventory and
    /// the content download on the screen's <see cref="ScreenSubscriptions"/> and asks the
    /// server for a fresh view (opcode 1) on the screen's lifetime token, without awaiting it,
    /// so the screen shows at once with <see cref="Busy"/> set. Closing the screen unsubscribes
    /// and cancels every pending request; a command after that sends nothing.</para>
    /// <para><b>Seams.</b> <see cref="Confirm"/> is backed by the package's <c>ConfirmDialog</c>
    /// while <see cref="InventoryView"/> is bound (this class knows no UI Toolkit type), and
    /// declines everything otherwise, so a consume is never sent unconfirmed.
    /// <see cref="PopScreen"/> defaults to the navigator's <c>PopAsync</c>; <see cref="Items"/>
    /// defaults to the downloaded content. All three are internal so EditMode tests run without
    /// a navigator, a dialog or a download.</para>
    /// </remarks>
    public sealed class InventoryViewModel : BaseScreenViewModel
    {
        /// <summary>The empty-state caption.</summary>
        public const string EmptyText = "Your bag is empty.";

        private readonly IInventoryService inventory;
        private readonly GameContentService content;
        private CancellationTokenSource session;
        private InventoryRow selected;
        private string error = string.Empty;
        private int pending;
        private bool open;

        /// <param name="inventory">The inventory commands and the server's view.</param>
        /// <param name="content">
        /// The downloaded content, which names and classifies each item. Null leaves every row
        /// named by its item id (and <see cref="Items"/> can supply a database instead).
        /// </param>
        public InventoryViewModel(IInventoryService inventory, GameContentService content)
        {
            this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            this.content = content;
            this.Items = content == null ? (Func<ContentDatabase>)(() => null) : () => content.Catalog.Items;
            this.PopScreen = () => this.Nav.PopAsync();

            // No confirmation surface until the view binds one: a consume is never sent unconfirmed.
            this.Confirm = _ => UniTask.FromResult(false);

            this.Select = new UICommand<InventoryRow>(this.OnSelect);
            this.Use = this.AsyncCommand(this.UseAsync, () => this.CanSend(row => row.CanUse));
            this.Equip = this.AsyncCommand(this.EquipAsync, () => this.CanSend(row => row.CanEquip));
            this.Unequip = this.AsyncCommand(this.UnequipAsync, () => this.CanSend(row => row.CanUnequip));
            this.Refresh = this.AsyncCommand(this.RefreshAsync, () => this.open && this.pending == 0);
            this.Close = new UICommand(() => this.PopScreen().Forget());
        }

        /// <summary>The server's inventory as rows, equipped first, then the bag (<see cref="InventoryRows.Build"/> order). Replaced only when a row changed.</summary>
        public BindableList<InventoryRow> Rows { get; } = new BindableList<InventoryRow>();

        /// <summary>The selected row, or null.</summary>
        public InventoryRow Selected => this.selected;

        /// <summary>True while a row is selected; the detail panel shows.</summary>
        [CreateProperty]
        public bool HasSelection => this.selected != null;

        /// <summary>The selected row's instance id, or empty. Row views compare against it.</summary>
        [CreateProperty]
        public string SelectedInstanceId => this.selected?.InstanceId ?? string.Empty;

        /// <summary>The selected item's content name (its id when the content does not know it), or empty.</summary>
        [CreateProperty]
        public string SelectedName => this.selected?.Name ?? string.Empty;

        /// <summary>The selected item's content id, or empty.</summary>
        [CreateProperty]
        public string SelectedItemId => this.selected?.ItemId ?? string.Empty;

        /// <summary>"Quantity 5" for the selected stack, as the server reported it; empty without a selection.</summary>
        [CreateProperty]
        public string SelectedQuantityText => this.selected == null ? string.Empty : "Quantity " + this.selected.Quantity;

        /// <summary>
        /// Where the selected stack is: "Equipped: weapon", or "Bag slot 3" plus ", fits head"
        /// when the content names an equip slot; empty without a selection.
        /// </summary>
        [CreateProperty]
        public string SelectedSlotText
        {
            get
            {
                var row = this.selected;
                if (row == null) return string.Empty;
                if (row.Equipped) return "Equipped: " + row.Slot;

                var text = "Bag slot " + (row.BagIndex + 1);
                return string.IsNullOrEmpty(row.EquipSlot) ? text : text + ", fits " + row.EquipSlot;
            }
        }

        /// <summary>True when the server's view holds no stack (or none has arrived yet).</summary>
        [CreateProperty]
        public bool IsEmpty => this.Rows.Count == 0;

        /// <summary><see cref="EmptyText"/> while <see cref="IsEmpty"/>, otherwise empty.</summary>
        [CreateProperty]
        public string EmptyCaption => this.IsEmpty ? EmptyText : string.Empty;

        /// <summary>The last refusal or channel failure as a short player-facing line (<see cref="DescribeError"/>), or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set
            {
                if (this.Set(ref this.error, value ?? string.Empty)) this.NotifyAlso(nameof(this.HasError));
            }
        }

        /// <summary>True while <see cref="Error"/> has text.</summary>
        [CreateProperty]
        public bool HasError => this.error.Length > 0;

        /// <summary>True while a request (refresh, use, equip, unequip) or a use confirmation is in flight.</summary>
        [CreateProperty]
        public bool Busy => this.pending > 0;

        /// <summary>Selects a row; its details show and the buttons follow its <c>Can*</c> flags.</summary>
        public UICommand<InventoryRow> Select { get; }

        /// <summary>Uses (consumes) the selected bag stack, opcode 5, after <see cref="Confirm"/> says yes. Enabled when the row offers use.</summary>
        public AsyncUICommand Use { get; }

        /// <summary>Equips the selected bag item in its content slot, opcode 3. Enabled when the row offers equip.</summary>
        public AsyncUICommand Equip { get; }

        /// <summary>Moves the selected worn item back to the bag, opcode 4. Enabled when the row offers unequip.</summary>
        public AsyncUICommand Unequip { get; }

        /// <summary>Asks the server for the whole inventory again, opcode 1.</summary>
        public AsyncUICommand Refresh { get; }

        /// <summary>Closes the screen.</summary>
        public UICommand Close { get; }

        /// <summary>Supplies the item definitions each rebuild names rows with; may return null. Internal so tests pass their own.</summary>
        internal Func<ContentDatabase> Items { get; set; }

        /// <summary>Closes the screen. Defaults to the navigator's <c>PopAsync</c>; internal so EditMode tests replace it.</summary>
        internal Func<UniTask> PopScreen { get; set; }

        /// <summary>
        /// Asks the player to confirm a use; true means send it. <see cref="InventoryView"/> backs
        /// it with com.cuvara.uitoolkit's <c>ConfirmDialog</c> while bound; the default declines.
        /// Internal so EditMode tests answer it directly.
        /// </summary>
        internal Func<string, UniTask<bool>> Confirm { get; set; }

        /// <summary>The confirmation question <see cref="Use"/> asks for <paramref name="name"/>.</summary>
        public static string UseQuestion(string name)
        {
            return "Use " + name + "?";
        }

        /// <summary>
        /// The player-facing line for a <c>GameplayErrors</c> code (or the inventory service's
        /// own <c>command_failed</c>). Empty for no error; an unknown code (a netcode channel
        /// failure, a code added later) shows the code itself.
        /// </summary>
        public static string DescribeError(string code)
        {
            if (string.IsNullOrEmpty(code)) return string.Empty;

            switch (code)
            {
                case GameplayErrors.InventoryFull: return "Your bag is full.";
                case GameplayErrors.SlotMismatch: return "That item does not fit that slot.";
                case GameplayErrors.LevelTooLow: return "Your level is too low for that item.";
                case GameplayErrors.NotFound: return "That item is no longer in your inventory.";
                case GameplayErrors.NotOwner: return "That item is not yours.";
                case GameplayErrors.OutOfRange: return "That is out of reach.";
                case GameplayErrors.RateLimited: return "Too fast. Try again in a moment.";
                case GameplayErrors.Unavailable: return "The inventory is unavailable right now.";
                case GameplayErrors.InvalidPayload: return "The server's answer could not be read.";
                case GameplayErrors.UnknownOpcode: return "The server does not support that action.";
                case "command_failed": return "The request failed.";
                default: return code;
            }
        }

        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.OpenAsync(subscriptions, cancellationToken).Forget();
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// The body of <see cref="OnInitializeAsync"/>: subscribe on <paramref name="subscriptions"/>,
        /// show what the service already holds, then ask for a fresh view (opcode 1). Disposing
        /// <paramref name="subscriptions"/> or cancelling <paramref name="cancellationToken"/>
        /// ends the session. Internal so EditMode tests drive it without a navigator.
        /// </summary>
        internal UniTask OpenAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            if (subscriptions == null) throw new ArgumentNullException(nameof(subscriptions));

            // A retained screen binds again: end the previous session first.
            this.EndSession();

            var current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            this.session = current;
            this.open = true;

            this.inventory.Changed += this.Render;
            if (this.content != null) this.content.Loaded += this.OnContentLoaded;
            subscriptions.AddAction(() =>
            {
                if (ReferenceEquals(this.session, current)) this.EndSession();
            });

            this.Render();
            this.RefreshCommands();
            return this.RefreshAsync(current.Token);
        }

        private bool CanSend(Func<InventoryRow, bool> offered)
        {
            return this.open && this.pending == 0 && this.selected != null && offered(this.selected);
        }

        private void OnSelect(InventoryRow row)
        {
            if (row == null)
            {
                this.SetSelected(null);
                return;
            }

            // Only a row of the current view can be selected; a stale row from a recycled list
            // slot selects its current version, or nothing.
            this.SetSelected(this.Find(row.InstanceId));
        }

        private UniTask RefreshAsync(CancellationToken cancellationToken)
        {
            return this.RunAsync(async token => await this.inventory.RefreshAsync(token), cancellationToken);
        }

        private UniTask UseAsync(CancellationToken cancellationToken)
        {
            var row = this.selected;
            if (!this.CanSend(r => r.CanUse)) return UniTask.CompletedTask;

            return this.RunAsync(
                async token =>
                {
                    // Busy covers the question too, so no second command starts while it is open.
                    if (!await this.Confirm(UseQuestion(row.Name)) || token.IsCancellationRequested || !this.open) return;

                    await this.inventory.UseAsync(row.InstanceId, token);
                },
                cancellationToken);
        }

        private UniTask EquipAsync(CancellationToken cancellationToken)
        {
            var row = this.selected;
            if (!this.CanSend(r => r.CanEquip)) return UniTask.CompletedTask;

            return this.RunAsync(async token => await this.inventory.EquipAsync(row.InstanceId, row.EquipSlot, token), cancellationToken);
        }

        private UniTask UnequipAsync(CancellationToken cancellationToken)
        {
            var row = this.selected;
            if (!this.CanSend(r => r.CanUnequip)) return UniTask.CompletedTask;

            return this.RunAsync(async token => await this.inventory.UnequipAsync(row.Slot, token), cancellationToken);
        }

        /// <summary>
        /// Runs one request on the screen session's token, with <see cref="Busy"/> set. The
        /// result changes nothing here: the effect, or the refusal, arrives through
        /// <see cref="IInventoryService.Changed"/>. The session token is linked to the screen's
        /// lifetime, so closing the screen cancels the request.
        /// </summary>
        private async UniTask RunAsync(Func<CancellationToken, UniTask> body, CancellationToken cancellationToken)
        {
            var current = this.session;
            if (!this.open || current == null || cancellationToken.IsCancellationRequested) return;

            var token = current.Token;
            if (token.IsCancellationRequested) return;

            this.Begin();
            try
            {
                await body(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The screen closed mid-request: nothing to report.
            }
            finally
            {
                this.End();
            }
        }

        private void Begin()
        {
            this.pending++;
            if (this.pending == 1) this.BusyChanged();
        }

        private void End()
        {
            if (this.pending == 0) return;
            this.pending--;
            if (this.pending == 0) this.BusyChanged();
        }

        private void BusyChanged()
        {
            this.NotifyAlso(nameof(this.Busy));
            this.RefreshCommands();
        }

        private void EndSession()
        {
            var current = this.session;
            this.session = null;
            if (!this.open && current == null) return;

            this.open = false;
            this.inventory.Changed -= this.Render;
            if (this.content != null) this.content.Loaded -= this.OnContentLoaded;

            if (current != null)
            {
                current.Cancel();
                current.Dispose();
            }

            this.RefreshCommands();
        }

        private void OnContentLoaded(GameContentCatalog catalog) => this.Render();

        private void Render()
        {
            if (!this.open) return;

            var rows = InventoryRows.Build(this.inventory.Current, this.Items?.Invoke());
            if (!SameRows(rows, this.Rows))
            {
                this.Rows.ReplaceAll(rows);
                this.NotifyAlso(nameof(this.IsEmpty), nameof(this.EmptyCaption));
            }

            // Keep the selection on the same stack across a new view; a stack the server removed
            // (the last potion used) leaves nothing selected.
            this.SetSelected(this.selected == null ? null : this.Find(this.selected.InstanceId));
            this.Error = DescribeError(this.inventory.LastError);
        }

        private InventoryRow Find(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;

            foreach (var row in this.Rows)
            {
                if (string.Equals(row.InstanceId, instanceId, StringComparison.Ordinal)) return row;
            }

            return null;
        }

        private void SetSelected(InventoryRow row)
        {
            var same = ReferenceEquals(this.selected, row);
            this.selected = row;
            if (same) return;

            this.NotifyAlso(
                nameof(this.HasSelection),
                nameof(this.SelectedInstanceId),
                nameof(this.SelectedName),
                nameof(this.SelectedItemId),
                nameof(this.SelectedQuantityText),
                nameof(this.SelectedSlotText));
            this.RefreshCommands();
        }

        private void RefreshCommands()
        {
            this.Use.RaiseCanExecuteChanged();
            this.Equip.RaiseCanExecuteChanged();
            this.Unequip.RaiseCanExecuteChanged();
            this.Refresh.RaiseCanExecuteChanged();
        }

        private static bool SameRows(IReadOnlyList<InventoryRow> a, IReadOnlyList<InventoryRow> b)
        {
            if (a.Count != b.Count) return false;
            for (var i = 0; i < a.Count; i++)
            {
                if (!a[i].Equals(b[i])) return false;
            }

            return true;
        }
    }
}
