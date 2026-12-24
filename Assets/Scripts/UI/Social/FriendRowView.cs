namespace Scripts.UI.Social
{
    using System;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using Cuvara.UIToolkit.ViewModel;
    using UnityEngine.UIElements;

    /// <summary>Friend row showing relationship, presence, and available actions.</summary>
    public sealed class FriendRowView : BaseBindableItemView<Friend>
    {
        private readonly UICommand<string> accept;
        private readonly UICommand<string> remove;
        private readonly Label name;
        private readonly Label state;
        private readonly Label presence;
        private readonly Button acceptButton;
        private readonly Button removeButton;

        /// <summary>Creates a friend row backed by the parent screen commands.</summary>
        public FriendRowView(UICommand<string> accept, UICommand<string> remove) : base(new VisualElement())
        {
            this.accept = accept ?? throw new ArgumentNullException(nameof(accept));
            this.remove = remove ?? throw new ArgumentNullException(nameof(remove));
            this.Root.AddToClassList("social-friend-row");
            this.name = new Label { name = "name" };
            this.state = new Label { name = "state" };
            this.presence = new Label { name = "presence" };
            this.acceptButton = new Button { name = "accept", text = "Accept" };
            this.removeButton = new Button { name = "remove", text = "Remove" };
            this.Root.Add(this.name);
            this.Root.Add(this.state);
            this.Root.Add(this.presence);
            this.Root.Add(this.acceptButton);
            this.Root.Add(this.removeButton);
        }

        /// <inheritdoc />
        protected override void OnBind(ViewBindings bindings)
        {
            bindings.Clicked(this.acceptButton, () => this.accept.Execute(this.Item?.UserId));
            bindings.Clicked(this.removeButton, () => this.remove.Execute(this.Item?.UserId));
        }

        /// <inheritdoc />
        protected override void OnItemBound(Friend item)
        {
            this.name.text = item?.Username ?? string.Empty;
            this.state.text = item?.State.ToString() ?? string.Empty;
            this.presence.text = item != null && item.Online ? "Online" : "Offline";
            this.acceptButton.style.display = item?.State == FriendState.InviteReceived ? DisplayStyle.Flex : DisplayStyle.None;
            this.removeButton.style.display = item == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <inheritdoc />
        protected override void OnItemUnbound(Friend item)
        {
            this.acceptButton.style.display = DisplayStyle.None;
            this.removeButton.style.display = DisplayStyle.None;
        }
    }
}
