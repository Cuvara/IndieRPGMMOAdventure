namespace Scripts.UI.Characters
{
    using System;

    /// <summary>One roster character as the picker sees it: the UI-side copy of the session's roster entry.</summary>
    public sealed class CharacterRosterEntry
    {
        /// <param name="id">The roster id (the <c>cid</c> the gateway token will carry). Never empty.</param>
        /// <param name="name">The character's name.</param>
        /// <param name="slot">The roster slot, 0-based.</param>
        public CharacterRosterEntry(string id, string name, int slot)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A character id is required.", nameof(id));

            this.Id = id;
            this.Name = name ?? string.Empty;
            this.Slot = slot;
        }

        /// <summary>The roster id.</summary>
        public string Id { get; }

        /// <summary>The character's name.</summary>
        public string Name { get; }

        /// <summary>The roster slot, 0-based.</summary>
        public int Slot { get; }
    }
}
