namespace Scripts.UI.Social.Matchmaking
{
    using System.Collections.Generic;

    /// <summary>
    /// The content ids a player can queue for (a dungeon, an arena mode, ...), as the matchmaking
    /// screen's allowed selections. <see cref="MatchmakingViewModel"/> selects the
    /// first one.
    /// </summary>
    /// <remarks>
    /// The list may be empty: the screen then shows an unavailable-content message and disables Queue. The
    /// server stays the authority on which ids exist and refuses an unknown one.
    /// </remarks>
    public interface IMatchmakingContentCatalog
    {
        /// <summary>The queueable content ids in display order. Never null; may be empty.</summary>
        IReadOnlyList<string> ContentIds { get; }
    }
}
