namespace Scripts.UI.Characters
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>
    /// The character picker's ViewModel (MVVM, com.cuvara.uitoolkit 0.12): lists the account's
    /// roster, creates a character, deletes one after a confirmation, and plays the selected
    /// one (ADR-31). The screen has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>The roster is loaded on open.</b> <see cref="OnInitializeAsync"/> starts
    /// <see cref="LoadAsync"/> on the screen's lifetime token without awaiting it, so the screen
    /// shows at once with <see cref="Busy"/> set. A failed load sets <see cref="Error"/> and
    /// <see cref="LoadFailed"/>, and <see cref="Retry"/> loads again. An empty roster shows the
    /// create form directly (<see cref="ShowCreateForm"/>); otherwise the first character, in
    /// slot order, is selected.</para>
    /// <para><b>The result leaves through <see cref="CharacterPickerGate"/>.</b>
    /// <see cref="Play"/> completes the gate with the selected character, then pops the screen;
    /// the session flow waiting on the gate puts the id in <c>CharacterSelectionState</c> and
    /// asks for the gateway token. A failed create or delete shows in <see cref="Error"/> and
    /// leaves the gate open.</para>
    /// <para><b>The server is authoritative.</b> <see cref="CharacterNameRules"/> only catches
    /// an empty or over-long name before the round trip; any other refusal is the server's, and
    /// its text is what <see cref="Error"/> shows. <see cref="Full"/> uses the cap the server
    /// reported, and the server still enforces it.</para>
    /// <para><b>Closing the screen cancels a pending request.</b> Requests run on the screen's
    /// lifetime token; a cancelled request sets no error and changes nothing. Every command is
    /// disabled while <see cref="Busy"/>. No UI Toolkit type is used here:
    /// <see cref="CharacterPickerView"/> is the only layer that knows UI Toolkit, and it is
    /// also what backs <see cref="Confirm"/> with the package's <c>ConfirmDialog</c>.</para>
    /// </remarks>
    public sealed class CharacterPickerViewModel : BaseScreenViewModel
    {
        /// <summary>Shown when a request returns without a usable character.</summary>
        public const string NoCharacterReturned = "The server returned no character.";

        private readonly ICharacterRosterService service;
        private readonly CharacterPickerGate gate;
        private readonly Func<Exception, string> describe;
        private readonly HashSet<string> createdHere = new HashSet<string>(StringComparer.Ordinal);
        private CharacterRow selected;
        private string newName = string.Empty;
        private string error = string.Empty;
        private bool busy;
        private bool loaded;
        private bool loadFailed;
        private bool creating;
        private int maxSlots;

        /// <param name="service">Reads and changes the roster.</param>
        /// <param name="gate">Receives the character to play.</param>
        /// <param name="describe">
        /// Turns a failure into the player-facing <see cref="Error"/> text. Null means
        /// <see cref="Exception.Message"/>. The session layer supplies its own wording, because
        /// this assembly cannot reference it.
        /// </param>
        public CharacterPickerViewModel(ICharacterRosterService service, CharacterPickerGate gate, Func<Exception, string> describe = null)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.gate = gate ?? throw new ArgumentNullException(nameof(gate));
            this.describe = describe ?? (exception => exception.Message);
            this.PopScreen = () => this.Nav.PopAsync();

            // No confirmation surface until the view binds one: a delete is never sent unconfirmed.
            this.Confirm = _ => UniTask.FromResult(false);

            this.Retry = this.AsyncCommand(this.LoadAsync, () => !this.busy && this.loadFailed);
            this.Select = new UICommand<string>(this.SelectById, () => !this.busy);
            this.NewCharacter = new UICommand(this.OpenCreateForm, () => !this.busy && this.loaded && !this.creating && !this.IsFull() && this.Characters.Count > 0);
            this.CancelCreate = new UICommand(this.CloseCreateForm, () => !this.busy && this.creating && this.Characters.Count > 0);
            this.Create = this.AsyncCommand(this.CreateAsync, () => !this.busy && this.loaded && !this.IsFull());
            this.Play = new UICommand(this.PlaySelected, () => !this.busy && this.selected != null);
            this.Delete = this.AsyncCommand(this.DeleteAsync, () => !this.busy && this.selected != null);
        }

        /// <summary>The roster, in slot order. Get-only: the view captures the instance at bind time.</summary>
        public BindableList<CharacterRow> Characters { get; } = new BindableList<CharacterRow>();

        /// <summary>The selected row, or null.</summary>
        public CharacterRow Selected => this.selected;

        /// <summary>The selected row's index in <see cref="Characters"/>, or -1.</summary>
        [CreateProperty]
        public int SelectedIndex => this.selected == null ? -1 : this.Characters.IndexOf(this.selected);

        /// <summary>True while a character is selected; <see cref="Play"/> and <see cref="Delete"/> need one.</summary>
        [CreateProperty]
        public bool HasSelection => this.selected != null;

        /// <summary>The new character's name field (two-way).</summary>
        [CreateProperty]
        public string NewName
        {
            get => this.newName;
            set => this.Set(ref this.newName, value ?? string.Empty);
        }

        /// <summary>The last failure, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>True while the roster loads or a create or delete is in flight (a delete's confirmation included).</summary>
        [CreateProperty]
        public bool Busy
        {
            get => this.busy;
            private set
            {
                if (this.Set(ref this.busy, value)) this.Refresh();
            }
        }

        /// <summary>The inverse of <see cref="Busy"/>.</summary>
        [CreateProperty]
        public bool Idle => !this.busy;

        /// <summary>True once the roster has loaded.</summary>
        [CreateProperty]
        public bool Loaded => this.loaded;

        /// <summary>True when the last load failed; <see cref="Retry"/> is then enabled.</summary>
        [CreateProperty]
        public bool LoadFailed => this.loadFailed;

        /// <summary>True when the roster loaded and has no character.</summary>
        [CreateProperty]
        public bool Empty => this.loaded && this.Characters.Count == 0;

        /// <summary>True when the roster loaded and has at least one character: the list shows.</summary>
        [CreateProperty]
        public bool ShowList => this.loaded && this.Characters.Count > 0;

        /// <summary>True when the create form shows: always for an empty roster, otherwise after <see cref="NewCharacter"/>.</summary>
        [CreateProperty]
        public bool ShowCreateForm => this.loaded && !this.IsFull() && (this.creating || this.Characters.Count == 0);

        /// <summary>True when the roster holds the server's cap (<see cref="MaxSlots"/> &gt; 0); <see cref="Create"/> is then disabled.</summary>
        [CreateProperty]
        public bool Full => this.IsFull();

        /// <summary>The slot cap the server reported; 0 or less when it did not say.</summary>
        [CreateProperty]
        public int MaxSlots => this.maxSlots;

        /// <summary>"N / MAX characters", or "N characters" when the cap is unknown; empty until loaded.</summary>
        [CreateProperty]
        public string SlotsText
        {
            get
            {
                if (!this.loaded) return string.Empty;
                return this.maxSlots > 0
                    ? this.Characters.Count + " / " + this.maxSlots + " characters"
                    : this.Characters.Count + " characters";
            }
        }

        /// <summary>True while the name field is editable: the same condition as <see cref="Create"/>.</summary>
        [CreateProperty]
        public bool CanEditName => !this.busy && this.loaded && !this.IsFull();

        /// <summary>Loads the roster again after a failed load.</summary>
        public AsyncUICommand Retry { get; }

        /// <summary>Selects the character with the given roster id. Enabled while not <see cref="Busy"/>.</summary>
        public UICommand<string> Select { get; }

        /// <summary>Shows the create form over a non-empty roster. Disabled when the roster is full.</summary>
        public UICommand NewCharacter { get; }

        /// <summary>Hides the create form again (only when there is a list to go back to).</summary>
        public UICommand CancelCreate { get; }

        /// <summary>Creates a character named <see cref="NewName"/> and selects it. Disabled when the roster is full.</summary>
        public AsyncUICommand Create { get; }

        /// <summary>Completes the gate with the selected character and closes the screen.</summary>
        public UICommand Play { get; }

        /// <summary>Deletes the selected character after <see cref="Confirm"/> says yes.</summary>
        public AsyncUICommand Delete { get; }

        /// <summary>
        /// Closes the screen after <see cref="Play"/>. Defaults to the navigator's
        /// <c>PopAsync</c>; internal so EditMode tests replace it and run without a navigator.
        /// </summary>
        internal Func<UniTask> PopScreen { get; set; }

        /// <summary>
        /// Asks the player to confirm a delete; true means delete. <see cref="CharacterPickerView"/>
        /// backs it with com.cuvara.uitoolkit's <c>ConfirmDialog</c> while bound. The default,
        /// with no view bound, answers false. Internal so EditMode tests answer it directly.
        /// </summary>
        internal Func<string, UniTask<bool>> Confirm { get; set; }

        /// <summary>The confirmation question <see cref="Delete"/> asks for <paramref name="name"/>.</summary>
        public static string DeleteQuestion(string name)
        {
            return "Delete " + name + "? The character leaves your roster.";
        }

        /// <summary>
        /// Loads the roster. Started by <see cref="OnInitializeAsync"/> and by <see cref="Retry"/>;
        /// internal so EditMode tests run it without a navigator. Never throws.
        /// </summary>
        internal async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            if (this.busy || cancellationToken.IsCancellationRequested) return;

            this.Error = string.Empty;
            this.SetLoadFailed(false);
            this.Busy = true;
            CharacterRosterSnapshot roster;
            try
            {
                roster = await this.service.ListAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The screen closed mid-request: nothing to report.
                this.Busy = false;
                return;
            }
            catch (Exception exception)
            {
                this.Error = this.describe(exception);
                this.SetLoadFailed(true);
                this.Busy = false;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                this.Busy = false;
                return;
            }

            if (roster == null)
            {
                this.Error = NoCharacterReturned;
                this.SetLoadFailed(true);
                this.Busy = false;
                return;
            }

            var rows = new List<CharacterRow>(roster.Characters.Count);
            foreach (var entry in roster.Characters)
            {
                if (entry != null) rows.Add(new CharacterRow(entry));
            }

            rows.Sort(CompareRows);
            this.Characters.ReplaceAll(rows);
            this.maxSlots = roster.MaxSlots;
            this.loaded = true;
            this.creating = false;
            this.SetSelected(rows.Count > 0 ? rows[0] : null);
            this.Busy = false;
            this.Refresh();
        }

        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.LoadAsync(cancellationToken).Forget();
            return UniTask.CompletedTask;
        }

        protected override bool OnBackRequested()
        {
            // Back closes the create form when there is a list behind it; the picker itself is
            // never dismissed by Back, because the session flow waits on its gate.
            if (this.creating && this.Characters.Count > 0 && !this.busy)
            {
                this.CloseCreateForm();
            }

            return true;
        }

        private static int CompareRows(CharacterRow left, CharacterRow right)
        {
            var bySlot = left.Slot.CompareTo(right.Slot);
            return bySlot != 0 ? bySlot : string.CompareOrdinal(left.Id, right.Id);
        }

        private bool IsFull()
        {
            return this.maxSlots > 0 && this.Characters.Count >= this.maxSlots;
        }

        private void SelectById(string id)
        {
            if (this.busy || string.IsNullOrEmpty(id)) return;

            foreach (var row in this.Characters)
            {
                if (string.Equals(row.Id, id, StringComparison.Ordinal))
                {
                    this.SetSelected(row);
                    return;
                }
            }
        }

        private void SetSelected(CharacterRow row)
        {
            if (ReferenceEquals(this.selected, row)) return;

            if (this.selected != null) this.selected.Selected = false;
            this.selected = row;
            if (row != null) row.Selected = true;
            this.NotifyAlso(nameof(this.SelectedIndex), nameof(this.HasSelection));
            this.Play.RaiseCanExecuteChanged();
            this.Delete.RaiseCanExecuteChanged();
        }

        private void SetLoadFailed(bool value)
        {
            if (this.loadFailed == value) return;

            this.loadFailed = value;
            this.NotifyAlso(nameof(this.LoadFailed));
            this.Retry.RaiseCanExecuteChanged();
        }

        private void OpenCreateForm()
        {
            if (this.busy || !this.loaded || this.IsFull()) return;

            this.creating = true;
            this.Error = string.Empty;
            this.Refresh();
        }

        private void CloseCreateForm()
        {
            this.creating = false;
            this.NewName = string.Empty;
            this.Error = string.Empty;
            this.Refresh();
        }

        private async UniTask CreateAsync(CancellationToken cancellationToken)
        {
            if (this.busy || !this.loaded || this.IsFull() || cancellationToken.IsCancellationRequested) return;

            var problem = CharacterNameRules.Validate(this.newName);
            if (problem != null)
            {
                this.Error = problem;
                return;
            }

            var name = CharacterNameRules.Normalize(this.newName);
            this.Error = string.Empty;
            this.Busy = true;
            CharacterRosterEntry entry;
            try
            {
                entry = await this.service.CreateAsync(name, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                this.Busy = false;
                return;
            }
            catch (Exception exception)
            {
                this.Error = this.describe(exception);
                this.Busy = false;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                // The request finished after the screen closed; nobody is looking.
                this.Busy = false;
                return;
            }

            if (entry == null)
            {
                this.Error = NoCharacterReturned;
                this.Busy = false;
                return;
            }

            var row = new CharacterRow(entry);
            this.Characters.Insert(this.InsertionIndex(row), row);
            this.createdHere.Add(entry.Id);
            this.creating = false;
            this.NewName = string.Empty;
            this.SetSelected(row);
            this.Busy = false;
            this.Refresh();
        }

        private int InsertionIndex(CharacterRow row)
        {
            for (var i = 0; i < this.Characters.Count; ++i)
            {
                if (CompareRows(row, this.Characters[i]) < 0) return i;
            }

            return this.Characters.Count;
        }

        private void PlaySelected()
        {
            if (this.busy || this.selected == null) return;

            var row = this.selected;

            // Busy stays true: the screen is closing, so no second choice may start.
            this.Busy = true;
            this.gate.TryComplete(new CharacterPickResult(row.Id, row.Name, this.createdHere.Contains(row.Id)));
            this.PopScreen().Forget();
        }

        private async UniTask DeleteAsync(CancellationToken cancellationToken)
        {
            if (this.busy || this.selected == null || cancellationToken.IsCancellationRequested) return;

            var row = this.selected;
            this.Error = string.Empty;
            this.Busy = true;
            try
            {
                if (!await this.Confirm(DeleteQuestion(row.Name)) || cancellationToken.IsCancellationRequested)
                {
                    this.Busy = false;
                    return;
                }

                await this.service.DeleteAsync(row.Id, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                this.Busy = false;
                return;
            }
            catch (Exception exception)
            {
                this.Error = this.describe(exception);
                this.Busy = false;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                this.Busy = false;
                return;
            }

            var index = this.Characters.IndexOf(row);
            if (index >= 0) this.Characters.RemoveAt(index);
            this.createdHere.Remove(row.Id);
            if (ReferenceEquals(this.selected, row))
            {
                this.SetSelected(this.Characters.Count == 0 ? null : this.Characters[Math.Min(Math.Max(index, 0), this.Characters.Count - 1)]);
            }

            this.Busy = false;
            this.Refresh();
        }

        private void Refresh()
        {
            this.NotifyAlso(
                nameof(this.Idle),
                nameof(this.Loaded),
                nameof(this.Empty),
                nameof(this.ShowList),
                nameof(this.ShowCreateForm),
                nameof(this.Full),
                nameof(this.MaxSlots),
                nameof(this.SlotsText),
                nameof(this.CanEditName),
                nameof(this.SelectedIndex),
                nameof(this.HasSelection));
            this.Retry.RaiseCanExecuteChanged();
            this.Select.RaiseCanExecuteChanged();
            this.NewCharacter.RaiseCanExecuteChanged();
            this.CancelCreate.RaiseCanExecuteChanged();
            this.Create.RaiseCanExecuteChanged();
            this.Play.RaiseCanExecuteChanged();
            this.Delete.RaiseCanExecuteChanged();
        }
    }
}
