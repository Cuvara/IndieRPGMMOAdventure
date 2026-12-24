using Cuvara.Netcode.Auth;
using Cuvara.Netcode.Social;
using Scripts.Nakama.Auth;
using Scripts.Nakama.Characters;
using Scripts.Nakama.Social;
using VContainer;
using VContainer.Unity;

namespace Scripts.Nakama.DI
{
    /// <summary>
    /// Registers Nakama services in a VContainer scope.
    /// </summary>
    /// <remarks>
    /// Call from <c>GameLifetimeScope.Configure</c> so the session outlives
    /// scene loads — an auth token must survive scene transitions.
    /// Registers <see cref="NakamaAuthProvider"/> as <see cref="IAuthProvider"/>,
    /// which <c>NetworkClient</c> picks up via DI for its
    /// <c>ConnectAsync(mapId, ct)</c> overload, and <see cref="PartyService"/>, whose party
    /// id is what <c>NetworkClient.ConnectToDungeonAsync</c> takes. Social chat, friends, guild, matchmaking, and match entry are registered as root singletons.
    /// </remarks>
    public static class NakamaRegistration
    {
        public static IContainerBuilder RegisterNakama(
            this IContainerBuilder builder,
            NakamaSettings settings = null)
        {
            builder.RegisterInstance(settings ?? new NakamaSettings());
            builder.Register<NakamaSessionService>(Lifetime.Singleton);

            // Before the provider: it takes the selection so every gateway token -- a
            // reconnect's included -- is minted for the character the session chose (ADR-31).
            builder.Register<CharacterSelectionState>(Lifetime.Singleton);
            builder.Register<CharacterService>(Lifetime.Singleton);
            builder.Register<NakamaAuthProvider>(Lifetime.Singleton).As<IAuthProvider>();

            // Registered as its own type, not behind an interface: nothing in the netcode
            // package knows what a party is, and inventing an interface here would be an
            // abstraction over exactly one implementation with no second caller in sight.
            // Singleton because a player is in at most one party and every caller must see
            // the same one.
            builder.Register<PartyService>(Lifetime.Singleton);
            builder.Register<SharedChatFilter>(Lifetime.Singleton).As<IChatFilter>();
            builder.RegisterEntryPoint<SocialService>(Lifetime.Singleton).As<ISocialMatchSource>().AsSelf();
            builder.Register<NetworkClientSocialWorldConnector>(Lifetime.Singleton).As<ISocialWorldConnector>();
            builder.RegisterEntryPoint<MatchEnterWorldBridge>(Lifetime.Singleton).AsSelf();
            return builder;
        }
    }
}
