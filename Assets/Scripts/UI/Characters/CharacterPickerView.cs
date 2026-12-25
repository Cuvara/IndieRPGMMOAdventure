namespace Scripts.UI.Characters
{
    using System;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The character picker's view: binds the roster list, the create form, the Play, New
    /// character, Delete and Retry buttons and the busy, error and slot lines to
    /// <see cref="CharacterPickerViewModel"/>. The ONLY picker layer that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// <para>MVVM (com.cuvara.uitoolkit 0.12, <c>Documentation~/MVVM.md</c>): the navigator binds
    /// this view before the ViewModel loads the roster, and unbinds it when the screen closes,
    /// which also disposes every row view.</para>
    /// <para>While bound it backs <see cref="CharacterPickerViewModel.Confirm"/> with the
    /// package's <see cref="ConfirmDialog"/>, parented to this screen's root. Unbinding cancels
    /// an open dialog (which answers "no") and puts back the ViewModel's decline-everything
    /// default, so a delete is never sent without a dialog the player answered.</para>
    /// </remarks>
    public sealed class CharacterPickerView : BaseBindableView<CharacterPickerViewModel>
    {
        /// <summary>The Addressables address of <c>Assets/UI/Characters/CharacterPicker.uxml</c>.</summary>
        public const string AssetKey = "CharacterPicker";

        private const float RowHeight = 48f;

        private readonly VisualElement listSection;
        private readonly VisualElement createSection;
        private readonly ListView characters;
        private readonly Label slots;
        private readonly Button play;
        private readonly Button newCharacter;
        private readonly Button delete;
        private readonly TextField name;
        private readonly Button create;
        private readonly Button cancelCreate;
        private readonly Button retry;
        private readonly Label busy;
        private readonly Label error;

        public CharacterPickerView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.listSection = this.Root.Require<VisualElement>("list-section");
            this.createSection = this.Root.Require<VisualElement>("create-section");
            this.characters = this.Root.Require<ListView>("characters");
            this.slots = this.Root.Require<Label>("slots");
            this.play = this.Root.Require<Button>("play");
            this.newCharacter = this.Root.Require<Button>("new-character");
            this.delete = this.Root.Require<Button>("delete");
            this.name = this.Root.Require<TextField>("name");
            this.create = this.Root.Require<Button>("create");
            this.cancelCreate = this.Root.Require<Button>("cancel-create");
            this.retry = this.Root.Require<Button>("retry");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");

            // Selection is the ViewModel's (each row's button runs Select), not the list view's.
            this.characters.selectionType = SelectionType.None;
            this.characters.fixedItemHeight = RowHeight;
            this.name.maxLength = CharacterNameRules.MaxLength;
        }

        protected override void OnBind(CharacterPickerViewModel viewModel, ViewBindings bindings)
        {
            bindings.List(this.characters, viewModel.Characters, () => new CharacterRowView(viewModel.Select));
            bindings.Visible(this.listSection, nameof(CharacterPickerViewModel.ShowList));
            bindings.Visible(this.createSection, nameof(CharacterPickerViewModel.ShowCreateForm));
            bindings.Visible(this.retry, nameof(CharacterPickerViewModel.LoadFailed));
            bindings.Visible(this.busy, nameof(CharacterPickerViewModel.Busy));
            bindings.Text(this.slots, nameof(CharacterPickerViewModel.SlotsText));
            bindings.Text(this.error, nameof(CharacterPickerViewModel.Error));
            bindings.Value(this.name, nameof(CharacterPickerViewModel.NewName));
            bindings.Enabled(this.name, nameof(CharacterPickerViewModel.CanEditName));
            bindings.Command(this.play, viewModel.Play);
            bindings.Command(this.newCharacter, viewModel.NewCharacter);
            bindings.Command(this.delete, viewModel.Delete);
            bindings.Command(this.create, viewModel.Create);
            bindings.Command(this.cancelCreate, viewModel.CancelCreate);
            bindings.Command(this.retry, viewModel.Retry);

            var dialogs = new CancellationTokenSource();
            var previous = viewModel.Confirm;
            viewModel.Confirm = question => ConfirmDialog.ShowAsync(this.Root, question, "Delete", "Cancel", dialogs.Token);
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
