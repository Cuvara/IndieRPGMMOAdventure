namespace Scripts.UI.Social
{
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>Bound view for the guild screen.</summary>
    public sealed class GuildView : BaseBindableView<GuildViewModel>
    {
        /// <summary>Addressable or Resources key for the guild UXML.</summary>
        public const string AssetKey = "Social/SocialGuild";

        private readonly ListView members;
        private readonly TextField user;
        private readonly Label guild;
        private readonly Label error;
        private readonly Button invite;
        private readonly Button leave;
        private readonly Button close;

        /// <summary>Creates the guild view from its visual tree.</summary>
        public GuildView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.members = this.Root.Q<ListView>("members");
            this.user = this.Root.Q<TextField>("user");
            this.guild = this.Root.Q<Label>("guild");
            this.error = this.Root.Q<Label>("error");
            this.invite = this.Root.Q<Button>("invite");
            this.leave = this.Root.Q<Button>("leave");
            this.close = this.Root.Q<Button>("close");
            this.members.selectionType = SelectionType.None;
        }

        /// <inheritdoc />
        protected override void OnBind(GuildViewModel viewModel, ViewBindings bindings)
        {
            bindings.List(this.members, viewModel.Members, () => new GuildMemberRowView());
            bindings.Value(this.user, nameof(GuildViewModel.InviteUserId));
            bindings.Text(this.guild, nameof(GuildViewModel.GuildName));
            bindings.Text(this.error, nameof(GuildViewModel.Error));
            bindings.Command(this.invite, viewModel.Invite);
            bindings.Command(this.leave, viewModel.Leave);
            bindings.Command(this.close, viewModel.Close);
        }
    }
}
