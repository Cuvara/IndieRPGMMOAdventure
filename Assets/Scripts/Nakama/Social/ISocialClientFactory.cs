using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Nakama;
using Cuvara.Netcode.Social;

namespace Scripts.Nakama.Social
{
    /// <summary>Creates and connects one social client for a Nakama login.</summary>
    public interface ISocialClientFactory
    {
        /// <summary>Builds a client, connects it, and returns it only after success.</summary>
        UniTask<ISocialClient> CreateAndConnectAsync(
            NakamaSessionService session,
            Func<CancellationToken, UniTask<ISession>> sessionProvider,
            string game,
            string userId,
            IChatFilter filter,
            CancellationToken cancellationToken);
    }
}
