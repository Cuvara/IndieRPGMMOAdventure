namespace Scripts.UI.Gameplay
{
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using Scripts.Gameplay.Inventory;
    using UnityEngine.UIElements;

    /// <summary>
    /// One inventory row of the gameplay panel: the caption plus equip / unequip / use buttons
    /// that run the panel ViewModel's commands with the row this element currently shows.
    /// </summary>
    /// <remarks>
    /// Built once per visible list slot and re-pointed at a row on bind. An
    /// <see cref="InventoryRow"/> is an immutable snapshot (the ViewModel replaces rows, it never
    /// mutates one), so the caption and the buttons offered are applied when a row is bound
    /// rather than through property bindings.
    /// </remarks>
    public sealed class InventoryRowView : BaseBindableItemView<InventoryRow>
    {
        private readonly GameplayPanelViewModel panel;
        private readonly Label label;
        private readonly Button equip;
        private readonly Button unequip;
        private readonly Button use;

        public InventoryRowView(GameplayPanelViewModel panel) : base(new VisualElement())
        {
            this.panel = panel;
            this.Root.AddToClassList("gameplay-panel__item");

            this.label = new Label { name = "item-label" };
            this.label.AddToClassList("gameplay-panel__item-label");
            this.Root.Add(this.label);

            this.equip = Button("item-equip", "Equip");
            this.unequip = Button("item-unequip", "Unequip");
            this.use = Button("item-use", "Use");
            this.Root.Add(this.equip);
            this.Root.Add(this.unequip);
            this.Root.Add(this.use);
        }

        protected override void OnBind(ViewBindings bindings)
        {
            bindings.Command(this.equip, this.panel.Equip, () => this.Item);
            bindings.Command(this.unequip, this.panel.Unequip, () => this.Item);
            bindings.Command(this.use, this.panel.Use, () => this.Item);
        }

        protected override void OnItemBound(InventoryRow row)
        {
            this.label.text = row?.Caption ?? string.Empty;
            Show(this.equip, row != null && row.CanEquip);
            Show(this.unequip, row != null && row.CanUnequip);
            Show(this.use, row != null && row.CanUse);
        }

        protected override void OnItemUnbound(InventoryRow row)
        {
            // A pooled slot keeps no stale buttons from the row it last showed.
            this.label.text = string.Empty;
            Show(this.equip, false);
            Show(this.unequip, false);
            Show(this.use, false);
        }

        private static Button Button(string name, string text)
        {
            var button = new Button { name = name, text = text };
            button.AddToClassList("gameplay-panel__item-button");
            return button;
        }

        private static void Show(VisualElement element, bool shown) =>
            element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
