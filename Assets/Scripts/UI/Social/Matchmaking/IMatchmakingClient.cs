namespace Scripts.UI.Social.Matchmaking
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cysharp.Threading.Tasks;

    /// <summary>
    /// The matchmaking screen's seam to the server's matchmaking calls: whether the social
    /// connection is up, the ticket state the service last saw, the two calls (queue, cancel) and
    /// the two events that tell the screen something changed. <see cref="MatchmakingViewModel"/>
    /// talks only to this.
    /// </summary>
    /// <remarks>
    /// <para>The UI assembly does not reference the Nakama assembly, so the screen cannot see the
    /// matchmaking RPCs or <see cref="IMatchmakingService"/>. The DI layer supplies an adapter over
    /// them; EditMode tests supply a fake.</para>
    /// <para><b>The server is authoritative.</b> The screen never decides a ticket's state. It
    /// shows <see cref="State"/>, <see cref="CurrentTicket"/> and <see cref="LastMatch"/> as the
    /// service last saw them, and re-reads them whenever <see cref="Changed"/> is raised.</para>
    /// <para><b>Failures.</b> An expected server refusal returns a
    /// <see cref="MatchmakingCallResult"/> with <see cref="MatchmakingFailure.Refused"/>.
    /// Unavailability and transport failures throw <see cref="MatchmakingClientException"/>.
    /// A cancelled call throws <see cref="OperationCanceledException"/>. Any other exception is
    /// shown as <see cref="MatchmakingFailure.Network"/>.</para>
    /// </remarks>
    public interface IMatchmakingClient
    {
        /// <summary>True while the social connection is up, so a queue or cancel call can be made.</summary>
        bool IsAvailable { get; }

        /// <summary>The ticket state the service last saw: no ticket, queued, or matched.</summary>
        MatchmakingState State { get; }

        /// <summary>The ticket the player is queued with, or null when <see cref="State"/> is <see cref="MatchmakingState.Idle"/>.</summary>
        MatchmakingTicket CurrentTicket { get; }

        /// <summary>The match the server last announced, or null when none was.</summary>
        MatchFound LastMatch { get; }

        /// <summary>
        /// Raised when <see cref="IsAvailable"/>, <see cref="State"/>, <see cref="CurrentTicket"/>
        /// or <see cref="LastMatch"/> changes. The screen re-reads all four.
        /// </summary>
        event Action Changed;

        /// <summary>
        /// Raised when the server ended the player's search on its own: the ticket timed out, or the
        /// server cancelled it. It is never raised for a cancel the player asked for.
        /// </summary>
        event Action<MatchmakingNotice> Notice;

        /// <summary>Queues for <paramref name="contentId"/> and returns the ticket or a refusal value.</summary>
        UniTask<MatchmakingCallResult> QueueAsync(string contentId, CancellationToken cancellationToken);

        /// <summary>Cancels the ticket or returns a refusal. On success the state is Idle.</summary>
        UniTask<MatchmakingCallResult> CancelAsync(CancellationToken cancellationToken);
    }
}
