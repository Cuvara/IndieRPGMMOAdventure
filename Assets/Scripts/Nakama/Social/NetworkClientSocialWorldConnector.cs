using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cuvara.Netcode.Client;
namespace Scripts.Nakama.Social
{
    /// <summary>Adapts the root gameplay client to social enter-world.</summary>
    /// <remarks>All matches use the single root NetworkClient instance.</remarks>
    public sealed class NetworkClientSocialWorldConnector : ISocialWorldConnector
    {
        readonly NetworkClient _client;
        /// <summary>Creates the adapter.</summary>
        public NetworkClientSocialWorldConnector(NetworkClient client) => _client = client ?? throw new ArgumentNullException(nameof(client));
        /// <inheritdoc />
        public UniTask ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct) => _client.ConnectToDungeonAsync(contentId, partyId, ct);
    }
}
