namespace Scripts.UI.Social.Matchmaking
{
    using System;

    /// <summary>
    /// A failed <see cref="IMatchmakingClient"/> call. <see cref="Failure"/> tells the screen
    /// which line to show.
    /// </summary>
    /// <remarks>
    /// <see cref="Exception.Message"/> is a diagnostic for logs (RPC name, status code, server
    /// text). It never reaches the player: the screen shows its own text per <see cref="Failure"/>.
    /// </remarks>
    public sealed class MatchmakingClientException : Exception
    {
        /// <param name="failure">The kind of failure.</param>
        /// <param name="message">The diagnostic, for logs.</param>
        public MatchmakingClientException(MatchmakingFailure failure, string message) : this(failure, message, null)
        {
        }

        /// <param name="failure">The kind of failure.</param>
        /// <param name="message">The diagnostic, for logs.</param>
        /// <param name="inner">The underlying failure.</param>
        public MatchmakingClientException(MatchmakingFailure failure, string message, Exception inner) : base(message, inner)
        {
            this.Failure = failure;
        }

        /// <summary>The kind of failure.</summary>
        public MatchmakingFailure Failure { get; }
    }
}
