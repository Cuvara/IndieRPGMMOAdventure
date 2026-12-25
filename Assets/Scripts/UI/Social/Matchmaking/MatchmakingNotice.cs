namespace Scripts.UI.Social.Matchmaking
{
    using System;

    /// <summary>What ended the player's search.</summary>
    public enum MatchmakingNoticeKind
    {
        /// <summary>The server timed the ticket out (<c>Cuvara.Netcode.Social.MatchTimeoutReasons</c>).</summary>
        TimedOut,

        /// <summary>The server cancelled the ticket or the match (<c>Cuvara.Netcode.Social.MatchCancelReasons</c>).</summary>
        CancelledByServer,
    }

    /// <summary>
    /// A server-side end of the player's search, raised by <see cref="IMatchmakingClient.Notice"/>.
    /// The screen turns it into one line of text.
    /// </summary>
    public sealed class MatchmakingNotice
    {
        /// <param name="kind">What ended the search.</param>
        /// <param name="reason">The server's reason code; null is stored as empty.</param>
        public MatchmakingNotice(MatchmakingNoticeKind kind, string reason)
        {
            this.Kind = kind;
            this.Reason = reason ?? string.Empty;
        }

        /// <summary>What ended the search.</summary>
        public MatchmakingNoticeKind Kind { get; }

        /// <summary>The server's reason code, or empty. May be a code this client does not know.</summary>
        public string Reason { get; }
    }
}
