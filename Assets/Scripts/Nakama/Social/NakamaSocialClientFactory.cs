using System;
using System.Threading;
using Cuvara.Netcode.Social;
using Cuvara.Netcode.Social.Nakama;
using Cysharp.Threading.Tasks;
using Nakama;

namespace Scripts.Nakama.Social
{
    /// <summary>Production factory over <see cref="NakamaSocial.Create"/> and its socket connect.</summary>
    public sealed class NakamaSocialClientFactory : ISocialClientFactory
    {
        /// <inheritdoc />
        public async UniTask<ISocialClient> CreateAndConnectAsync(
            NakamaSessionService session,
            Func<CancellationToken, UniTask<ISession>> sessionProvider,
            string game,
            string userId,
            IChatFilter filter,
            CancellationToken cancellationToken)
        {
            var client = NakamaSocial.Create(
                session.Client,
                session.Client.NewSocket(),
                sessionProvider,
                game,
                userId,
                new NakamaSocialOptions
                {
                    ChatGuard = new ChatSendGuard(filter)
                });

            try
            {
                await client.Connection.ConnectAsync(cancellationToken);
                return new NakamaSocialClientAdapter(client);
            }
            catch
            {
                try
                {
                    await client.CloseAsync();
                }
                catch
                {
                    // Preserve the connection failure; disposal still releases the socket.
                }
                finally
                {
                    client.Dispose();
                }

                throw;
            }
        }

        private sealed class NakamaSocialClientAdapter : ISocialClient
        {
            private readonly NakamaSocialClient client;

            public NakamaSocialClientAdapter(NakamaSocialClient client)
            {
                this.client = client;
            }

            public IMatchmakingService Matchmaking => this.client.Matchmaking;
            public IChatService Chat => this.client.Chat;
            public IFriendsService Friends => this.client.Friends;
            public IGuildService Guild => this.client.Guilds;
            public UniTask CloseAsync() => this.client.CloseAsync();
            public void Dispose() => this.client.Dispose();
        }
    }
}
