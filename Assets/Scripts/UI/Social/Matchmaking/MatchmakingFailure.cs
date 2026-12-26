namespace Scripts.UI.Social.Matchmaking
{
    /// <summary>Why a <see cref="IMatchmakingClient"/> call failed.</summary>
    public enum MatchmakingFailure
    {
        /// <summary>The server answered and refused: the caller is not a party leader or a solo player, or the content id is unknown.</summary>
        Refused,

        /// <summary>The call could not be made: the social connection is down or the player is not signed in.</summary>
        Unavailable,

        /// <summary>The call went out and got no answer: a transport failure or a server error.</summary>
        Network,
    }
}
