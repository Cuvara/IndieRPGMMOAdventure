using System.Threading;
using Cuvara.Netcode.Social;
using Cysharp.Threading.Tasks;

namespace Scripts.Nakama.Social
{
    /// <summary>Connected social services owned by <see cref="SocialService"/>.</summary>
    public interface ISocialClient
    {
        /// <summary>The active matchmaking service.</summary>
        IMatchmakingService Matchmaking { get; }

        /// <summary>The active chat service.</summary>
        IChatService Chat { get; }

        /// <summary>The active friends service.</summary>
        IFriendsService Friends { get; }

        /// <summary>The active guild service.</summary>
        IGuildService Guild { get; }

        /// <summary>Closes the underlying socket.</summary>
        UniTask CloseAsync();

        /// <summary>Releases the underlying social services.</summary>
        void Dispose();
    }
}
