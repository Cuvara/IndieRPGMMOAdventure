namespace Scripts.UI.Social.Matchmaking
{
    using Cuvara.Netcode.Social;

    /// <summary>An answered call: expected server refusals are values, not exceptions.</summary>
    public readonly struct MatchmakingCallResult
    {
        private MatchmakingCallResult(MatchmakingTicket ticket, MatchmakingFailure? failure)
        {
            this.Ticket = ticket;
            this.Failure = failure;
        }

        public MatchmakingTicket Ticket { get; }

        public MatchmakingFailure? Failure { get; }

        public static MatchmakingCallResult Success(MatchmakingTicket ticket = null) =>
            new MatchmakingCallResult(ticket, null);

        public static MatchmakingCallResult Refused =>
            new MatchmakingCallResult(null, MatchmakingFailure.Refused);
    }
}
