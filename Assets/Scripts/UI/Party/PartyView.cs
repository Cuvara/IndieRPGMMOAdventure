namespace Scripts.UI.Party
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The party screen's view: binds the member list, the party id, the member count, the join
    /// field, the Create / Join / Leave / Refresh / Close buttons and the empty, busy and error
    /// lines to <see cref="PartyViewModel"/>. The ONLY party screen layer that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// <para>MVVM (com.cuvara.uitoolkit, <c>Documentation~/MVVM.md</c>): the navigator binds this
    /// view before the ViewModel reads the party, and unbinds it when the screen closes, which
    /// also disposes every row view.</para>
    /// <para>The party id is a selectable <see cref="Label"/>, so a player can select and copy it
    /// to share with whoever should join.</para>
    /// </remarks>
    public sealed class PartyView : BaseBindableView<PartyViewModel>
    {
        /// <summary>The Addressables address of <c>Assets/UI/Party/Party.uxml</c>.</summary>
        public const string AssetKey = "Party";

        private const float RowHeight = 40f;

        private readonly VisualElement partySection;
        private readonly Label partyId;
        private readonly Label count;
        private readonly ListView members;
        private readonly Button leave;
        private readonly VisualElement noPartySection;
        private readonly Label empty;
        private readonly Button create;
        private readonly TextField joinId;
        private readonly Button join;
        private readonly Button refresh;
        private readonly Button close;
        private readonly Label busy;
        private readonly Label error;

        public PartyView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.partySection = this.Root.Require<VisualElement>("party");
            this.partyId = this.Root.Require<Label>("party-id");
            this.count = this.Root.Require<Label>("count");
            this.members = this.Root.Require<ListView>("members");
            this.leave = this.Root.Require<Button>("leave");
            this.noPartySection = this.Root.Require<VisualElement>("no-party");
            this.empty = this.Root.Require<Label>("empty");
            this.create = this.Root.Require<Button>("create");
            this.joinId = this.Root.Require<TextField>("join-id");
            this.join = this.Root.Require<Button>("join");
            this.refresh = this.Root.Require<Button>("refresh");
            this.close = this.Root.Require<Button>("close");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");

            this.partyId.selection.isSelectable = true;
            this.members.selectionType = SelectionType.None;
            this.members.fixedItemHeight = RowHeight;
        }

        protected override void OnBind(PartyViewModel viewModel, ViewBindings bindings)
        {
            bindings.Visible(this.partySection, nameof(PartyViewModel.InParty));
            bindings.Text(this.partyId, nameof(PartyViewModel.PartyId));
            bindings.Text(this.count, nameof(PartyViewModel.MemberCountLabel));
            bindings.List(this.members, viewModel.Members, () => new PartyMemberRowView());
            bindings.Command(this.leave, viewModel.Leave);
            bindings.Command(this.refresh, viewModel.Refresh);
            bindings.Visible(this.refresh, nameof(PartyViewModel.InParty));

            bindings.Visible(this.noPartySection, nameof(PartyViewModel.NotInParty));
            bindings.Text(this.empty, nameof(PartyViewModel.EmptyCaption));
            bindings.Command(this.create, viewModel.Create);
            bindings.Value(this.joinId, nameof(PartyViewModel.JoinPartyId));
            bindings.Command(this.join, viewModel.Join);

            bindings.Command(this.close, viewModel.Close);

            bindings.Visible(this.busy, nameof(PartyViewModel.Busy));
            bindings.Visible(this.error, nameof(PartyViewModel.HasError));
            bindings.Text(this.error, nameof(PartyViewModel.Error));
        }
    }
}
