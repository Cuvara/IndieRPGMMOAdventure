namespace Scripts.UI.Characters
{
    using System;

    /// <summary>The character picker's answer: the character to play.</summary>
    public sealed class CharacterPickResult
    {
        public CharacterPickResult(string id, string name, bool created)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A character id is required.", nameof(id));

            this.Id = id;
            this.Name = name ?? string.Empty;
            this.Created = created;
        }

        /// <summary>The roster id to put in <c>CharacterSelectionState</c> (ADR-31).</summary>
        public string Id { get; }

        /// <summary>The character's name.</summary>
        public string Name { get; }

        /// <summary>True when the character was created on this visit to the picker.</summary>
        public bool Created { get; }
    }
}
