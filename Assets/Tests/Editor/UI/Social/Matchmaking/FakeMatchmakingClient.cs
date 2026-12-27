namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>
    /// A scripted <see cref="IMatchmakingClient"/> for the matchmaking screen tests. Queue and
    /// cancel behave like the service: a queue makes a ticket and raises <see cref="Changed"/>, a
    /// cancel clears it. They record every call, fail with <see cref="QueueFailure"/> /
    /// <see cref="CancelFailure"/>, or wait on <see cref="QueueHold"/> / <see cref="CancelHold"/>.
    /// </summary>
    internal sealed class FakeMatchmakingClient : IMatchmakingClient
    {
        private Action changed;
        private Action<MatchmakingNotice> notice;

        /// <summary>Every content id passed to <see cref="QueueAsync"/>, in order.</summary>
        public readonly List<string> Queued = new List<string>();

        /// <summary>How many times <see cref="CancelAsync"/> was called.</summary>
        public int Cancels;

        /// <summary>The ticket the next queue call makes.</summary>
        public DateTime QueuedAtUtc = new DateTime(2026, 12, 25, 12, 30, 5, DateTimeKind.Utc);

        /// <summary>When set, queue calls fail with it.</summary>
        public Exception QueueFailure;

        public bool QueueRefused;

        public bool CancelRefused;

        /// <summary>When set, cancel calls fail with it.</summary>
        public Exception CancelFailure;

        /// <summary>When set, queue calls wait for it.</summary>
        public UniTaskCompletionSource QueueHold;

        /// <summary>When set, cancel calls wait for it.</summary>
        public UniTaskCompletionSource CancelHold;

        /// <summary>Runs inside a cancel call, before the ticket is cleared (for example to raise a server notice).</summary>
        public Action DuringCancel;

        /// <summary>The token the last call received.</summary>
        public CancellationToken LastToken;

        public bool IsAvailable { get; set; } = true;

        public MatchmakingState State { get; set; }

        public MatchmakingTicket CurrentTicket { get; set; }

        public MatchFound LastMatch { get; set; }

        /// <summary>How many handlers are subscribed to <see cref="Changed"/>.</summary>
        public int ChangedSubscribers { get; private set; }

        /// <summary>How many handlers are subscribed to <see cref="Notice"/>.</summary>
        public int NoticeSubscribers { get; private set; }

        public event Action Changed
        {
            add
            {
                this.changed += value;
                this.ChangedSubscribers++;
            }

            remove
            {
                this.changed -= value;
                this.ChangedSubscribers--;
            }
        }

        public event Action<MatchmakingNotice> Notice
        {
            add
            {
                this.notice += value;
                this.NoticeSubscribers++;
            }

            remove
            {
                this.notice -= value;
                this.NoticeSubscribers--;
            }
        }

        public async UniTask<MatchmakingCallResult> QueueAsync(string contentId, CancellationToken cancellationToken)
        {
            this.Queued.Add(contentId);
            this.LastToken = cancellationToken;
            if (this.QueueFailure != null) throw this.QueueFailure;
            if (this.QueueHold != null) await this.QueueHold.Task;
            if (this.QueueRefused) return MatchmakingCallResult.Refused;

            var ticket = new MatchmakingTicket("ticket-" + this.Queued.Count, contentId, this.QueuedAtUtc);
            this.State = MatchmakingState.Queued;
            this.CurrentTicket = ticket;
            this.RaiseChanged();
            return MatchmakingCallResult.Success(ticket);
        }

        public async UniTask<MatchmakingCallResult> CancelAsync(CancellationToken cancellationToken)
        {
            this.Cancels++;
            this.LastToken = cancellationToken;
            if (this.CancelFailure != null) throw this.CancelFailure;
            if (this.CancelHold != null) await this.CancelHold.Task;
            if (this.CancelRefused) return MatchmakingCallResult.Refused;

            this.DuringCancel?.Invoke();
            this.State = MatchmakingState.Idle;
            this.CurrentTicket = null;
            this.RaiseChanged();
            return MatchmakingCallResult.Success();
        }

        /// <summary>Puts the fake in <see cref="MatchmakingState.Queued"/> without a call, and raises <see cref="Changed"/>.</summary>
        public void SetQueued(string contentId)
        {
            this.State = MatchmakingState.Queued;
            this.CurrentTicket = new MatchmakingTicket("ticket-x", contentId, this.QueuedAtUtc);
            this.RaiseChanged();
        }

        public void RaiseChanged() => this.changed?.Invoke();

        public void RaiseNotice(MatchmakingNotice value) => this.notice?.Invoke(value);
    }
}
