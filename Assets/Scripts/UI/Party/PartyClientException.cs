namespace Scripts.UI.Party
{
    using System;

    /// <summary>
    /// A failed <see cref="IPartyClient"/> call. <see cref="Refused"/> tells the two kinds apart:
    /// the server answered no (party full, no such party, already in a party), or the call never
    /// got an answer (no session, network, server error).
    /// </summary>
    /// <remarks>
    /// <see cref="Exception.Message"/> is a diagnostic for logs. Only <see cref="ServerMessage"/>
    /// may reach the player.
    /// </remarks>
    public sealed class PartyClientException : Exception
    {
        /// <param name="message">The diagnostic, for logs.</param>
        /// <param name="refused">True when the server answered and refused; false when it was unreachable.</param>
        public PartyClientException(string message, bool refused) : this(message, refused, null, null)
        {
        }

        /// <param name="message">The diagnostic, for logs.</param>
        /// <param name="refused">True when the server answered and refused; false when it was unreachable.</param>
        /// <param name="inner">The underlying failure.</param>
        public PartyClientException(string message, bool refused, Exception inner) : this(message, refused, null, inner)
        {
        }

        /// <param name="message">The diagnostic, for logs.</param>
        /// <param name="refused">True when the server answered and refused; false when it was unreachable.</param>
        /// <param name="serverMessage">The server's own refusal text; null or empty when there is none.</param>
        /// <param name="inner">The underlying failure.</param>
        public PartyClientException(string message, bool refused, string serverMessage, Exception inner) : base(message, inner)
        {
            this.Refused = refused;
            this.ServerMessage = serverMessage ?? string.Empty;
        }

        /// <summary>True when the server answered and refused; false when the server was unreachable.</summary>
        public bool Refused { get; }

        /// <summary>
        /// The server's own refusal text ("party is full"), without RPC name or status codes; empty
        /// when the server sent none or the call was not refused. The only text a screen shows.
        /// </summary>
        public string ServerMessage { get; }
    }
}
