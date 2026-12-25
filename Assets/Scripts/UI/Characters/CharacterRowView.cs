namespace Scripts.UI.Characters
{
    using System;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using Cuvara.UIToolkit.ViewModel;
    using UnityEngine.UIElements;

    /// <summary>
    /// One character row: a button showing the name and slot that runs the picker's
    /// <see cref="CharacterPickerViewModel.Select"/> with the row's id, and a marker shown while
    /// the row is selected.
    /// </summary>
    /// <remarks>
    /// Built once per visible list slot and re-pointed at a row on bind; the bindings resolve
    /// against the row (<see cref="CharacterRow"/>), so recycling a slot re-evaluates them
    /// without registering anything again.
    /// </remarks>
    public sealed class CharacterRowView : BaseBindableItemView<CharacterRow>
    {
        public const string RowClass = "picker-row";

        private readonly IUICommand<string> select;
        private readonly Button button;
        private readonly Label name;
        private readonly Label slot;
        private readonly Label marker;

        public CharacterRowView(IUICommand<string> select) : base(new VisualElement())
        {
            this.select = select ?? throw new ArgumentNullException(nameof(select));
            this.Root.AddToClassList(RowClass);
            this.button = new Button { name = "row" };
            this.button.AddToClassList("picker-row__button");
            this.marker = new Label("\u25B6") { name = "selected" };
            this.marker.AddToClassList("picker-row__marker");
            this.name = new Label { name = "name" };
            this.name.AddToClassList("picker-row__name");
            this.slot = new Label { name = "slot" };
            this.slot.AddToClassList("picker-row__slot");
            this.button.Add(this.marker);
            this.button.Add(this.name);
            this.button.Add(this.slot);
            this.Root.Add(this.button);
        }

        protected override void OnBind(ViewBindings bindings)
        {
            bindings.Text(this.name, nameof(CharacterRow.Name));
            bindings.Text(this.slot, nameof(CharacterRow.SlotText));
            bindings.Visible(this.marker, nameof(CharacterRow.Selected));
            bindings.Command(this.button, this.select, () => this.Item?.Id);
        }
    }
}
