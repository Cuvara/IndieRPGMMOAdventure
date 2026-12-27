namespace Scripts.UI.Social.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>
    /// The matchmaking screen's ViewModel (MVVM on com.cuvara.uitoolkit): a catalog selection, the
    /// ticket state as one status line, the queue / cancel intents, and the lines for a failed
    /// call or for a search the server ended. The screen has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>The server's view is the only state.</b> <see cref="TicketState"/>, the status line and
    /// the buttons come from <see cref="IMatchmakingClient"/> and are re-read on every
    /// <see cref="IMatchmakingClient.Changed"/> and after every call. Nothing here moves a ticket
    /// between states on its own.</para>
    /// <para><b>Enablement.</b> <see cref="Queue"/> is enabled only while the client
    /// <see cref="IMatchmakingClient.IsAvailable"/>, the state is <see cref="MatchmakingState.Idle"/>,
    /// <see cref="ContentId"/> is in the catalog and no call is running. <see cref="Cancel"/> is enabled
    /// only while the state is <see cref="MatchmakingState.Queued"/> and no call is running. A
    /// matched ticket can be neither queued nor cancelled: the client is entering the match.</para>
    /// <para><b>Content.</b> Only ids from the catalog snapshot can be selected. On open the first
    /// id is selected; an empty catalog disables Queue and explains why. The server remains authoritative.</para>
    /// <para><b>Errors and notices.</b> A failed call shows one fixed line per
    /// <see cref="MatchmakingFailure"/> (<see cref="DescribeError"/>); the diagnostic goes to
    /// <see cref="Log"/>, never to the screen. A search the server ended
    /// (<see cref="IMatchmakingClient.Notice"/>) shows one line per known reason and a generic line
    /// for a reason this client does not know (<see cref="DescribeNotice"/>). The player's own
    /// cancel shows no notice, also when the client reports a server cancel while that call is in
    /// flight. Starting a new call clears both lines, so a retry starts clean.</para>
    /// <para><b>Lifetime.</b> <see cref="OnInitializeAsync"/> subscribes to
    /// <see cref="IMatchmakingClient.Changed"/> and <see cref="IMatchmakingClient.Notice"/> on the
    /// screen's <see cref="ScreenSubscriptions"/>. Closing the screen unsubscribes and cancels
    /// the pending call; a command after that calls nothing. <see cref="PopScreen"/> defaults to
    /// the navigator's <c>PopAsync</c>; both it and <see cref="OpenAsync"/> are internal so
    /// EditMode tests run without a navigator.</para>
    /// </remarks>
    public sealed class MatchmakingViewModel : BaseScreenViewModel
    {
        /// <summary>The status line while the player has no ticket and matchmaking is reachable.</summary>
        public const string IdleText = "Not queued.";

        /// <summary>The status line while the player has no ticket and matchmaking is not reachable.</summary>
        public const string OfflineText = "Matchmaking is offline. Sign in to queue.";

        /// <summary>The status line while queued, when the client has no ticket to describe.</summary>
        public const string QueuedFallbackText = "Queued. Waiting for a match.";

        /// <summary>The status line while matched, when the client has no match to describe.</summary>
        public const string MatchedFallbackText = "Match found. Entering the match.";

        /// <summary>The error line for <see cref="MatchmakingFailure.Refused"/>.</summary>
        public const string RefusedText = "Matchmaking refused the request. Only a party leader or a solo player may queue, and the content must exist.";

        public const string NoContentText = "No matchmaking content is available in this build.";

        /// <summary>The error line for <see cref="MatchmakingFailure.Unavailable"/>.</summary>
        public const string UnavailableText = "Matchmaking is not connected. Sign in and try again.";

        /// <summary>The error line for <see cref="MatchmakingFailure.Network"/>, and for any other failure.</summary>
        public const string NetworkText = "Matchmaking is unreachable. Try again.";

        /// <summary>The notice for a ticket that timed out because it waited too long.</summary>
        public const string TimedOutExpiredText = "No match was found in time, so the search ended. Queue again to keep searching.";

        /// <summary>The notice for a ticket that timed out because the party changed.</summary>
        public const string TimedOutPartyChangedText = "Your party changed, so the search ended. Queue again when your party is ready.";

        /// <summary>The notice for a timeout with a reason this client does not know.</summary>
        public const string TimedOutGenericText = "The search timed out. Queue again to keep searching.";

        /// <summary>The notice for a server cancel because the party changed.</summary>
        public const string CancelledPartyChangedText = "Your party changed, so the server cancelled the search. Queue again when your party is ready.";

        /// <summary>The notice for a server cancel because the server lost the ticket.</summary>
        public const string CancelledTicketGoneText = "The server lost your ticket, so the search was cancelled. Queue again.";

        /// <summary>The notice for a server cancel because the ticket conflicted with another request.</summary>
        public const string CancelledConflictText = "Your ticket conflicted with another request, so the server cancelled it. Queue again.";

        /// <summary>The notice for a server cancel with a reason this client does not know.</summary>
        public const string CancelledGenericText = "The server cancelled the search. Queue again to keep searching.";

        private readonly IMatchmakingClient client;
        private readonly IReadOnlyList<string> contentIds;
        private CancellationTokenSource session;
        private string contentId = string.Empty;
        private string knownContent = string.Empty;
        private string error = string.Empty;
        private string noticeText = string.Empty;
        private int pending;
        private bool cancelling;
        private bool open;

        /// <param name="client">The matchmaking calls and the ticket state.</param>
        /// <param name="catalog">The content ids the screen permits.</param>
        public MatchmakingViewModel(IMatchmakingClient client, IMatchmakingContentCatalog catalog)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            this.contentIds = ReadCatalog(catalog).AsReadOnly();
            this.PopScreen = () => this.Nav.PopAsync();
            this.Log = message => UnityEngine.Debug.LogWarning(message);

            this.Queue = this.AsyncCommand(this.QueueCallAsync, this.CanQueue);
            this.Cancel = this.AsyncCommand(this.CancelCallAsync, this.CanCancel);
            this.Close = new UICommand(() => this.PopScreen().Forget());
        }

        /// <summary>The ticket state the client last reported.</summary>
        public MatchmakingState TicketState => this.client.State;

        /// <summary>True while there is no ticket: the content selection and Queue are shown.</summary>
        [CreateProperty]
        public bool IsIdle => this.client.State == MatchmakingState.Idle;

        /// <summary>True while a ticket is queued: <see cref="Cancel"/> is shown.</summary>
        [CreateProperty]
        public bool IsQueued => this.client.State == MatchmakingState.Queued;

        /// <summary>The ticket state as one line: idle, queued (content and time queued) or matched (content, entering, expiry).</summary>
        [CreateProperty]
        public string StatusText => this.BuildStatus();

        /// <summary>The content id to queue for. Unknown selections are ignored.</summary>
        [CreateProperty]
        public string ContentId
        {
            get => this.contentId;
            set
            {
                var id = value?.Trim();
                if (!this.ContainsContent(id)) return;
                if (this.Set(ref this.contentId, id)) this.Queue.RaiseCanExecuteChanged();
            }
        }

        /// <summary>The catalog's content ids as one line ("Available: a, b"), or empty when the catalog is empty.</summary>
        [CreateProperty]
        public string KnownContent => this.knownContent;

        public IReadOnlyList<string> ContentIds => this.contentIds;

        [CreateProperty]
        public bool HasNoContent => this.contentIds.Count == 0;

        [CreateProperty]
        public string ContentMessage => this.HasNoContent ? NoContentText : this.KnownContent;

        /// <summary>True when the configured content catalog is non-empty, including before initialization.</summary>
        [CreateProperty]
        public bool HasKnownContent => this.contentIds.Count > 0;

        /// <summary>The last failed call as one player-facing line, or empty.</summary>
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

        /// <summary>The line for a search the server ended, or empty. Not set by the player's own cancel.</summary>
        [CreateProperty]
        public string NoticeText
        {
            get => this.noticeText;
            private set
            {
                if (this.Set(ref this.noticeText, value ?? string.Empty)) this.NotifyAlso(nameof(this.HasNotice));
            }
        }

        /// <summary>True while <see cref="NoticeText"/> has text.</summary>
        [CreateProperty]
        public bool HasNotice => this.noticeText.Length > 0;

        /// <summary>True while a queue or cancel call is in flight.</summary>
        [CreateProperty]
        public bool Busy => this.pending > 0;

        /// <summary>Queues for the selected catalog id while available, idle and no call runs.</summary>
        public AsyncUICommand Queue { get; }

        /// <summary>Cancels the ticket. Enabled while queued and no call runs.</summary>
        public AsyncUICommand Cancel { get; }

        /// <summary>Closes the screen. A queued ticket stays queued: closing never cancels it.</summary>
        public UICommand Close { get; }

        /// <summary>Closes the screen. Defaults to the navigator's <c>PopAsync</c>; internal so EditMode tests replace it.</summary>
        internal Func<UniTask> PopScreen { get; set; }

        /// <summary>Writes a failed call's diagnostic. Defaults to a warning; internal so EditMode tests read it.</summary>
        internal Action<string> Log { get; set; }

        /// <summary>
        /// The player-facing line for a failed call: one fixed line per
        /// <see cref="MatchmakingFailure"/>; any other exception, <see cref="NetworkText"/>.
        /// The diagnostic <see cref="Exception.Message"/> is never shown. Null gives empty.
        /// </summary>
        public static string DescribeError(Exception exception)
        {
            if (exception == null) return string.Empty;
            if (!(exception is MatchmakingClientException failure)) return NetworkText;

            switch (failure.Failure)
            {
                case MatchmakingFailure.Refused: return RefusedText;
                case MatchmakingFailure.Unavailable: return UnavailableText;
                default: return NetworkText;
            }
        }

        /// <summary>
        /// The player-facing line for a search the server ended: one line per known reason
        /// (<see cref="MatchTimeoutReasons"/>, <see cref="MatchCancelReasons"/>) and a generic
        /// line per kind for any other reason. Null gives empty.
        /// </summary>
        public static string DescribeNotice(MatchmakingNotice notice)
        {
            if (notice == null) return string.Empty;

            if (notice.Kind == MatchmakingNoticeKind.TimedOut)
            {
                switch (notice.Reason)
                {
                    case MatchTimeoutReasons.Expired: return TimedOutExpiredText;
                    case MatchTimeoutReasons.PartyChanged: return TimedOutPartyChangedText;
                    default: return TimedOutGenericText;
                }
            }

            switch (notice.Reason)
            {
                case MatchCancelReasons.PartyChanged: return CancelledPartyChangedText;
                case MatchCancelReasons.TicketGone: return CancelledTicketGoneText;
                case MatchCancelReasons.Conflict: return CancelledConflictText;
                default: return CancelledGenericText;
            }
        }

        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            return this.OpenAsync(subscriptions, cancellationToken);
        }

        /// <summary>
        /// The body of <see cref="OnInitializeAsync"/>: subscribe on <paramref name="subscriptions"/>,
        /// select the first catalog id and show the client's state. Disposing
        /// <paramref name="subscriptions"/> or cancelling <paramref name="cancellationToken"/> ends
        /// the session. Internal so EditMode tests drive it without a navigator.
        /// </summary>
        internal UniTask OpenAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            if (subscriptions == null) throw new ArgumentNullException(nameof(subscriptions));

            // A retained screen binds again: end the previous session first.
            this.EndSession();

            var current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            this.session = current;
            this.open = true;

            this.client.Changed += this.OnChanged;
            this.client.Notice += this.OnNotice;
            subscriptions.AddAction(() =>
            {
                if (ReferenceEquals(this.session, current)) this.EndSession();
            });

            var ids = this.contentIds;
            this.contentId = ids.Count > 0 ? ids[0] : string.Empty;
            this.knownContent = ids.Count > 0 ? "Available: " + string.Join(", ", ids) : string.Empty;
            this.error = string.Empty;
            this.noticeText = string.Empty;
            this.NotifyAlso(
                nameof(this.ContentId),
                nameof(this.KnownContent),
                nameof(this.HasKnownContent),
                nameof(this.HasNoContent),
                nameof(this.ContentMessage),
                nameof(this.Error),
                nameof(this.HasError),
                nameof(this.NoticeText),
                nameof(this.HasNotice));
            this.ShowState();
            return UniTask.CompletedTask;
        }

        private bool CanQueue()
        {
            return this.open
                && this.pending == 0
                && this.client.IsAvailable
                && this.client.State == MatchmakingState.Idle
                && this.ContainsContent(this.contentId);
        }

        private bool CanCancel() => this.open && this.pending == 0 && this.client.State == MatchmakingState.Queued;

        private UniTask QueueCallAsync(CancellationToken cancellationToken)
        {
            if (!this.CanQueue()) return UniTask.CompletedTask;

            var id = this.contentId;
            return this.RunAsync(token => this.client.QueueAsync(id, token), false, cancellationToken);
        }

        private UniTask CancelCallAsync(CancellationToken cancellationToken)
        {
            if (!this.CanCancel()) return UniTask.CompletedTask;

            return this.RunAsync(token => this.client.CancelAsync(token), true, cancellationToken);
        }

        /// <summary>
        /// Runs one matchmaking call on the screen session's token with <see cref="Busy"/> set. The
        /// previous <see cref="Error"/> and <see cref="NoticeText"/> are cleared first, so a retry
        /// starts clean. A failure sets <see cref="Error"/>; the state is re-read either way. The
        /// session token is linked to the screen's lifetime, so closing the screen cancels the call
        /// and drops whatever it answers. While the player's own cancel runs
        /// (<paramref name="ownCancel"/>), a server notice is dropped.
        /// </summary>
        private async UniTask RunAsync(Func<CancellationToken, UniTask<MatchmakingCallResult>> call, bool ownCancel, CancellationToken cancellationToken)
        {
            var current = this.session;
            if (!this.open || current == null || cancellationToken.IsCancellationRequested) return;

            var token = current.Token;
            if (token.IsCancellationRequested) return;

            this.Error = string.Empty;
            this.NoticeText = string.Empty;
            this.cancelling = ownCancel;
            this.Begin();
            try
            {
                var result = await call(token);
                if (!token.IsCancellationRequested && result.Failure == MatchmakingFailure.Refused)
                {
                    this.NoticeText = RefusedText;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The screen closed mid-call: nothing to report.
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                {
                    this.Log?.Invoke($"[Matchmaking] matchmaking call failed ({exception.GetType().Name}): {exception.Message}");
                    this.Error = DescribeError(exception);
                }
            }
            finally
            {
                this.cancelling = false;

                // A call of an ended session no longer counts: EndSession already reset the count.
                if (ReferenceEquals(this.session, current)) this.End();
            }

            if (!token.IsCancellationRequested) this.ShowState();
        }

        private void OnChanged() => this.ShowState();

        private void OnNotice(MatchmakingNotice notice)
        {
            // The player's own cancel is not news; neither is anything after the screen closed.
            if (!this.open || this.cancelling || notice == null) return;

            this.NoticeText = DescribeNotice(notice);
        }

        private void ShowState()
        {
            if (!this.open) return;

            this.NotifyAlso(nameof(this.IsIdle), nameof(this.IsQueued), nameof(this.StatusText));
            this.RefreshCommands();
        }

        private string BuildStatus()
        {
            switch (this.client.State)
            {
                case MatchmakingState.Queued:
                {
                    var ticket = this.client.CurrentTicket;
                    return ticket == null
                        ? QueuedFallbackText
                        : "Queued for " + ticket.ContentId + " since " + FormatTime(ticket.QueuedAtUtc) + ".";
                }

                case MatchmakingState.Matched:
                {
                    var match = this.client.LastMatch;
                    return match == null
                        ? MatchedFallbackText
                        : "Match found for " + match.ContentId + ". Entering the match. The offer expires at " + FormatTime(match.ExpiresAtUtc) + ".";
                }

                default:
                    return this.client.IsAvailable ? IdleText : OfflineText;
            }
        }

        private bool ContainsContent(string id)
        {
            foreach (var known in this.contentIds)
            {
                if (string.Equals(known, id, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        private static List<string> ReadCatalog(IMatchmakingContentCatalog catalog)
        {
            var ids = new List<string>();
            var source = catalog.ContentIds;
            if (source == null) return ids;

            foreach (var id in source)
            {
                var trimmed = id?.Trim();
                if (!string.IsNullOrEmpty(trimmed) && !ids.Contains(trimmed)) ids.Add(trimmed);
            }

            return ids;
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
            this.cancelling = false;
            this.client.Changed -= this.OnChanged;
            this.client.Notice -= this.OnNotice;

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
            this.Queue.RaiseCanExecuteChanged();
            this.Cancel.RaiseCanExecuteChanged();
        }

        private static string FormatTime(DateTime utc)
        {
            var value = utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : utc;
            return value.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";
        }
    }
}
