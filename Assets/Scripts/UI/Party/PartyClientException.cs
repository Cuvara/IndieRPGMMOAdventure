namespace Scripts.UI.Party
{
    using System;

    /// <summary>
    /// A failed <see cref="IPartyClient"/> call. <see cref="Refused"/> tells the two kinds apart:
    /// the server answered no (party full, no such party, already in a party), or the call never
    /// got an answer (no session, network, server error).
    /// </summary>
    public sealed class PartyClientException : Exception
    {
        /// <param name="message">The server's message for a refusal; a diagnostic otherwise.</param>
        /// <param name="refused">True when the server answered and refused; false when it was unreachable.</param>
        public PartyClientException(string message, bool refused) : base(message)
        {
            this.Refused = refused;
        }

        /// <param name="message">The server's message for a refusal; a diagnostic otherwise.</param>
        /// <param name="refused">True when the server answered and refused; false when it was unreachable.</param>
        /// <param name="inner">The underlying failure.</param>
        public PartyClientException(string message, bool refused, Exception inner) : base(message, inner)
        {
            this.Refused = refused;
        }

        /// <summary>True when the server answered and refused; false when the server was unreachable.</summary>
        public bool Refused { get; }
    }
}
