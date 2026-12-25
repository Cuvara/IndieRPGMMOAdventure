namespace Scripts.UI.Social.Report
{
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The report-player screen's view: binds the target line, the reason dropdown, the note
    /// field, the Submit / Cancel / Close buttons and the validation, busy, error and success
    /// lines to <see cref="ReportPlayerViewModel"/>. The ONLY report screen layer that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// MVVM (com.cuvara.uitoolkit, <c>Documentation~/MVVM.md</c>): the navigator binds this view
    /// before the ViewModel opens, and unbinds it when the screen closes. The reason dropdown is
    /// two-way bound to <see cref="ReportPlayerViewModel.SelectedReason"/> (the label); the view
    /// only supplies the choices and the note's length cap.
    /// </remarks>
    public sealed class ReportPlayerView : BaseBindableView<ReportPlayerViewModel>
    {
        /// <summary>The Resources key of <c>Assets/UI/Social/Report/Resources/Social/ReportPlayer.uxml</c> (the same shape as the other social screens).</summary>
        public const string AssetKey = "Social/ReportPlayer";

        private readonly VisualElement form;
        private readonly Label target;
        private readonly Label messageNote;
        private readonly DropdownField reason;
        private readonly TextField note;
        private readonly Label noteCounter;
        private readonly Label validation;
        private readonly Button submit;
        private readonly Button cancel;
        private readonly VisualElement done;
        private readonly Label result;
        private readonly Button close;
        private readonly Label busy;
        private readonly Label error;

        public ReportPlayerView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.form = this.Root.Require<VisualElement>("form");
            this.target = this.Root.Require<Label>("target");
            this.messageNote = this.Root.Require<Label>("message-note");
            this.reason = this.Root.Require<DropdownField>("reason");
            this.note = this.Root.Require<TextField>("note");
            this.noteCounter = this.Root.Require<Label>("note-counter");
            this.validation = this.Root.Require<Label>("validation");
            this.submit = this.Root.Require<Button>("submit");
            this.cancel = this.Root.Require<Button>("cancel");
            this.done = this.Root.Require<VisualElement>("done");
            this.result = this.Root.Require<Label>("result");
            this.close = this.Root.Require<Button>("close");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");

            // The server refuses a note over 500 bytes; the field stops typing at 500 characters
            // and the ViewModel's byte check covers multi-byte text.
            this.note.multiline = true;
            this.note.maxLength = ReportPlayerViewModel.MaxNoteBytes;
            this.reason.choices = new List<string>(ReportReasons.ChoiceLabels);
        }

        protected override void OnBind(ReportPlayerViewModel viewModel, ViewBindings bindings)
        {
            bindings.Visible(this.form, nameof(ReportPlayerViewModel.ShowForm));
            bindings.Text(this.target, nameof(ReportPlayerViewModel.TargetLabel));
            bindings.Visible(this.messageNote, nameof(ReportPlayerViewModel.HasMessage));
            bindings.Value(this.reason, nameof(ReportPlayerViewModel.SelectedReason));
            bindings.Value(this.note, nameof(ReportPlayerViewModel.Note));
            bindings.Text(this.noteCounter, nameof(ReportPlayerViewModel.NoteCounter));
            bindings.Visible(this.validation, nameof(ReportPlayerViewModel.HasValidationError));
            bindings.Text(this.validation, nameof(ReportPlayerViewModel.ValidationError));
            bindings.Command(this.submit, viewModel.Submit);
            bindings.Command(this.cancel, viewModel.Cancel);

            bindings.Visible(this.done, nameof(ReportPlayerViewModel.Succeeded));
            bindings.Text(this.result, nameof(ReportPlayerViewModel.ResultText));
            bindings.Command(this.close, viewModel.Cancel);

            bindings.Visible(this.busy, nameof(ReportPlayerViewModel.Busy));
            bindings.Visible(this.error, nameof(ReportPlayerViewModel.HasError));
            bindings.Text(this.error, nameof(ReportPlayerViewModel.Error));
        }
    }
}
