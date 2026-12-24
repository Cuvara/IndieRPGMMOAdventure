namespace Scripts.UI.Social
{
    using System;

    /// <summary>Zone chat target supplied by the scene driver.</summary>
    /// <remarks>The target is data from the current session and map, so screens never hard-code a game or map.</remarks>
    public sealed class SocialChatModel
    {
        /// <summary>Creates a zone chat target.</summary>
        public SocialChatModel(string gameId, string mapId)
        {
            this.GameId = string.IsNullOrWhiteSpace(gameId) ? throw new ArgumentException("Game id is required.", nameof(gameId)) : gameId;
            this.MapId = string.IsNullOrWhiteSpace(mapId) ? throw new ArgumentException("Map id is required.", nameof(mapId)) : mapId;
        }

        /// <summary>The session game id.</summary>
        public string GameId { get; }

        /// <summary>The current map id.</summary>
        public string MapId { get; }
    }
}
