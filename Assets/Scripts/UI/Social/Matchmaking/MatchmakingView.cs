namespace Scripts.UI.Social.Matchmaking
{
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The matchmaking screen's view: binds the status line, the content field with its hint, the
    /// Queue / Cancel / Close buttons and the notice, busy and error lines to
    /// <see cref="MatchmakingViewModel"/>. The ONLY matchmaking screen layer that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// MVVM (com.cuvara.uitoolkit, <c>Documentation~/MVVM.md</c>): the navigator binds this view
    /// before the ViewModel opens, and unbinds it when the screen closes. The view is hand-written
    /// (no UXML codegen), like <c>ReportPlayerView</c>.
    /// </remarks>
    public sealed class MatchmakingView : BaseBindableView<MatchmakingViewModel>
    {
        /// <summary>The Resources key of <c>Assets/UI/Social/Matchmaking/Resources/Social/Matchmaking.uxml</c> (the same shape as the other social screens).</summary>
        public const string AssetKey = "Social/Matchmaking";

        private readonly Label status;
        private readonly VisualElement queueSection;
        private readonly DropdownField contentId;
        private readonly Label contentHint;
        private readonly Button queue;
        private readonly Button cancel;
        private readonly Button close;
        private readonly Label notice;
        private readonly Label busy;
        private readonly Label error;

        public MatchmakingView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.status = this.Root.Require<Label>("status");
            this.queueSection = this.Root.Require<VisualElement>("queue-section");
            this.contentId = this.Root.Require<DropdownField>("content-id");
            this.contentHint = this.Root.Require<Label>("content-hint");
            this.queue = this.Root.Require<Button>("queue");
            this.cancel = this.Root.Require<Button>("cancel");
            this.close = this.Root.Require<Button>("close");
            this.notice = this.Root.Require<Label>("notice");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");
        }

        protected override void OnBind(MatchmakingViewModel viewModel, ViewBindings bindings)
        {
            bindings.Text(this.status, nameof(MatchmakingViewModel.StatusText));

            bindings.Visible(this.queueSection, nameof(MatchmakingViewModel.IsIdle));
            this.contentId.choices = new List<string>(viewModel.ContentIds);
            bindings.Visible(this.contentId, nameof(MatchmakingViewModel.HasKnownContent));
            bindings.Value(this.contentId, nameof(MatchmakingViewModel.ContentId));
            bindings.Text(this.contentHint, nameof(MatchmakingViewModel.ContentMessage));
            bindings.Command(this.queue, viewModel.Queue);

            bindings.Visible(this.cancel, nameof(MatchmakingViewModel.IsQueued));
            bindings.Command(this.cancel, viewModel.Cancel);
            bindings.Command(this.close, viewModel.Close);

            bindings.Visible(this.notice, nameof(MatchmakingViewModel.HasNotice));
            bindings.Text(this.notice, nameof(MatchmakingViewModel.NoticeText));
            bindings.Visible(this.busy, nameof(MatchmakingViewModel.Busy));
            bindings.Visible(this.error, nameof(MatchmakingViewModel.HasError));
            bindings.Text(this.error, nameof(MatchmakingViewModel.Error));
        }
    }
}
