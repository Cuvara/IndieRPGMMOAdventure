namespace Scripts.UI.Social
{
    using System;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using Cuvara.UIToolkit.ViewModel;
    using UnityEngine.UIElements;

    /// <summary>Chat message row showing sender, filtered server text and a Report action for other players' messages.</summary>
    public sealed class ChatMessageRowView : BaseBindableItemView<ChatMessage>
    {
        private readonly Label sender;
        private readonly Label text;
        private readonly Button reportButton;
        private readonly UICommand<ChatMessage> report;
        private readonly Func<ChatMessage, bool> canReport;

        /// <summary>Creates a chat row.</summary>
        /// <param name="report">Opens the report screen for the row's message.</param>
        /// <param name="canReport">Whether the row shows Report; false for the player's own messages.</param>
        public ChatMessageRowView(UICommand<ChatMessage> report, Func<ChatMessage, bool> canReport) : base(new VisualElement())
        {
            this.report = report ?? throw new ArgumentNullException(nameof(report));
            this.canReport = canReport ?? throw new ArgumentNullException(nameof(canReport));
            this.Root.AddToClassList("social-chat-row");
            this.sender = new Label { name = "sender" };
            this.text = new Label { name = "text" };
            this.Root.Add(this.sender);
            this.reportButton = new Button { name = "report", text = "Report" };
            this.Root.Add(this.text);
            this.Root.Add(this.reportButton);
        }

        /// <inheritdoc />
        protected override void OnBind(ViewBindings bindings)
        {
            bindings.Clicked(this.reportButton, () => this.report.Execute(this.Item));
        }

        /// <inheritdoc />
        protected override void OnItemBound(ChatMessage item)
        {
            this.sender.text = item?.SenderUsername ?? string.Empty;
            this.text.text = item?.Text ?? string.Empty;
            this.reportButton.style.display = this.canReport(item) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <inheritdoc />
        protected override void OnItemUnbound(ChatMessage item)
        {
            this.reportButton.style.display = DisplayStyle.None;
        }
    }
}
