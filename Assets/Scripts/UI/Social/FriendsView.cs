namespace Scripts.UI.Social
{
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>Bound view for the friends screen.</summary>
    public sealed class FriendsView : BaseBindableView<FriendsViewModel>
    {
        /// <summary>Addressable or Resources key for the friends UXML.</summary>
        public const string AssetKey = "Social/SocialFriends";

        private readonly ListView friends;
        private readonly TextField user;
        private readonly Label error;
        private readonly Button add;
        private readonly Button close;

        /// <summary>Creates the friends view from its visual tree.</summary>
        public FriendsView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.friends = this.Root.Q<ListView>("friends");
            this.user = this.Root.Q<TextField>("user");
            this.error = this.Root.Q<Label>("error");
            this.add = this.Root.Q<Button>("add");
            this.close = this.Root.Q<Button>("close");
            this.friends.selectionType = SelectionType.None;
        }

        /// <inheritdoc />
        protected override void OnBind(FriendsViewModel viewModel, ViewBindings bindings)
        {
            bindings.List(this.friends, viewModel.Items, () => new FriendRowView(viewModel.Accept, viewModel.Remove, viewModel.Report, viewModel.CanReport));
            bindings.Value(this.user, nameof(FriendsViewModel.UserId));
            bindings.Text(this.error, nameof(FriendsViewModel.Error));
            bindings.Command(this.add, viewModel.Add);
            bindings.Command(this.close, viewModel.Close);
        }
    }
}
