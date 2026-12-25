namespace Scripts.DI
{
    using Cuvara.Netcode.Bootstrap;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Codec;
    using Cuvara.Netcode.DI;
    using Cuvara.Netcode.Transport;
    using Scripts.Nakama;
    using Scripts.Nakama.DI;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Nakama.Economy;
    using Scripts.UI;
    using Scripts.UI.Shop;
    using Cuvara.UIToolkit.Core;
    using Scripts.Nakama.Economy.Purchase.Store;
    using UnityEngine;
    using VContainer;
    using VContainer.Unity;
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
    using Scripts.DI.Dots;
#endif

    /// <summary>
    /// The root-scope registrations of <c>GameLifetimeScope</c>, as a function of already-resolved
    /// arguments. Production and <c>ContainerResolutionTests</c> both call it, so the tested
    /// composition cannot drift from the shipped one.
    /// </summary>
    public static class ClientRootInstaller
    {
        public static void Install(IContainerBuilder builder, RootInstallerArgs args)
        {
            var backend = args.Backend.Value;

            // Logs exceptions nobody observed, once, with an [Unobserved] prefix.
            builder.RegisterEntryPoint<UnobservedExceptionReporter>(Lifetime.Singleton);
            builder.RegisterInstance(args.Backend);

            // The encoding is an argument, not a property on NetworkSettings: RegisterNetworking
            // picks the codec from it and registers one IWireCodec. Registering a second one
            // afterwards does not override it — it makes VContainer fail the whole container
            // build with "Conflict implementation type" — so this is the only place it can be
            // decided. Its default in the package is Json, for source compatibility; this client
            // asks for protobuf, because that is what the golden vectors cover and the only
            // encoding a sealed session can use.
            var networkSettings = new NetworkSettings
            {
                GatewayHost = backend.GatewayHost,
                GatewayPort = backend.GatewayPort,
                GatewayUseTls = backend.GatewayTls,
                GatewayTlsPinnedCertificate = args.GatewayPinnedCertificate,
                RequireSealedSession = backend.Sealed,
                // The Shared.GameLogic this player was compiled with, constant-folded from the
                // pinned package. Advertising it in every join lets the game server refuse a
                // build whose simulation differs (sgl_version_mismatch) instead of letting
                // prediction drift. It is read here, never configured: a flag or an environment
                // variable for it would let a client claim a version it was not built with.
                SglId = global::Shared.GameLogic.SglIdentity.Id,
                // The engine contract (MAJOR.MINOR) of that same package, sent in enter_world so the
                // gateway refuses a server that does not serve it (engine_contract_mismatch). Read
                // from the pinned package, never configured, for the same reason as SglId.
                EngineContract = global::Shared.GameLogic.SglIdentity.EngineContract,
            };

            // Realtime gameplay is KCP/UDP only. The transport factory is passed explicitly so the
            // KCP datagram key from -cuvara-transport-key / CUVARA_TRANSPORT_KEY reaches the
            // gameplay transport (null = plaintext, dev) together with the gateway's TLS options.
            // Passing it here is the supported substitution (a second ITransportFactory
            // registration fails the container build). It uses only the constructor every pinned
            // netcode version has; from netcode 0.47.0 NetworkSettings.TransportKey carries the
            // same value for RegisterNetworking's own default factory.
            builder.RegisterNetworking(
                networkSettings,
                encoding: backend.EncodingIsProtobuf ? WireEncoding.Protobuf : WireEncoding.Json,
                transports: new DefaultTransportFactory(
                    backend.TransportKey, networkSettings.BuildGatewayTlsOptions()));

            // The single holder of the gameplay input source: the devices by default, a scripted
            // source while a testlab run overrides it. Replaces the static GameplayInput.Source.
            builder.Register<GameplayInputRouter>(Lifetime.Singleton).As<IGameplayInputSource>().AsSelf();

            // The device id is pinned on the settings, not only used once: the auth provider
            // re-authenticates on a cold reconnect and must land on the same account.
            builder.RegisterNakama(new NakamaSettings
            {
                Scheme = backend.NakamaScheme,
                Host = backend.NakamaHost,
                Port = backend.NakamaPort,
                ServerKey = backend.NakamaServerKey,
                // Null unless -cuvara-nakama-tls-cert named a PEM. Null means Unity's own
                // validation, which is right for http and for a CA-issued certificate on
                // https, and which refuses a self-signed one -- see ADR-24.
                PinnedCertificate = args.NakamaPinnedCertificate,
                DeviceId = args.Backend.DeviceId,
            });

            // Core v3 content (stats, statuses, abilities, items), downloaded from the game
            // server's /content once per process and shared by every scene: the HUD names stats
            // by key with it, the inventory names items, the cast key reads the projectile.
            // Factory registration: the service has a test-only IFetcher constructor, and VContainer
            // would otherwise pick the constructor with the most parameters and fail to resolve it.
            builder.Register(_ => new Scripts.Gameplay.Content.GameContentService(), Lifetime.Singleton);

            // Prefer /content for its version-zero seed, but the RPC works without an origin.
            if (Scripts.Gameplay.Content.GameContentService.ResolveOrigin(backend.ContentUrl, backend.StatusUrl) == null)
            {
                Debug.Log("[Economy] Using Nakama catalog source because no content origin is configured.");
                builder.Register<NakamaCatalogSource>(Lifetime.Singleton).As<ICatalogSource>().AsSelf();
            }
            else
            {
                Debug.Log("[Economy] Using game server catalog source because a content origin is configured.");
                builder.Register<GameServerCatalogSource>(
                        resolver => new GameServerCatalogSource(backend.ContentUrl, backend.StatusUrl, resolver.Resolve<Scripts.Gameplay.Content.GameContentService>()), Lifetime.Singleton)
                    .As<ICatalogSource>().AsSelf();
                builder.Register<NakamaCatalogSource>(Lifetime.Singleton);
            }
            builder.Register<NakamaWalletSource>(Lifetime.Singleton).As<IAccountWalletSource>().AsSelf();
            builder.Register<DeviceLocaleProvider>(Lifetime.Singleton).As<ILocaleProvider>().AsSelf();
            builder.Register<UnityWebRequestAssetDownloader>(Lifetime.Singleton).As<IAssetDownloader>().AsSelf();
            builder.Register<AssetCache>(resolver => new AssetCache(
                    resolver.Resolve<IAssetDownloader>(), Texture2D.grayTexture), Lifetime.Singleton)
                .As<IAssetCache>().AsSelf();
            builder.Register<DummyIapServices>(Lifetime.Singleton).As<IIapServices>().AsSelf();
            // Explicit factory selects the production constructor, rather than the visual test seam.
            builder.Register<AddressableAssetLoader>(_ => new AddressableAssetLoader(), Lifetime.Singleton)
                .As<IVisualTreeAssetLoader>().AsSelf();
            builder.Register<ConfiguredVendorPointSource>(resolver => new ConfiguredVendorPointSource(
                    args.VendorPoints, () => resolver.Resolve<NetworkClient>().CurrentMapId, resolver.Resolve<Scripts.Gameplay.Content.GameContentService>()), Lifetime.Singleton)
                .As<IVendorPointSource>().AsSelf();

#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            // The DOTS view layer, its MessagePipe brokers, the simulation-model seam and the
            // session predictor. Root-scoped for the same reason RegisterNetworking is: pools and
            // registry outlive scene loads. The per-scene half is DotsWorldBridge, injected by
            // MainSceneScope. viewRoot is the root scope's transform so spawned views live and die
            // with the container that owns their pools.
            builder.RegisterDots(
                viewRoot: args.ViewRoot,
                world: args.World,
                mode: args.Mode,
                library: args.Library,
                loader: args.Loader);

            // The one answer to "which ECS world?". DotsWorldBridge's session installation asks
            // it instead of reading World.DefaultGameObjectInjectionWorld; a test passes a
            // throwaway world through RootInstallerArgs.World. One world, not a multi-World seam.
            builder.RegisterInstance<IEcsWorldProvider>(
                args.World != null ? new DefaultEcsWorldProvider(args.World) : new DefaultEcsWorldProvider());
#endif

            // Registering the services is not enough to inject them. VContainer only
            // injects components it has been told about, so without this NetworkBootstrap
            // never receives the container, reports "no container found", builds its own
            // NetworkClient, and falls back to minting a development JWT — silently
            // bypassing the NakamaAuthProvider registered just above.
            //
            // Done as a build callback rather than RegisterComponentInHierarchy because
            // that resolves eagerly and THROWS when the component is absent, which would
            // break every scene that does not host a NetworkBootstrap — the loading
            // scene, a menu, a test scene. Injecting on build is a no-op when there is
            // nothing to inject.
            builder.RegisterBuildCallback(container =>
            {
                var bootstrap = Object.FindAnyObjectByType<NetworkBootstrap>();
                if (bootstrap != null)
                {
                    container.Inject(bootstrap);
                }
            });
        }
    }
}
