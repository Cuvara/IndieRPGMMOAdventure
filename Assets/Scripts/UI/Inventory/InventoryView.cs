namespace Scripts.UI.Inventory
{
    using System;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The inventory screen's view: binds the row list, the selected row's detail panel with
    /// its Use / Equip / Unequip buttons, the empty-state, busy and error lines and the Refresh
    /// and Close buttons to <see cref="InventoryViewModel"/>. The ONLY inventory screen layer
    /// that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// <para>MVVM (com.cuvara.uitoolkit, <c>Documentation~/MVVM.md</c>): the navigator binds this
    /// view before the ViewModel asks for the inventory, and unbinds it when the screen closes,
    /// which also disposes every row view.</para>
    /// <para>While bound it backs <see cref="InventoryViewModel.Confirm"/> with the package's
    /// <see cref="ConfirmDialog"/>, parented to this screen's root. Unbinding cancels an open
    /// dialog (which answers "no") and puts back the ViewModel's decline-everything default, so
    /// a use is never sent without a dialog the player answered.</para>
    /// <para>There is no Drop button: the server has no drop opcode (see the
    /// <see cref="InventoryViewModel"/> remarks).</para>
    /// </remarks>
    public sealed class InventoryView : BaseBindableView<InventoryViewModel>
    {
        /// <summary>The Addressables address of <c>Assets/UI/Inventory/Inventory.uxml</c>.</summary>
        public const string AssetKey = "Inventory";

        private const float RowHeight = 44f;

        private readonly ListView items;
        private readonly Label empty;
        private readonly VisualElement details;
        private readonly Label hint;
        private readonly Label itemName;
        private readonly Label itemId;
        private readonly Label itemQuantity;
        private readonly Label itemSlot;
        private readonly Button use;
        private readonly Button equip;
        private readonly Button unequip;
        private readonly Button refresh;
        private readonly Button close;
        private readonly Label busy;
        private readonly Label error;

        public InventoryView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.items = this.Root.Require<ListView>("items");
            this.empty = this.Root.Require<Label>("empty");
            this.details = this.Root.Require<VisualElement>("details");
            this.hint = this.Root.Require<Label>("details-hint");
            this.itemName = this.Root.Require<Label>("item-name");
            this.itemId = this.Root.Require<Label>("item-id");
            this.itemQuantity = this.Root.Require<Label>("item-quantity");
            this.itemSlot = this.Root.Require<Label>("item-slot");
            this.use = this.Root.Require<Button>("use");
            this.equip = this.Root.Require<Button>("equip");
            this.unequip = this.Root.Require<Button>("unequip");
            this.refresh = this.Root.Require<Button>("refresh");
            this.close = this.Root.Require<Button>("close");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");

            // Selection is the ViewModel's (each row's button runs Select), not the list view's.
            this.items.selectionType = SelectionType.None;
            this.items.fixedItemHeight = RowHeight;
        }

        protected override void OnBind(InventoryViewModel viewModel, ViewBindings bindings)
        {
            bindings.List(this.items, viewModel.Rows, () => new InventoryItemView(viewModel));
            bindings.Visible(this.items, nameof(InventoryViewModel.IsEmpty), invert: true);
            bindings.Visible(this.empty, nameof(InventoryViewModel.IsEmpty));
            bindings.Text(this.empty, nameof(InventoryViewModel.EmptyCaption));

            bindings.Visible(this.details, nameof(InventoryViewModel.HasSelection));
            bindings.Visible(this.hint, nameof(InventoryViewModel.HasSelection), invert: true);
            bindings.Text(this.itemName, nameof(InventoryViewModel.SelectedName));
            bindings.Text(this.itemId, nameof(InventoryViewModel.SelectedItemId));
            bindings.Text(this.itemQuantity, nameof(InventoryViewModel.SelectedQuantityText));
            bindings.Text(this.itemSlot, nameof(InventoryViewModel.SelectedSlotText));

            bindings.Command(this.use, viewModel.Use);
            bindings.Command(this.equip, viewModel.Equip);
            bindings.Command(this.unequip, viewModel.Unequip);
            bindings.Command(this.refresh, viewModel.Refresh);
            bindings.Command(this.close, viewModel.Close);

            bindings.Visible(this.busy, nameof(InventoryViewModel.Busy));
            bindings.Visible(this.error, nameof(InventoryViewModel.HasError));
            bindings.Text(this.error, nameof(InventoryViewModel.Error));

            var dialogs = new CancellationTokenSource();
            var previous = viewModel.Confirm;
            viewModel.Confirm = question => ConfirmDialog.ShowAsync(this.Root, question, "Use", "Cancel", dialogs.Token);
            bindings.Add(new Release(() =>
            {
                viewModel.Confirm = previous;
                dialogs.Cancel();
                dialogs.Dispose();
            }));
        }

        private sealed class Release : IDisposable
        {
            private Action action;

            public Release(Action action)
            {
                this.action = action;
            }

            public void Dispose()
            {
                var run = this.action;
                this.action = null;
                run?.Invoke();
            }
        }
    }
}
