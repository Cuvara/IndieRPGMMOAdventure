namespace Scripts.UI.Party
{
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// One row of the party screen's member list: the member's user id with a "Leader" and a
    /// "You" badge. Display only: the party protocol offers no per-member action (no kick, no
    /// promote), so the row has no button.
    /// </summary>
    /// <remarks>
    /// Built once per visible list slot and re-pointed at a row on bind. A
    /// <see cref="PartyMemberRow"/> is an immutable snapshot of the server's party (the
    /// ViewModel replaces rows, it never edits one), so the texts are applied when a row is bound
    /// rather than through property bindings, and cleared when it is unbound.
    /// </remarks>
    public sealed class PartyMemberRowView : BaseBindableItemView<PartyMemberRow>
    {
        public const string RowClass = "party-row";
        public const string YouClass = "party-row--you";

        private readonly Label name;
        private readonly Label leader;
        private readonly Label you;

        public PartyMemberRowView() : base(new VisualElement())
        {
            this.Root.AddToClassList(RowClass);

            this.name = new Label { name = "member-id" };
            this.name.AddToClassList("party-row__name");
            this.leader = new Label { name = "leader", text = "Leader" };
            this.leader.AddToClassList("party-row__badge");
            this.leader.AddToClassList("party-row__badge--leader");
            this.you = new Label { name = "you", text = "You" };
            this.you.AddToClassList("party-row__badge");

            this.Root.Add(this.name);
            this.Root.Add(this.leader);
            this.Root.Add(this.you);
            this.ClearRow();
        }

        protected override void OnBind(ViewBindings bindings)
        {
            // Nothing to wire: the row shows an immutable snapshot and has no action.
        }

        protected override void OnItemBound(PartyMemberRow row)
        {
            if (row == null)
            {
                this.ClearRow();
                return;
            }

            this.name.text = row.UserId;
            this.leader.style.display = row.IsLeader ? DisplayStyle.Flex : DisplayStyle.None;
            this.you.style.display = row.IsYou ? DisplayStyle.Flex : DisplayStyle.None;
            this.Root.EnableInClassList(YouClass, row.IsYou);
        }

        protected override void OnItemUnbound(PartyMemberRow row)
        {
            // A pooled slot keeps nothing from the row it last showed.
            this.ClearRow();
        }

        private void ClearRow()
        {
            this.name.text = string.Empty;
            this.leader.style.display = DisplayStyle.None;
            this.you.style.display = DisplayStyle.None;
            this.Root.EnableInClassList(YouClass, false);
        }
    }
}
