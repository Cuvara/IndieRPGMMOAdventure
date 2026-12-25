namespace Scripts.UI.Social.Matchmaking
{
    /// <summary>
    /// Opens or closes the matchmaking screen (<see cref="MatchmakingViewModel"/>) from a button
    /// or a key press. A scene driver (DI layer) calls it from its open-matchmaking control.
    /// </summary>
    /// <remarks>
    /// A fire-and-forget seam: it is called from a frame tick, so it never throws and never
    /// blocks. The production implementation is <see cref="MatchmakingScreenToggle"/>.
    /// </remarks>
    public interface IMatchmakingScreenToggle
    {
        /// <summary>Closes the matchmaking screen when it is on top, otherwise opens it.</summary>
        void Toggle();
    }
}
