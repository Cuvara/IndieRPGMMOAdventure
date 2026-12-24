using System;
using Cuvara.Netcode.Social;

namespace Scripts.Nakama.Social
{
    /// <summary>Lifecycle seam consumed by the matchmaking bridge.</summary>
    /// <remarks>It keeps bridge tests independent of Nakama client construction.</remarks>
    public interface ISocialMatchSource
    {
        /// <summary>Raised after the social client connects.</summary>
        event Action Connected;
        /// <summary>Raised before the social client closes.</summary>
        event Action Closed;
        /// <summary>Whether matchmaking is available.</summary>
        bool IsConnected { get; }
        /// <summary>The active matchmaking service.</summary>
        IMatchmakingService Matchmaking { get; }
    }
}
