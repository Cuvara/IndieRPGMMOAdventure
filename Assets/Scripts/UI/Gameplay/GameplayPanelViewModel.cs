namespace Scripts.UI.Gameplay
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Inventory;
    using Scripts.Gameplay.Stats;
    using Shared.GameLogic.Content;
    using Unity.Properties;

    /// <summary>
    /// The gameplay panel's ViewModel (MVVM, com.cuvara.uitoolkit 0.12): captions, the
    /// inventory rows and the inventory commands. Plain C# — no UI Toolkit element, no
    /// network type beyond <see cref="IInventoryService"/> — so it is tested with fakes
    /// (docs/UI-ARCHITECTURE.md). <see cref="GameplayPanelView"/> binds to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The server's inventory is the only truth.</b> A command sends a request and changes
    /// nothing locally; <see cref="Rows"/> changes when the service reports the server's new
    /// view (the opcode 1/2 answer, or push 100 after equip/unequip/use). A refusal shows its
    /// <c>GameplayErrors</c> code in the caption.
    /// </para>
    /// <para>
    /// Item names and slots come from the content at the time of each rebuild, so rows
    /// re-label themselves once the content download lands (<see cref="ContentChanged"/>).
    /// <see cref="Rows"/> is only replaced when a row actually changed, so an identical server
    /// view costs the list nothing.
    /// </para>
    /// <para>
    /// The panel is not a navigator screen (<c>GameplayPanelDriver</c> hosts it in its own
    /// <c>UIDocument</c>), so this derives <see cref="BindableViewModel"/> directly and the
    /// driver owns its lifetime: <see cref="Dispose"/> unsubscribes and cancels pending commands.
    /// </para>
    /// </remarks>
    public sealed class GameplayPanelViewModel : BindableViewModel, IDisposable
    {
        private readonly IInventoryService inventory;
        private readonly Func<ContentDatabase> items;
        private readonly Func<string> nearestItem;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private string levelCaption = "Level —";
        private string manaCaption = "Mana —";
        private string statusCaption = "No status effects";
        private string inventoryCaption = "Inventory";
        private bool inventoryVisible = true;
        private bool disposed;

        /// <param name="inventory">The inventory commands.</param>
        /// <param name="items">Current item definitions (content); may return null.</param>
        /// <param name="nearestItem">The id of the item entity to pick up, or null when none is in reach.</param>
        public GameplayPanelViewModel(IInventoryService inventory, Func<ContentDatabase> items, Func<string> nearestItem)
        {
            this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            this.items = items ?? (() => null);
            this.nearestItem = nearestItem ?? (() => null);

            this.Equip = new UICommand<InventoryRow>(this.OnEquip);
            this.Unequip = new UICommand<InventoryRow>(this.OnUnequip);
            this.Use = new UICommand<InventoryRow>(this.OnUse);
            this.Pickup = new UICommand(this.OnPickup);
            this.Refresh = new UICommand(this.OnRefresh);

            this.inventory.Changed += this.Rebuild;
        }

        [CreateProperty]
        public string LevelCaption
        {
            get => this.levelCaption;
            private set => this.Set(ref this.levelCaption, value);
        }

        [CreateProperty]
        public string ManaCaption
        {
            get => this.manaCaption;
            private set => this.Set(ref this.manaCaption, value);
        }

        /// <summary>"burning x2 (2.5s), rooted", or "No status effects".</summary>
        [CreateProperty]
        public string StatusCaption
        {
            get => this.statusCaption;
            private set => this.Set(ref this.statusCaption, value);
        }

        /// <summary>"Inventory (3)", or the last refusal ("Inventory — inventory_full").</summary>
        [CreateProperty]
        public string InventoryCaption
        {
            get => this.inventoryCaption;
            private set => this.Set(ref this.inventoryCaption, value);
        }

        [CreateProperty]
        public bool InventoryVisible
        {
            get => this.inventoryVisible;
            private set => this.Set(ref this.inventoryVisible, value);
        }

        /// <summary>The inventory rows the list shows; replaced only when a row changed.</summary>
        public BindableList<InventoryRow> Rows { get; } = new BindableList<InventoryRow>();

        /// <summary>Equips a row's item in its content slot; ignored when the row offers no equip.</summary>
        public UICommand<InventoryRow> Equip { get; }

        /// <summary>Unequips a worn row; ignored when the row offers no unequip.</summary>
        public UICommand<InventoryRow> Unequip { get; }

        /// <summary>Uses a row's item; ignored when the row offers no use.</summary>
        public UICommand<InventoryRow> Use { get; }

        /// <summary>Picks up the nearest item entity, if any is in reach (also the pickup key).</summary>
        public UICommand Pickup { get; }

        /// <summary>Asks the server for a fresh inventory view.</summary>
        public UICommand Refresh { get; }

        /// <summary>Writes the stat block; unchanged values cost the UI nothing (the Set guard).</summary>
        public void PushStats(in PlayerStatsSnapshot stats)
        {
            this.LevelCaption = stats.LevelCaption;
            this.ManaCaption = stats.ManaCaption;
            this.StatusCaption = stats.StatusCaption;
        }

        /// <summary>Re-labels the rows with the newest content.</summary>
        public void ContentChanged() => this.Rebuild();

        /// <summary>Shows or hides the inventory; showing it asks the server for a fresh view.</summary>
        public void ToggleInventory()
        {
            this.InventoryVisible = !this.InventoryVisible;
            if (this.InventoryVisible) this.OnRefresh();
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.inventory.Changed -= this.Rebuild;
            this.lifetime.Cancel();
            this.lifetime.Dispose();
        }

        private void Rebuild()
        {
            var rows = InventoryRows.Build(this.inventory.Current, this.items());
            var error = this.inventory.LastError;
            this.InventoryCaption = string.IsNullOrEmpty(error)
                ? $"Inventory ({rows.Count})"
                : $"Inventory ({rows.Count}) — {error}";

            if (!SameRows(rows, this.Rows)) this.Rows.ReplaceAll(rows);
        }

        private void OnEquip(InventoryRow row)
        {
            if (this.disposed || row == null || !row.CanEquip) return;
            this.inventory.EquipAsync(row.InstanceId, row.EquipSlot, this.lifetime.Token).Forget();
        }

        private void OnUnequip(InventoryRow row)
        {
            if (this.disposed || row == null || !row.CanUnequip) return;
            this.inventory.UnequipAsync(row.Slot, this.lifetime.Token).Forget();
        }

        private void OnUse(InventoryRow row)
        {
            if (this.disposed || row == null || !row.CanUse) return;
            this.inventory.UseAsync(row.InstanceId, this.lifetime.Token).Forget();
        }

        private void OnPickup()
        {
            if (this.disposed) return;

            var target = this.nearestItem();
            if (string.IsNullOrEmpty(target))
            {
                this.InventoryCaption = $"Inventory ({this.Rows.Count}) — nothing to pick up";
                return;
            }

            this.inventory.PickupAsync(target, this.lifetime.Token).Forget();
        }

        private void OnRefresh()
        {
            if (this.disposed) return;
            this.inventory.RefreshAsync(this.lifetime.Token).Forget();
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
