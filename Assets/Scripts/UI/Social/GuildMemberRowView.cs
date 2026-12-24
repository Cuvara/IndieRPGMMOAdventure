namespace Scripts.UI.Social
{
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>Guild member row showing display name and role.</summary>
    public sealed class GuildMemberRowView : BaseBindableItemView<GuildMember>
    {
        private readonly Label name;
        private readonly Label role;

        /// <summary>Creates a guild member row.</summary>
        public GuildMemberRowView() : base(new VisualElement())
        {
            this.Root.AddToClassList("social-guild-member-row");
            this.name = new Label { name = "name" };
            this.role = new Label { name = "role" };
            this.Root.Add(this.name);
            this.Root.Add(this.role);
        }

        /// <inheritdoc />
        protected override void OnBind(ViewBindings bindings)
        {
        }

        /// <inheritdoc />
        protected override void OnItemBound(GuildMember item)
        {
            this.name.text = item?.Username ?? string.Empty;
            this.role.text = item?.Role.ToString() ?? string.Empty;
        }
    }
}
