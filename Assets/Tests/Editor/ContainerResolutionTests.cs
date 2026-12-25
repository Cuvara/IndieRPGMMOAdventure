namespace Tests.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Cuvara.Netcode.Auth;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Transport;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Gameplay.Content;
    using Scripts.Nakama;
    using Scripts.Nakama.Characters;
    using Scripts.Nakama.Social;
    using Scripts.Nakama.Economy;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Scripts.UI;
    using Scripts.UI.Hud.Currency;
    using Scripts.UI.Shop;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.View;
    using Scripts.Nakama.Economy.Purchase.Store;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using UnityEngine.UIElements;
    using Scripts.Session;
    using VContainer;
    using VContainer.Unity;
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
    using Cuvara.DOTS.Provisioning;
    using Cuvara.DOTS.Simulation;
    using Cuvara.DOTS.Views;
    using Scripts.DI.Dots;
    using Unity.Entities;
    using UnityEngine;
#endif
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER && CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
    using Cuvara.Netcode.Prediction;
#endif
    using ShopView = Scripts.UI.Shop.ShopView;

    /// <summary>
    /// Builds the production composition — <see cref="ClientRootInstaller"/> for the root scope and
    /// <see cref="MainSceneInstaller"/> for a child scope, the same functions
    /// <c>GameLifetimeScope</c> and <c>MainSceneScope</c> call — and resolves every service and
    /// entry point they register. A type with two public constructors and no <c>[Inject]</c>
    /// makes VContainer pick the one with the most parameters, and a test-only constructor taking
    /// an unregistered type then breaks the player at join time while every unit test, which news
    /// the type up directly, stays green.
    /// </summary>
    /// <remarks>
    /// Only the inputs are substituted: localhost settings, a throwaway <c>World</c>, a fake prefab
    /// loader and an empty view library. The entry points are registered as in production, but
    /// their <c>Start</c>/<c>Tick</c> run on the player loop, which an EditMode test never pumps,
    /// so nothing authenticates against a backend.
    /// </remarks>
    public sealed class ContainerResolutionTests
    {
        private static readonly Type ChatFilterType =
            Type.GetType("Cuvara.Netcode.Social.IChatFilter, Cuvara.Netcode.Social", throwOnError: true);

        private IObjectResolver root;
        private IObjectResolver scene;

#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
        private World world;
        private DotsViewLibraryAsset library;
#endif

        private static RootInstallerArgs TestArgs(string statusUrl = "http://127.0.0.1:9101/status")
        {
            var settings = BackendCommandLine.Resolve(
                Array.Empty<string>(),
                _ => null,
                "127.0.0.1",
                8000,
                "map_01",
                statusUrl);
            return new RootInstallerArgs
            {
                Backend = new BackendSettings { Value = settings },
                // A pin, so the constructor builds the pinned adapter: the default Unity adapter creates a
                // DontDestroyOnLoad object, which throws outside play mode. Either way it is the same
                // production constructor VContainer must choose.
                NakamaPinnedCertificate = new byte[] { 1, 2, 3 },
            };
        }

        [SetUp]
        public void SetUp()
        {
            var args = TestArgs();
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            this.world = new World("ContainerResolutionTests");
            this.library = ScriptableObject.CreateInstance<DotsViewLibraryAsset>();
            args.World = this.world;
            args.Library = this.library;
            args.Loader = new FakeViewPrefabLoader();
#endif
            var builder = new ContainerBuilder();
            ClientRootInstaller.Install(builder, args);
            this.root = builder.Build();
            this.scene = this.root.CreateScope(MainSceneInstaller.Install);
        }

        [TearDown]
        public void TearDown()
        {
            this.scene?.Dispose();
            this.root?.Dispose();
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            if (this.world is { IsCreated: true })
            {
                DotsViewBootstrap.Uninstall(this.world);
                this.world.Dispose();
            }

            this.world = null;
            if (this.library != null)
            {
                UnityEngine.Object.DestroyImmediate(this.library);
            }
#endif
        }

        [Test]
        public void NakamaSessionService_Resolves_ThroughItsProductionConstructor()
        {
            Assert.That(this.root.Resolve<NakamaSessionService>(), Is.Not.Null);
        }

        [Test]
        public void AuthProvider_Resolves_AsNakamaAuthProvider()
        {
            Assert.That(this.root.Resolve<IAuthProvider>(), Is.InstanceOf<Scripts.Nakama.Auth.NakamaAuthProvider>());
        }

        [Test]
        public void EveryRootService_Resolves()
        {
            Assert.That(this.root.Resolve<NetworkClient>(), Is.Not.Null);
            Assert.That(this.root.Resolve<BackendSettings>(), Is.Not.Null);
            Assert.That(this.root.Resolve<ITransportFactory>(), Is.InstanceOf<DefaultTransportFactory>());
            Assert.That(this.root.Resolve<CharacterSelectionState>(), Is.Not.Null);
            Assert.That(this.root.Resolve<CharacterService>(), Is.Not.Null);
            Assert.That(this.root.Resolve<PartyService>(), Is.Not.Null);
            // By name: NDC.Tests.Editor does not reference Cuvara.Netcode.Social, the assembly of IChatFilter.
            Assert.That(this.root.Resolve(ChatFilterType), Is.Not.Null);
            Assert.That(this.root.Resolve<SocialService>(), Is.SameAs(this.root.Resolve<ISocialMatchSource>()));
            Assert.That(this.root.Resolve<ISocialWorldConnector>(), Is.Not.Null);
            Assert.That(this.root.Resolve<MatchEnterWorldBridge>(), Is.Not.Null);
            Assert.That(this.root.Resolve<GameContentService>(), Is.Not.Null);
        }

        [Test]
        public void NetworkSettings_AdvertiseTheSharedGameLogicTheClientWasCompiledWith()
        {
            // Resolved from the container ClientRootInstaller built, i.e. the settings the shipped
            // NetworkClient reads, not a copy the test assembled.
            var settings = this.root.Resolve<NetworkSettings>();

            Assert.That(global::Shared.GameLogic.SglIdentity.Id, Is.Not.Empty, "the control: the pinned package has an id");
            Assert.That(settings.SglId, Is.EqualTo(global::Shared.GameLogic.SglIdentity.Id));
        }

        [Test]
        public void NetworkSettings_AdvertiseTheEngineContractTheClientWasCompiledWith()
        {
            var settings = this.root.Resolve<NetworkSettings>();

            Assert.That(global::Shared.GameLogic.SglIdentity.EngineContract, Is.Not.Empty, "the control: the pinned package has an engine contract");
            Assert.That(settings.EngineContract, Is.EqualTo(global::Shared.GameLogic.SglIdentity.EngineContract));
        }

        [Test]
        public void EconomyRootServices_Resolve_WithTheirProductionImplementations()
        {
            Assert.That(this.root.Resolve<ICatalogSource>(), Is.SameAs(this.root.Resolve<GameServerCatalogSource>()));
            Assert.That(this.root.Resolve<NakamaCatalogSource>(), Is.Not.Null);
            Assert.That(this.root.Resolve<IAccountWalletSource>(), Is.SameAs(this.root.Resolve<NakamaWalletSource>()));
            Assert.That(this.root.Resolve<ILocaleProvider>(), Is.SameAs(this.root.Resolve<DeviceLocaleProvider>()));
            Assert.That(this.root.Resolve<IAssetDownloader>(), Is.SameAs(this.root.Resolve<UnityWebRequestAssetDownloader>()));
            Assert.That(this.root.Resolve<IAssetCache>(), Is.SameAs(this.root.Resolve<AssetCache>()));
            Assert.That(this.root.Resolve<IIapServices>(), Is.SameAs(this.root.Resolve<DummyIapServices>()));
            Assert.That(this.root.Resolve<IVisualTreeAssetLoader>(), Is.SameAs(this.root.Resolve<AddressableAssetLoader>()));
            Assert.That(this.root.Resolve<IVendorPointSource>(), Is.SameAs(this.root.Resolve<ConfiguredVendorPointSource>()));
            Assert.That(this.root.Resolve<IVendorPointSource>().Points, Is.Empty);
        }

        [Test]
        public void EconomySceneServices_Resolve_ThroughTheirProductionConstructors()
        {
            Assert.That(this.scene.Resolve<IGameplayCommandChannel>(), Is.SameAs(this.scene.Resolve<NetworkClientCommandChannel>()));
            Assert.That(this.scene.Resolve<IInventoryService>(), Is.SameAs(this.scene.Resolve<InventoryService>()));
            Assert.That(this.scene.Resolve<IResourceService>(), Is.SameAs(this.scene.Resolve<ResourceService>()));
            Assert.That(this.scene.Resolve<IShopService>(), Is.SameAs(this.scene.Resolve<ShopService>()));
            Assert.That(this.scene.Resolve<IPurchaseService>(), Is.SameAs(this.scene.Resolve<PurchaseService>()));
            Assert.That(this.scene.Resolve<IPurchaseService>().ActiveStore, Is.EqualTo("fake"));
            Assert.That(this.scene.Resolve<CurrencyHudView>(), Is.Not.Null);
            Assert.That(this.scene.Resolve<CurrencyHudViewModel>(), Is.SameAs(this.scene.Resolve<CurrencyHudViewModel>()));
            Assert.That(this.scene.Resolve<EconomyUiHost>(), Is.Not.Null);
            Assert.That(this.scene.Resolve<VendorProximity>(), Is.Not.Null);
            Assert.That(this.scene.Resolve<UIToolkitViewFactory>(), Is.Not.Null);
            Assert.That(this.scene.Resolve<IScreenScopeFactory>(), Is.Not.Null);
            Assert.That(this.scene.Resolve<IScreenNavigator>(), Is.SameAs(this.scene.Resolve<ScreenNavigator>()));
            Assert.That(this.scene.Resolve<ShopViewModel>(), Is.Not.Null);
        }

        [Test]
        public void NoContentOrigin_UsesNakamaCatalog_AndResolvesSceneResources()
        {
            var args = TestArgs(null);
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            args.World = this.world;
            args.Library = this.library;
            args.Loader = new FakeViewPrefabLoader();
#endif
            var builder = new ContainerBuilder();
            ClientRootInstaller.Install(builder, args);
            using var noUrlRoot = builder.Build();
            using var noUrlScene = noUrlRoot.CreateScope(MainSceneInstaller.Install);

            Assert.That(noUrlRoot.Resolve<ICatalogSource>(), Is.SameAs(noUrlRoot.Resolve<NakamaCatalogSource>()));
            Assert.That(noUrlScene.Resolve<IResourceService>(), Is.SameAs(noUrlScene.Resolve<ResourceService>()));
        }

        [Test]
        public void ShopScreenRegistration_UsesTheCatalogShopLayoutAndModalViewModel()
        {
            var registration = this.scene.Resolve<ScreenRegistry>().Get(typeof(ShopViewModel));
            Assert.That(registration.ViewType, Is.EqualTo(typeof(ShopView)));
            Assert.That(registration.AssetKey, Is.EqualTo(ShopView.AssetKey));
            Assert.That(registration.Options.HasFlag(ScreenOptions.Modal), Is.True);
        }

        [Test]
        public void ScreenScopes_ShareTheSceneServicesAndRootStore()
        {
            using var screen = this.scene.CreateScope();
            foreach (var type in new[] { typeof(IGameplayCommandChannel), typeof(IInventoryService),
                         typeof(IResourceService), typeof(IShopService), typeof(IPurchaseService),
                         typeof(CurrencyHudViewModel), typeof(CurrencyHudView), typeof(IScreenNavigator) })
                Assert.That(screen.Resolve(type), Is.SameAs(this.scene.Resolve(type)), type.Name);
            Assert.That(screen.Resolve<IIapServices>(), Is.SameAs(this.root.Resolve<IIapServices>()));
            Assert.That(screen.Resolve<IAssetCache>(), Is.SameAs(this.root.Resolve<IAssetCache>()));
            Assert.That(screen.Resolve<ShopViewModel>(), Is.Not.SameAs(this.scene.Resolve<ShopViewModel>()),
                "screen ViewModels belong to each screen, while transaction and balance state belong to the scene");
        }

        [Test]
        public void SceneFramePump_DeliversResourcePushesToTheHudAndShopErrorsOnTheCallingThread()
        {
            var channel = new EconomyChannel();
            using var composed = this.root.CreateScope(builder =>
            {
                MainSceneInstaller.Install(builder);
                // Substitute only the transport and HTTP input seams. Every service, view,
                // HUD binder and frame driver still comes from the production installer.
                builder.RegisterInstance<IGameplayCommandChannel>(channel);
                builder.RegisterInstance<ICatalogSource>(new EconomyCatalogSource());
            });
            var resources = composed.Resolve<IResourceService>();
            resources.RefreshCatalogAsync(CancellationToken.None).GetAwaiter().GetResult();
            var change = new ResourcesChanged { OperationId = "wiring", CatalogVersion = 1 };
            change.Balances.Add(new Balance { ResourceId = "tokens", Amount = 25 });
            channel.Push(GameplayOpcodes.ResourcesChanged, change.ToByteArray());
            var inventory = new InventoryView();
            inventory.Items.Add(new ItemStack { InstanceId = "stack", ItemId = "tea", Quantity = 1 });
            channel.Push(GameplayOpcodes.InventoryChanged, new InventoryChanged { View = inventory }.ToByteArray());

            var shop = composed.Resolve<IShopService>();
            Assert.That(shop.BuyAsync("vendor", "offer", CancellationToken.None).GetAwaiter().GetResult(), Is.False);
            Assert.That(channel.LastOpcode, Is.EqualTo(GameplayOpcodes.Buy));
            Assert.That(composed.Resolve<IInventoryService>().Current.Items[0].InstanceId, Is.EqualTo("stack"));
            var host = composed.Resolve<EconomyUiHost>();
            Assert.That(host.CurrencyRoot.Q<Label>("balance"), Is.Null, "pushes must wait for the main-thread pump");
            var resourceThread = -1;
            var shopThread = -1;
            resources.Changed += () => resourceThread = Thread.CurrentThread.ManagedThreadId;
            shop.Changed += () => shopThread = Thread.CurrentThread.ManagedThreadId;

            composed.Resolve<IEnumerable<ITickable>>().OfType<EconomySceneDriver>().Single().Tick();

            Assert.That(host.CurrencyRoot.Q<Label>("balance").text, Is.EqualTo("25"));
            Assert.That(shop.LastError, Is.EqualTo("out_of_range"));
            Assert.That(resourceThread, Is.EqualTo(Thread.CurrentThread.ManagedThreadId));
            Assert.That(shopThread, Is.EqualTo(Thread.CurrentThread.ManagedThreadId));
        }

        [Test]
        public void EverySceneEntryPoint_Resolves_ThroughTheChildScope()
        {
            var startables = this.scene.Resolve<IEnumerable<IStartable>>().Select(s => s.GetType()).ToList();
            Assert.That(startables, Does.Contain(typeof(MainSessionDriver)));
            Assert.That(startables, Does.Contain(typeof(GameplayPanelDriver)));
            Assert.That(startables, Does.Contain(typeof(EconomySceneDriver)));
            Assert.That(this.scene.Resolve<IEnumerable<ITickable>>().Select(t => t.GetType()), Does.Contain(typeof(GameplayPanelDriver)));
            Assert.That(this.scene.Resolve<IEnumerable<ITickable>>().Select(t => t.GetType()), Does.Contain(typeof(MainSessionDriver)));
            Assert.That(this.scene.Resolve<IEnumerable<ITickable>>().Select(t => t.GetType()), Does.Contain(typeof(EconomySceneDriver)));
            Assert.That(this.scene.Resolve<IEnumerable<ITickable>>().Select(t => t.GetType()), Does.Contain(typeof(SocialSceneDriver)));
        }

        [Test]
        public void SocialShortcuts_AreBlockedByTextFocusProbe()
        {
            Assert.That(SocialSceneDriver.ShouldIgnoreShortcuts(() => true), Is.True);
            Assert.That(SocialSceneDriver.ShouldIgnoreShortcuts(() => false), Is.False);
        }

#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
        [Test]
        public void DotsLayer_Resolves_FromTheRootInstaller()
        {
            Assert.That(this.root.Resolve<DotsViewLibraryReference>(), Is.Not.Null);
            Assert.That(this.root.Resolve<IViewAssetProvider>(), Is.InstanceOf<LeasedViewAssetProvider>());
            Assert.That(this.root.Resolve<EntityViewRegistry>(), Is.Not.Null);
            Assert.That(this.root.Resolve<ChunkViewProvisioner>(), Is.Not.Null);
            Assert.That(this.root.Resolve<ISimulationModel>(), Is.Not.Null);
            Assert.That(this.root.Resolve<IEcsWorldProvider>().World, Is.SameAs(this.world),
                "the provider must hand out the world the root installer was given");
#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
            Assert.That(this.root.Resolve<LocalMovePredictor>(), Is.Not.Null);
#endif
        }
#endif

        /// <summary>
        /// Guard: a registration dropped from an installer fails this test by name. The lists are
        /// the old hand-written SetUp (root: networking, Nakama, content, drivers) plus the DOTS
        /// layer that SetUp never covered.
        /// </summary>
        [Test]
        public void Installers_Register_EveryExpectedProductionType()
        {
            var rootBuilder = new ContainerBuilder();
            ClientRootInstaller.Install(rootBuilder, TestArgs().WithTestDots());

            var expectedRoot = new List<Type>
            {
                typeof(BackendSettings),
                typeof(IGameplayInputSource),
                typeof(GameplayInputRouter),
                typeof(NetworkClient),
                typeof(IAuthProvider),
                typeof(ITransportFactory),
                typeof(NakamaSessionService),
                typeof(CharacterSelectionState),
                typeof(CharacterService),
                typeof(PartyService),
                ChatFilterType, typeof(SocialService), typeof(ISocialMatchSource),
                typeof(ISocialWorldConnector), typeof(MatchEnterWorldBridge),
                typeof(GameContentService),
                typeof(ICatalogSource), typeof(GameServerCatalogSource), typeof(NakamaCatalogSource),
                typeof(IAccountWalletSource), typeof(NakamaWalletSource),
                typeof(ILocaleProvider), typeof(DeviceLocaleProvider),
                typeof(IAssetDownloader), typeof(UnityWebRequestAssetDownloader),
                typeof(IAssetCache), typeof(AssetCache), typeof(IIapServices), typeof(DummyIapServices),
                typeof(IVisualTreeAssetLoader), typeof(AddressableAssetLoader),
                typeof(IVendorPointSource), typeof(ConfiguredVendorPointSource),
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
                typeof(DotsViewLibraryReference),
                typeof(IViewAssetProvider),
                typeof(EntityViewRegistry),
                typeof(ChunkViewProvisioner),
                typeof(ISimulationModel),
                typeof(IEcsWorldProvider),
#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
                typeof(LocalMovePredictor),
#endif
#endif
            };
            var missingRoot = expectedRoot.Where(t => !rootBuilder.Exists(t, true)).Select(t => t.Name).ToList();
            Assert.That(missingRoot, Is.Empty, "ClientRootInstaller no longer registers: " + string.Join(", ", missingRoot));

            var sceneBuilder = new ContainerBuilder();
            MainSceneInstaller.Install(sceneBuilder);
            var expectedScene = new[]
            {
                typeof(MainSessionDriver),
                typeof(GameplayPanelDriver),
                typeof(EconomySceneDriver),
                typeof(SocialSceneDriver),
                typeof(IGameplayCommandChannel), typeof(NetworkClientCommandChannel),
                typeof(IInventoryService), typeof(InventoryService),
                typeof(IResourceService), typeof(ResourceService),
                typeof(IShopService), typeof(ShopService), typeof(IPurchaseService), typeof(PurchaseService),
                typeof(EconomyUiHost), typeof(CurrencyHudViewModel), typeof(CurrencyHudView),
                typeof(VendorProximity),
                typeof(UIToolkitViewFactory), typeof(ScreenRegistry), typeof(IScreenScopeFactory),
                typeof(IScreenNavigator), typeof(ScreenNavigator), typeof(ShopViewModel),
                typeof(IStartable),
                typeof(ITickable),
            };
            var missingScene = expectedScene.Where(t => !sceneBuilder.Exists(t, true)).Select(t => t.Name).ToList();
            Assert.That(missingScene, Is.Empty, "MainSceneInstaller no longer registers: " + string.Join(", ", missingScene));
        }

        private sealed class EconomyCatalogSource : ICatalogSource
        {
            public UniTask<EconomyCatalogView> FetchAsync(string hash, CancellationToken ct) => UniTask.FromResult(
                new EconomyCatalogView(new EconomyCatalog(EconomyCatalog.SchemaV1, "en", new[]
                {
                    new CurrencyDefinition("tokens", new LocalizedText(new Dictionary<string, string> { { "en", "Tokens" } }),
                        CurrencyHolder.Account, CurrencyKind.Soft, hudVisible: true),
                }), 1, "wiring"));
        }

        private sealed class EconomyChannel : IGameplayCommandChannel
        {
            public event Action<uint, byte[]> PushReceived;
            public uint LastOpcode { get; private set; }
            public UniTask<GameplayCommandResult> SendAsync(uint opcode, byte[] payload, CancellationToken ct)
            {
                this.LastOpcode = opcode;
                return UniTask.FromResult(new GameplayCommandResult(false, "out_of_range", null));
            }
            public void Push(uint opcode, byte[] payload) => this.PushReceived?.Invoke(opcode, payload);
        }
    }

    internal static class RootInstallerArgsTestExtensions
    {
        /// <summary>The builder-only guard never builds, but RegisterDots still reads the library, so give it one.</summary>
        public static RootInstallerArgs WithTestDots(this RootInstallerArgs args)
        {
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            args.Mode = DotsViewProviderMode.Primitive;
#endif
            return args;
        }
    }
}
