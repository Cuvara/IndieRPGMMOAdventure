namespace Scripts.UI.Party
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;

    /// <summary>
    /// The party screen's seam to the party service: who the player is, the party the service
    /// last saw, and the four party calls. <see cref="PartyViewModel"/> talks only to this.
    /// </summary>
    /// <remarks>
    /// <para>The UI assembly does not reference the Nakama assembly, so the screen cannot see
    /// <c>Scripts.Nakama.Social.PartyService</c> directly. The DI layer supplies an adapter over
    /// <c>PartyService</c>; EditMode tests supply a fake.</para>
    /// <para><b>The server is authoritative.</b> Every call returns, or leads to, the server's
    /// own view of the party; the screen never edits members locally.</para>
    /// <para><b>Failures.</b> A call that the server answered with a refusal throws
    /// <see cref="PartyClientException"/> with <see cref="PartyClientException.Refused"/> set; a
    /// call that never reached the server (no session, transport failure, server error) throws
    /// <see cref="PartyClientException"/> with it clear, or any other exception, which the
    /// screen treats the same way. A cancelled call throws <see cref="OperationCanceledException"/>.</para>
    /// </remarks>
    public interface IPartyClient
    {
        /// <summary>The signed-in player's user id, or null before sign-in. Marks the "you" row.</summary>
        string UserId { get; }

        /// <summary>The party the service last saw the player in, or null when the player is in none.</summary>
        PartySnapshot? Current { get; }

        /// <summary>
        /// Raised when <see cref="Current"/> changes (a call completed, or the service learned of
        /// a change another way). The screen re-renders from <see cref="Current"/>.
        /// </summary>
        event Action Changed;

        /// <summary>Creates a party with the player as its leader and returns the server's view of it.</summary>
        UniTask<PartySnapshot> CreateAsync(CancellationToken cancellationToken);

        /// <summary>Joins the party <paramref name="partyId"/> and returns the server's view of it.</summary>
        UniTask<PartySnapshot> JoinAsync(string partyId, CancellationToken cancellationToken);

        /// <summary>Reads the server's current view of the party <paramref name="partyId"/>.</summary>
        UniTask<PartySnapshot> GetAsync(string partyId, CancellationToken cancellationToken);

        /// <summary>Leaves the current party. Afterwards <see cref="Current"/> is null.</summary>
        UniTask LeaveAsync(CancellationToken cancellationToken);
    }
}
