namespace Scripts.UI.Characters
{
    using System;
    using System.Collections.Generic;

    /// <summary>The account's roster as <see cref="ICharacterRosterService.ListAsync"/> returns it.</summary>
    public sealed class CharacterRosterSnapshot
    {
        /// <param name="characters">The roster entries, in any order; the picker orders them by slot.</param>
        /// <param name="maxSlots">The server's slot cap; 0 or less means unknown, and the picker then never disables Create.</param>
        public CharacterRosterSnapshot(IReadOnlyList<CharacterRosterEntry> characters, int maxSlots)
        {
            this.Characters = characters ?? Array.Empty<CharacterRosterEntry>();
            this.MaxSlots = maxSlots;
        }

        /// <summary>The roster entries.</summary>
        public IReadOnlyList<CharacterRosterEntry> Characters { get; }

        /// <summary>The slot cap, or 0 or less when the server did not say.</summary>
        public int MaxSlots { get; }
    }
}
