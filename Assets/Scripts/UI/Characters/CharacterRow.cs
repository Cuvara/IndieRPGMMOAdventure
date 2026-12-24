namespace Scripts.UI.Characters
{
    using System;
    using Cuvara.UIToolkit.ViewModel;
    using Unity.Properties;

    /// <summary>
    /// One row of the character picker's list: a roster entry plus whether it is the selected
    /// one. The picker owns the rows and is the only writer of <see cref="Selected"/>.
    /// </summary>
    public sealed class CharacterRow : BindableViewModel
    {
        private bool selected;

        public CharacterRow(CharacterRosterEntry entry)
        {
            this.Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        }

        /// <summary>The roster entry this row shows.</summary>
        public CharacterRosterEntry Entry { get; }

        /// <summary>The roster id.</summary>
        [CreateProperty]
        public string Id => this.Entry.Id;

        /// <summary>The character's name.</summary>
        [CreateProperty]
        public string Name => this.Entry.Name;

        /// <summary>The roster slot, 0-based.</summary>
        [CreateProperty]
        public int Slot => this.Entry.Slot;

        /// <summary>The slot as the player reads it, 1-based.</summary>
        [CreateProperty]
        public string SlotText => "Slot " + (this.Entry.Slot + 1);

        /// <summary>True while this row is the picker's selection.</summary>
        [CreateProperty]
        public bool Selected
        {
            get => this.selected;
            internal set => this.Set(ref this.selected, value);
        }
    }
}
