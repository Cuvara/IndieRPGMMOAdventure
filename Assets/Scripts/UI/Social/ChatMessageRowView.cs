namespace Scripts.UI.Social
{
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>Chat message row showing sender and filtered server text.</summary>
    public sealed class ChatMessageRowView : BaseBindableItemView<ChatMessage>
    {
        private readonly Label sender;
        private readonly Label text;

        /// <summary>Creates a chat row.</summary>
        public ChatMessageRowView() : base(new VisualElement())
        {
            this.Root.AddToClassList("social-chat-row");
            this.sender = new Label { name = "sender" };
            this.text = new Label { name = "text" };
            this.Root.Add(this.sender);
            this.Root.Add(this.text);
        }

        /// <inheritdoc />
        protected override void OnBind(ViewBindings bindings)
        {
        }

        /// <inheritdoc />
        protected override void OnItemBound(ChatMessage item)
        {
            this.sender.text = item?.SenderUsername ?? string.Empty;
            this.text.text = item?.Text ?? string.Empty;
        }
    }
}
