namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cysharp.Threading.Tasks;
    using Scripts.Nakama.Social;

    /// <summary>
    /// A scripted <see cref="ISocialMatchSource"/>: <see cref="Connect"/> and <see cref="Close"/> raise
    /// the lifecycle events like <c>SocialService</c> does (Connected after the client exists, Closed
    /// before it goes).
    /// </summary>
    internal sealed class FakeSocialMatchSource : ISocialMatchSource
    {
        public FakeMatchmakingService Service = new FakeMatchmakingService();

        public bool IsConnected { get; private set; }

        public IMatchmakingService Matchmaking =>
            this.IsConnected ? this.Service : throw new InvalidOperationException("Social services are not connected.");

        public int ConnectedSubscribers { get; private set; }

        public int ClosedSubscribers { get; private set; }

        public event Action Connected
        {
            add { this.connected += value; this.ConnectedSubscribers++; }
            remove { this.connected -= value; this.ConnectedSubscribers--; }
        }

        public event Action Closed
        {
            add { this.closed += value; this.ClosedSubscribers++; }
            remove { this.closed -= value; this.ClosedSubscribers--; }
        }

        private Action connected;
        private Action closed;

        public void Connect()
        {
            this.IsConnected = true;
            this.connected?.Invoke();
        }

        public void Close()
        {
            this.closed?.Invoke();
            this.IsConnected = false;
        }
    }

    /// <summary>
    /// A scripted <see cref="IMatchmakingService"/>. Queue makes a ticket and goes Queued; cancel goes
    /// Idle. Both record the call and fail with <see cref="QueueFailure"/> / <see cref="CancelFailure"/>.
    /// The <c>Raise*</c> methods stand in for the server's pushes.
    /// </summary>
    internal sealed class FakeMatchmakingService : IMatchmakingService
    {
        public MatchmakingState State { get; set; }

        public MatchmakingTicket CurrentTicket { get; set; }

        public Exception QueueFailure;

        public Exception CancelFailure;

        /// <summary>Runs inside a cancel call, before the state goes Idle.</summary>
        public Action DuringCancel;

        public int Queues;

        public int Cancels;

        public string LastContentId;

        public CancellationToken LastToken;

        public int StateChangedSubscribers { get; private set; }

        public int MatchFoundSubscribers { get; private set; }

        public int TicketTimedOutSubscribers { get; private set; }

        public int MatchCancelledSubscribers { get; private set; }

        private Action<MatchFound> matchFound;
        private Action<MatchmakerTimeout> ticketTimedOut;
        private Action<MatchCancelled> matchCancelled;
        private Action<MatchmakingState> stateChanged;

        public event Action<MatchFound> MatchFound
        {
            add { this.matchFound += value; this.MatchFoundSubscribers++; }
            remove { this.matchFound -= value; this.MatchFoundSubscribers--; }
        }

        public event Action<MatchmakerTimeout> TicketTimedOut
        {
            add { this.ticketTimedOut += value; this.TicketTimedOutSubscribers++; }
            remove { this.ticketTimedOut -= value; this.TicketTimedOutSubscribers--; }
        }

        public event Action<MatchCancelled> MatchCancelled
        {
            add { this.matchCancelled += value; this.MatchCancelledSubscribers++; }
            remove { this.matchCancelled -= value; this.MatchCancelledSubscribers--; }
        }

        public event Action<MatchmakingState> StateChanged
        {
            add { this.stateChanged += value; this.StateChangedSubscribers++; }
            remove { this.stateChanged -= value; this.StateChangedSubscribers--; }
        }

        public UniTask<MatchmakingTicket> QueueAsync(string contentId, CancellationToken cancellationToken = default)
        {
            this.Queues++;
            this.LastContentId = contentId;
            this.LastToken = cancellationToken;
            if (this.QueueFailure != null) throw this.QueueFailure;

            var ticket = new MatchmakingTicket("ticket-1", contentId, new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc));
            this.CurrentTicket = ticket;
            this.SetState(MatchmakingState.Queued);
            return UniTask.FromResult(ticket);
        }

        public UniTask CancelAsync(CancellationToken cancellationToken = default)
        {
            this.Cancels++;
            this.LastToken = cancellationToken;
            if (this.CancelFailure != null) throw this.CancelFailure;

            this.DuringCancel?.Invoke();
            this.CurrentTicket = null;
            this.SetState(MatchmakingState.Idle);
            return UniTask.CompletedTask;
        }

        /// <summary>Sets <see cref="State"/> and raises <c>StateChanged</c>, like the service.</summary>
        public void SetState(MatchmakingState state)
        {
            this.State = state;
            this.stateChanged?.Invoke(state);
        }

        public void RaiseMatchFound(MatchFound match)
        {
            this.CurrentTicket = null;
            this.SetState(MatchmakingState.Matched);
            this.matchFound?.Invoke(match);
        }

        /// <summary>The server timed the ticket out: state first, then the event.</summary>
        public void RaiseTimedOut(string reason)
        {
            var ticket = this.CurrentTicket;
            this.CurrentTicket = null;
            this.SetState(MatchmakingState.Idle);
            this.ticketTimedOut?.Invoke(new MatchmakerTimeout(ticket, reason));
        }

        /// <summary>The server cancelled the ticket or match: state first, then the event.</summary>
        public void RaiseCancelled(string reason)
        {
            this.CurrentTicket = null;
            this.SetState(MatchmakingState.Idle);
            this.matchCancelled?.Invoke(new MatchCancelled(reason));
        }

        /// <summary>Raises <c>MatchCancelled</c> alone, with no state change.</summary>
        public void RaiseCancelledEventOnly(string reason) =>
            this.matchCancelled?.Invoke(new MatchCancelled(reason));
    }
}
