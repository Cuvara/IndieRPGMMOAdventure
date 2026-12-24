namespace Scripts.UI.Party
{
    using System;

    /// <summary>
    /// One member row of the party screen: the member's user id and whether that member is the
    /// leader or the player. Immutable; built from a <see cref="PartySnapshot"/>.
    /// </summary>
    public sealed class PartyMemberRow : IEquatable<PartyMemberRow>
    {
        public PartyMemberRow(string userId, bool isLeader, bool isYou)
        {
            this.UserId = userId ?? string.Empty;
            this.IsLeader = isLeader;
            this.IsYou = isYou;
        }

        /// <summary>The member's user id.</summary>
        public string UserId { get; }

        /// <summary>True when this member leads the party.</summary>
        public bool IsLeader { get; }

        /// <summary>True when this member is the signed-in player.</summary>
        public bool IsYou { get; }

        public bool Equals(PartyMemberRow other)
        {
            return other != null
                && string.Equals(this.UserId, other.UserId, StringComparison.Ordinal)
                && this.IsLeader == other.IsLeader
                && this.IsYou == other.IsYou;
        }

        public override bool Equals(object obj) => this.Equals(obj as PartyMemberRow);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = StringComparer.Ordinal.GetHashCode(this.UserId);
                hash = (hash * 397) ^ (this.IsLeader ? 1 : 0);
                return (hash * 397) ^ (this.IsYou ? 2 : 0);
            }
        }

        public override string ToString()
        {
            return this.UserId + (this.IsLeader ? " (leader)" : string.Empty) + (this.IsYou ? " (you)" : string.Empty);
        }
    }
}
