namespace Scripts.UI.Inventory
{
    using System;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using Scripts.Gameplay.Inventory;
    using UnityEngine.UIElements;

    /// <summary>
    /// One row of the inventory screen's list: a button showing the item's name, the stack's
    /// quantity and where it is worn, which runs <see cref="InventoryViewModel.Select"/> with the
    /// row. The selected row carries <see cref="SelectedClass"/>.
    /// </summary>
    /// <remarks>
    /// Built once per visible list slot and re-pointed at a row on bind. An
    /// <see cref="InventoryRow"/> is an immutable snapshot of the server's view (the ViewModel
    /// replaces rows, it never edits one), so the texts are applied when a row is bound rather
    /// than through property bindings. The selection marker listens to the ViewModel's
    /// <see cref="InventoryViewModel.SelectedInstanceId"/>, and is re-applied on every bind so a
    /// recycled slot never shows the previous row's marker.
    /// </remarks>
    public sealed class InventoryItemView : BaseBindableItemView<InventoryRow>
    {
        public const string RowClass = "inventory-row";
        public const string SelectedClass = "inventory-row--selected";

        private readonly InventoryViewModel screen;
        private readonly Button button;
        private readonly Label name;
        private readonly Label quantity;
        private readonly Label worn;

        public InventoryItemView(InventoryViewModel screen) : base(new VisualElement())
        {
            this.screen = screen ?? throw new ArgumentNullException(nameof(screen));
            this.Root.AddToClassList(RowClass);

            this.button = new Button { name = "row" };
            this.button.AddToClassList("inventory-row__button");
            this.name = new Label { name = "name" };
            this.name.AddToClassList("inventory-row__name");
            this.quantity = new Label { name = "quantity" };
            this.quantity.AddToClassList("inventory-row__quantity");
            this.worn = new Label { name = "worn" };
            this.worn.AddToClassList("inventory-row__worn");

            this.button.Add(this.name);
            this.button.Add(this.worn);
            this.button.Add(this.quantity);
            this.Root.Add(this.button);
        }

        protected override void OnBind(ViewBindings bindings)
        {
            bindings.Command(this.button, this.screen.Select, () => this.Item);
            bindings.ClassToggle(this.Root, SelectedClass, this.screen, nameof(InventoryViewModel.SelectedInstanceId), this.IsSelected);
        }

        protected override void OnItemBound(InventoryRow row)
        {
            this.name.text = row?.Name ?? string.Empty;
            this.quantity.text = row != null && row.Quantity > 1 ? "x" + row.Quantity : string.Empty;
            this.worn.text = row != null && row.Equipped ? row.Slot : string.Empty;
            this.worn.style.display = row != null && row.Equipped ? DisplayStyle.Flex : DisplayStyle.None;
            this.Root.EnableInClassList(SelectedClass, this.IsSelected());
        }

        protected override void OnItemUnbound(InventoryRow row)
        {
            // A pooled slot keeps nothing from the row it last showed.
            this.name.text = string.Empty;
            this.quantity.text = string.Empty;
            this.worn.text = string.Empty;
            this.worn.style.display = DisplayStyle.None;
            this.Root.EnableInClassList(SelectedClass, false);
        }

        private bool IsSelected()
        {
            var row = this.Item;
            return row != null && string.Equals(row.InstanceId, this.screen.SelectedInstanceId, StringComparison.Ordinal);
        }
    }
}
