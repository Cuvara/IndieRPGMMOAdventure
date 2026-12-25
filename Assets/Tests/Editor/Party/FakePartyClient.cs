namespace Tests.Editor.Party
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Party;

    /// <summary>
    /// A scripted <see cref="IPartyClient"/> for the party screen tests. Records every call as
    /// <c>create</c>, <c>join:&lt;id&gt;</c>, <c>get:&lt;id&gt;</c> or <c>leave</c>, and answers
    /// with <see cref="Answer"/> at once, with <see cref="Failure"/>, or later through
    /// <see cref="Hold"/> / <see cref="HoldLeave"/>.
    /// </summary>
    /// <remarks>
    /// Like the real adapter, a successful call sets <see cref="Current"/> (create, join, get
    /// to the answer; leave to null) - but raises <see cref="Changed"/> only from
    /// <see cref="RaiseChanged"/>, so a test decides whether the screen hears of it that way.
    /// </remarks>
    internal sealed class FakePartyClient : IPartyClient
    {
        public readonly List<string> Calls = new List<string>();

        /// <summary>What create, join and get answer with when nothing is held or failing.</summary>
        public PartySnapshot Answer;

        /// <summary>When set, the next calls fail with it (and change nothing).</summary>
        public Exception Failure;

        /// <summary>When set, create, join and get wait for it.</summary>
        public UniTaskCompletionSource<PartySnapshot> Hold;

        /// <summary>When set, leave waits for it.</summary>
        public UniTaskCompletionSource HoldLeave;

        /// <summary>The token the last call received.</summary>
        public CancellationToken LastToken;

        private Action changed;

        public string UserId { get; set; }

        public PartySnapshot? Current { get; set; }

        /// <summary>How many handlers are subscribed to <see cref="Changed"/>.</summary>
        public int ChangedHandlers => this.changed == null ? 0 : this.changed.GetInvocationList().Length;

        public event Action Changed
        {
            add => this.changed += value;
            remove => this.changed -= value;
        }

        public void RaiseChanged() => this.changed?.Invoke();

        public UniTask<PartySnapshot> CreateAsync(CancellationToken cancellationToken) => this.Snapshot("create", cancellationToken);

        public UniTask<PartySnapshot> JoinAsync(string partyId, CancellationToken cancellationToken) => this.Snapshot("join:" + partyId, cancellationToken);

        public UniTask<PartySnapshot> GetAsync(string partyId, CancellationToken cancellationToken) => this.Snapshot("get:" + partyId, cancellationToken);

        public async UniTask LeaveAsync(CancellationToken cancellationToken)
        {
            this.Calls.Add("leave");
            this.LastToken = cancellationToken;
            if (this.Failure != null) throw this.Failure;
            if (this.HoldLeave != null) await this.HoldLeave.Task;
            this.Current = null;
        }

        private async UniTask<PartySnapshot> Snapshot(string call, CancellationToken cancellationToken)
        {
            this.Calls.Add(call);
            this.LastToken = cancellationToken;
            if (this.Failure != null) throw this.Failure;

            var answer = this.Hold != null ? await this.Hold.Task : this.Answer;
            this.Current = answer;
            return answer;
        }

        public static PartySnapshot Party(string partyId, string leaderId, params string[] members)
        {
            return new PartySnapshot(partyId, leaderId, members);
        }
    }
}
