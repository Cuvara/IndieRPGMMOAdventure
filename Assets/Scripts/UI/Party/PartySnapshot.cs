namespace Scripts.UI.Party
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One server answer about a party: its id, its leader and its members, in the order the
    /// server sent them. Immutable; the screen replaces a snapshot, it never edits one.
    /// </summary>
    public readonly struct PartySnapshot
    {
        private static readonly IReadOnlyList<string> NoMembers = Array.Empty<string>();

        private readonly string partyId;
        private readonly string leaderId;
        private readonly IReadOnlyList<string> members;

        /// <param name="partyId">The party id the server assigned. Share it so others can join.</param>
        /// <param name="leaderId">The leader's user id.</param>
        /// <param name="members">The members' user ids. Null means none.</param>
        public PartySnapshot(string partyId, string leaderId, IReadOnlyList<string> members)
        {
            this.partyId = partyId ?? string.Empty;
            this.leaderId = leaderId ?? string.Empty;
            this.members = members ?? NoMembers;
        }

        /// <summary>The party id, never null.</summary>
        public string PartyId => this.partyId ?? string.Empty;

        /// <summary>The leader's user id, never null.</summary>
        public string LeaderId => this.leaderId ?? string.Empty;

        /// <summary>The members' user ids in server order, never null.</summary>
        public IReadOnlyList<string> Members => this.members ?? NoMembers;
    }
}
