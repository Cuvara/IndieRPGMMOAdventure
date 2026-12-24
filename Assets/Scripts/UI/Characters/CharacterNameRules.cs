namespace Scripts.UI.Characters
{
    /// <summary>
    /// The client-side pre-check of a new character's name. It catches only what needs no server
    /// round trip: an empty name and one over the server's length cap.
    /// </summary>
    /// <remarks>
    /// <para><b>The server is authoritative.</b> The Nakama <c>character</c> module
    /// (<c>rpg-mmo-server/backend/nakama/character/character.go</c>, <c>ValidateName</c>) accepts
    /// 3 to 16 bytes of <c>^[A-Za-z0-9_]+$</c>, and marks every one of those limits a placeholder
    /// pending design (ADR-31). This class mirrors only the upper bound,
    /// <see cref="MaxLength"/>, so the text field can cap input. The minimum length and the
    /// alphabet stay with the server, whose refusal the picker shows: a placeholder rule copied
    /// here would go stale the day design changes it.</para>
    /// <para>The name is trimmed before it is checked and sent. The server does not trim, but its
    /// alphabet has no whitespace, so trimming never turns an accepted name into a refused one.</para>
    /// </remarks>
    public static class CharacterNameRules
    {
        /// <summary>The server's <c>NameMaxLength</c> (16, a placeholder).</summary>
        public const int MaxLength = 16;

        /// <summary>Shown when Create is pressed with an empty (or blank) name.</summary>
        public const string MissingName = "Enter a name for your character.";

        /// <summary>Shown when the trimmed name is longer than <see cref="MaxLength"/>.</summary>
        public static readonly string TooLong = "A character name is at most " + MaxLength + " characters.";

        /// <summary>The name as it is checked and sent: trimmed, never null.</summary>
        public static string Normalize(string name)
        {
            return name == null ? string.Empty : name.Trim();
        }

        /// <summary>The player-facing problem with <paramref name="name"/>, or null when it may be sent.</summary>
        public static string Validate(string name)
        {
            var trimmed = Normalize(name);
            if (trimmed.Length == 0) return MissingName;
            if (trimmed.Length > MaxLength) return TooLong;
            return null;
        }
    }
}
