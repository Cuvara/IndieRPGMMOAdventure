namespace Scripts.UI.Social
{
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>Bound view for the zone chat screen.</summary>
    public sealed class SocialChatView : BaseBindableView<SocialChatViewModel>
    {
        /// <summary>Addressable or Resources key for the chat UXML.</summary>
        public const string AssetKey = "Social/SocialChat";

        private readonly ListView messages;
        private readonly TextField input;
        private readonly Label error;
        private readonly Button send;
        private readonly Button close;

        /// <summary>Creates the chat view from its visual tree.</summary>
        public SocialChatView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.messages = this.Root.Q<ListView>("messages");
            this.input = this.Root.Q<TextField>("input");
            this.error = this.Root.Q<Label>("error");
            this.send = this.Root.Q<Button>("send");
            this.close = this.Root.Q<Button>("close");
            this.messages.selectionType = SelectionType.None;
        }

        /// <inheritdoc />
        protected override void OnBind(SocialChatViewModel viewModel, ViewBindings bindings)
        {
            bindings.List(this.messages, viewModel.Messages, () => new ChatMessageRowView(viewModel.Report, viewModel.CanReport));
            bindings.Value(this.input, nameof(SocialChatViewModel.Input));
            bindings.Text(this.error, nameof(SocialChatViewModel.Error));
            bindings.Command(this.send, viewModel.Send);
            bindings.Command(this.close, viewModel.Close);
        }
    }
}
