namespace Scripts.UI.Party
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>
    /// The party screen's ViewModel (MVVM on com.cuvara.uitoolkit): the player's party as member
    /// rows, its id and member count, and the create / join / leave / refresh intents. The
    /// screen has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>The server's view is the only state.</b> Every command only calls the matching
    /// <see cref="IPartyClient"/> method. The rendered party changes only from the snapshot a
    /// call returns (create, join, refresh), from <see cref="IPartyClient.Current"/> after a
    /// leave completes, or from <see cref="IPartyClient.Changed"/>; nothing here adds, removes
    /// or reorders a member. Until the seam answers, the screen shows what it showed before,
    /// with <see cref="Busy"/> set.</para>
    /// <para><b>The member cap is the server's.</b> <see cref="PartyMaxMembers"/> mirrors the
    /// server cap for the "n/4" label only; the screen renders every member the server sends
    /// and never refuses a join locally because a party looks full. Joining or creating while
    /// already in a party is disabled (the buttons), not refused.</para>
    /// <para><b>Errors.</b> A refusal shows only the server's own message
    /// (<see cref="PartyClientException.ServerMessage"/>), shortened to one line
    /// (<see cref="DescribeError"/>); any other failure shows <see cref="UnreachableText"/>.
    /// The diagnostic (<see cref="Exception.Message"/>: RPC name, status codes, cause) goes to
    /// <see cref="Log"/>, never to the screen. The next answered call clears the line.</para>
    /// <para><b>Lifetime.</b> <see cref="OnInitializeAsync"/> subscribes to
    /// <see cref="IPartyClient.Changed"/> on the screen's <see cref="ScreenSubscriptions"/>,
    /// shows <see cref="IPartyClient.Current"/>, and when the player is in a party reads it
    /// again once (<see cref="IPartyClient.GetAsync"/>) without awaiting it. Closing the screen
    /// unsubscribes and cancels every pending call; a command after that calls nothing.</para>
    /// <para><b>Seams.</b> <see cref="PopScreen"/> defaults to the navigator's
    /// <c>PopAsync</c>; <see cref="OpenAsync"/> is the body of the initialisation. Both are
    /// internal so EditMode tests run without a navigator.</para>
    /// </remarks>
    public sealed class PartyViewModel : BaseScreenViewModel
    {
        /// <summary>The server's party size cap, mirrored for the count label only. The server enforces it.</summary>
        public const int PartyMaxMembers = 4;

        /// <summary>The caption shown while the player is in no party.</summary>
        public const string EmptyText = "You are not in a party.";

        /// <summary>The error line for a call that never got the server's answer.</summary>
        public const string UnreachableText = "Party service is unreachable. Try again.";

        /// <summary>The error line for a refusal that carries no server message.</summary>
        public const string RefusedText = "The party request was refused.";

        /// <summary>The longest refusal line, in characters, before it is cut with "...".</summary>
        public const int MaxErrorLength = 120;

        private readonly IPartyClient party;
        private CancellationTokenSource session;
        private PartySnapshot? shown;
        private string joinPartyId = string.Empty;
        private string error = string.Empty;
        private int pending;
        private bool open;

        /// <param name="party">The party calls and the service's current party.</param>
        public PartyViewModel(IPartyClient party)
        {
            this.party = party ?? throw new ArgumentNullException(nameof(party));
            this.PopScreen = () => this.Nav.PopAsync();
            this.Log = message => UnityEngine.Debug.LogWarning(message);

            this.Create = this.AsyncCommand(this.CreateAsync, this.CanCreate);
            this.Join = this.AsyncCommand(this.JoinAsync, this.CanJoin);
            this.Leave = this.AsyncCommand(this.LeaveAsync, this.CanUseParty);
            this.Refresh = this.AsyncCommand(this.RefreshAsync, this.CanUseParty);
            this.Close = new UICommand(() => this.PopScreen().Forget());
        }

        /// <summary>The members of the shown party in server order. Replaced only when a row changed.</summary>
        public BindableList<PartyMemberRow> Members { get; } = new BindableList<PartyMemberRow>();

        /// <summary>The shown party's id, or empty. The view shows it as selectable text so it can be shared.</summary>
        [CreateProperty]
        public string PartyId => this.shown?.PartyId ?? string.Empty;

        /// <summary>True while the server's last answer put the player in a party.</summary>
        [CreateProperty]
        public bool InParty => this.shown.HasValue && this.shown.Value.PartyId.Length > 0;

        /// <summary>True while <see cref="InParty"/> is false.</summary>
        [CreateProperty]
        public bool NotInParty => !this.InParty;

        /// <summary>"n/4" while in a party (n = the members the server sent); empty otherwise.</summary>
        [CreateProperty]
        public string MemberCountLabel => this.InParty ? this.Members.Count + "/" + PartyMaxMembers : string.Empty;

        /// <summary><see cref="EmptyText"/> while not in a party, otherwise empty.</summary>
        [CreateProperty]
        public string EmptyCaption => this.InParty ? string.Empty : EmptyText;

        /// <summary>The party id typed to join. <see cref="Join"/> trims it.</summary>
        [CreateProperty]
        public string JoinPartyId
        {
            get => this.joinPartyId;
            set
            {
                if (this.Set(ref this.joinPartyId, value ?? string.Empty)) this.Join.RaiseCanExecuteChanged();
            }
        }

        /// <summary>The last failure as one player-facing line, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set
            {
                if (this.Set(ref this.error, value ?? string.Empty)) this.NotifyAlso(nameof(this.HasError));
            }
        }

        /// <summary>True while <see cref="Error"/> has text.</summary>
        [CreateProperty]
        public bool HasError => this.error.Length > 0;

        /// <summary>True while a party call is in flight.</summary>
        [CreateProperty]
        public bool Busy => this.pending > 0;

        /// <summary>Creates a party led by the player. Enabled while not in a party.</summary>
        public AsyncUICommand Create { get; }

        /// <summary>Joins the party whose id is <see cref="JoinPartyId"/> (trimmed). Enabled while not in a party and the id is not blank.</summary>
        public AsyncUICommand Join { get; }

        /// <summary>Leaves the shown party. Enabled while in a party.</summary>
        public AsyncUICommand Leave { get; }

        /// <summary>Reads the shown party again from the server. Enabled while in a party.</summary>
        public AsyncUICommand Refresh { get; }

        /// <summary>Closes the screen.</summary>
        public UICommand Close { get; }

        /// <summary>Closes the screen. Defaults to the navigator's <c>PopAsync</c>; internal so EditMode tests replace it.</summary>
        internal Func<UniTask> PopScreen { get; set; }

        /// <summary>Writes a failed call's diagnostic. Defaults to a warning; internal so EditMode tests read it.</summary>
        internal Action<string> Log { get; set; }

        /// <summary>
        /// The player-facing line for a failed call: a refusal (<see cref="PartyClientException.Refused"/>)
        /// shows only <see cref="PartyClientException.ServerMessage"/> cut to its first line and
        /// <see cref="MaxErrorLength"/> characters, or <see cref="RefusedText"/> when that is empty;
        /// anything else shows <see cref="UnreachableText"/>. The diagnostic
        /// <see cref="Exception.Message"/> is never shown. Null gives empty.
        /// </summary>
        public static string DescribeError(Exception exception)
        {
            if (exception == null) return string.Empty;
            if (!(exception is PartyClientException failure) || !failure.Refused) return UnreachableText;

            var line = OneLine(failure.ServerMessage);
            return line.Length == 0 ? RefusedText : line;
        }

        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.OpenAsync(subscriptions, cancellationToken).Forget();
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// The body of <see cref="OnInitializeAsync"/>: subscribe on <paramref name="subscriptions"/>,
        /// show <see cref="IPartyClient.Current"/>, then, when it names a party, read that party
        /// once. Disposing <paramref name="subscriptions"/> or cancelling
        /// <paramref name="cancellationToken"/> ends the session. Internal so EditMode tests
        /// drive it without a navigator.
        /// </summary>
        internal UniTask OpenAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            if (subscriptions == null) throw new ArgumentNullException(nameof(subscriptions));

            // A retained screen binds again: end the previous session first.
            this.EndSession();

            var current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            this.session = current;
            this.open = true;

            this.party.Changed += this.OnChanged;
            subscriptions.AddAction(() =>
            {
                if (ReferenceEquals(this.session, current)) this.EndSession();
            });

            this.Show(this.party.Current);
            return this.InParty ? this.RefreshAsync(current.Token) : UniTask.CompletedTask;
        }

        private bool CanSend => this.open && this.pending == 0;

        private bool CanCreate() => this.CanSend && !this.InParty;

        private bool CanJoin() => this.CanSend && !this.InParty && this.joinPartyId.Trim().Length > 0;

        private bool CanUseParty() => this.CanSend && this.InParty;

        private UniTask CreateAsync(CancellationToken cancellationToken)
        {
            if (!this.CanCreate()) return UniTask.CompletedTask;

            return this.RunAsync(
                async token =>
                {
                    var snapshot = await this.party.CreateAsync(token);
                    this.ShowAnswer(snapshot, token);
                },
                cancellationToken);
        }

        private UniTask JoinAsync(CancellationToken cancellationToken)
        {
            if (!this.CanJoin()) return UniTask.CompletedTask;

            var partyId = this.joinPartyId.Trim();
            return this.RunAsync(
                async token =>
                {
                    var snapshot = await this.party.JoinAsync(partyId, token);
                    if (!this.ShowAnswer(snapshot, token)) return;

                    // The id is input, not party state: clear it once the server took the join.
                    this.JoinPartyId = string.Empty;
                },
                cancellationToken);
        }

        private UniTask LeaveAsync(CancellationToken cancellationToken)
        {
            if (!this.CanUseParty()) return UniTask.CompletedTask;

            return this.RunAsync(
                async token =>
                {
                    await this.party.LeaveAsync(token);

                    // Leave returns no snapshot: the service's current party (none) is the answer.
                    if (!token.IsCancellationRequested) this.Show(this.party.Current);
                },
                cancellationToken);
        }

        private UniTask RefreshAsync(CancellationToken cancellationToken)
        {
            if (!this.CanUseParty()) return UniTask.CompletedTask;

            var partyId = this.PartyId;
            return this.RunAsync(
                async token =>
                {
                    var snapshot = await this.party.GetAsync(partyId, token);
                    this.ShowAnswer(snapshot, token);
                },
                cancellationToken);
        }

        /// <summary>
        /// Runs one party call on the screen session's token with <see cref="Busy"/> set, then
        /// clears <see cref="Error"/> on success or sets it from the failure. The session token
        /// is linked to the screen's lifetime, so closing the screen cancels the call and drops
        /// whatever it answers.
        /// </summary>
        private async UniTask RunAsync(Func<CancellationToken, UniTask> body, CancellationToken cancellationToken)
        {
            var current = this.session;
            if (!this.open || current == null || cancellationToken.IsCancellationRequested) return;

            var token = current.Token;
            if (token.IsCancellationRequested) return;

            this.Begin();
            try
            {
                await body(token);
                if (!token.IsCancellationRequested) this.Error = string.Empty;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The screen closed mid-call: nothing to report.
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                {
                    this.Log?.Invoke($"[Party] party call failed ({exception.GetType().Name}): {exception.Message}");
                    this.Error = DescribeError(exception);
                }
            }
            finally
            {
                // A call of an ended session no longer counts: EndSession already reset the count.
                if (ReferenceEquals(this.session, current)) this.End();
            }
        }

        private bool ShowAnswer(PartySnapshot snapshot, CancellationToken token)
        {
            if (token.IsCancellationRequested || !this.open) return false;

            this.Show(snapshot);
            return true;
        }

        private void OnChanged() => this.Show(this.party.Current);

        private void Show(PartySnapshot? snapshot)
        {
            if (!this.open) return;

            this.shown = snapshot;
            var rows = BuildRows(snapshot, this.party.UserId);
            if (!SameRows(rows, this.Members)) this.Members.ReplaceAll(rows);

            this.NotifyAlso(
                nameof(this.PartyId),
                nameof(this.InParty),
                nameof(this.NotInParty),
                nameof(this.MemberCountLabel),
                nameof(this.EmptyCaption));
            this.RefreshCommands();
        }

        private void Begin()
        {
            this.pending++;
            if (this.pending == 1) this.BusyChanged();
        }

        private void End()
        {
            if (this.pending == 0) return;
            this.pending--;
            if (this.pending == 0) this.BusyChanged();
        }

        private void BusyChanged()
        {
            this.NotifyAlso(nameof(this.Busy));
            this.RefreshCommands();
        }

        private void EndSession()
        {
            var current = this.session;
            this.session = null;
            if (!this.open && current == null) return;

            this.open = false;
            this.party.Changed -= this.OnChanged;

            if (current != null)
            {
                current.Cancel();
                current.Dispose();
            }

            if (this.pending != 0)
            {
                this.pending = 0;
                this.NotifyAlso(nameof(this.Busy));
            }

            this.RefreshCommands();
        }

        private void RefreshCommands()
        {
            this.Create.RaiseCanExecuteChanged();
            this.Join.RaiseCanExecuteChanged();
            this.Leave.RaiseCanExecuteChanged();
            this.Refresh.RaiseCanExecuteChanged();
        }

        private static List<PartyMemberRow> BuildRows(PartySnapshot? snapshot, string userId)
        {
            var rows = new List<PartyMemberRow>();
            if (!snapshot.HasValue || snapshot.Value.PartyId.Length == 0) return rows;

            var value = snapshot.Value;
            foreach (var member in value.Members)
            {
                if (string.IsNullOrEmpty(member)) continue;

                rows.Add(new PartyMemberRow(
                    member,
                    string.Equals(member, value.LeaderId, StringComparison.Ordinal),
                    !string.IsNullOrEmpty(userId) && string.Equals(member, userId, StringComparison.Ordinal)));
            }

            return rows;
        }

        private static bool SameRows(IReadOnlyList<PartyMemberRow> a, IReadOnlyList<PartyMemberRow> b)
        {
            if (a.Count != b.Count) return false;
            for (var i = 0; i < a.Count; i++)
            {
                if (!a[i].Equals(b[i])) return false;
            }

            return true;
        }

        private static string OneLine(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;

            var end = message.IndexOfAny(new[] { '\r', '\n' });
            var line = (end < 0 ? message : message.Substring(0, end)).Trim();
            return line.Length <= MaxErrorLength ? line : line.Substring(0, MaxErrorLength - 3).TrimEnd() + "...";
        }
    }
}
