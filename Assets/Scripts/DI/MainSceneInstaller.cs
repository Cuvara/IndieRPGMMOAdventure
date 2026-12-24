namespace Scripts.DI
{
    using VContainer;
    using VContainer.Unity;
    using System;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Managers;
    using Cuvara.UIToolkit.VContainer;
    using Cuvara.UIToolkit.View;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Scripts.Nakama.Economy;
    using Scripts.UI.Hud.Currency;
    using Scripts.UI.Shop;
    using Scripts.UI.Login;
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER && CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
    using Scripts.DI.Dots;
    using UnityEngine;
#endif

    /// <summary>
    /// The registrations of <c>MainSceneScope</c>. Production and <c>ContainerResolutionTests</c>
    /// both call it, on a child of the root container.
    /// </summary>
    public static class MainSceneInstaller
    {
        public static void Install(IContainerBuilder builder)
        {
            // One adapter and one instance of each service for this scene, including child
            // screen scopes. Subscribe before the session starts, so the join push is retained.
            builder.Register<NetworkClientCommandChannel>(Lifetime.Singleton).As<IGameplayCommandChannel>().AsSelf();
            builder.Register<InventoryService>(Lifetime.Singleton).As<IInventoryService>().AsSelf();
            builder.Register<ResourceService>(Lifetime.Singleton).As<IResourceService>().AsSelf();
            builder.Register<ShopService>(Lifetime.Singleton).As<IShopService>().AsSelf();
            // PurchaseService writes to this scene's resources. A root singleton cannot
            // depend on a child service; the store adapter and Nakama session stay root-owned.
            // Transactions remain in memory for the MainScene scope's lifetime.
            builder.Register<PurchaseService>(Lifetime.Singleton).As<IPurchaseService>().AsSelf();

            builder.Register<EconomyUiHost>(Lifetime.Singleton);
            builder.Register<CurrencyHudView>(resolver => new CurrencyHudView(
                    resolver.Resolve<EconomyUiHost>().CurrencyRoot), Lifetime.Singleton)
                .As<ICurrencyHudView>().AsSelf();
            builder.Register<CurrencyHudPresenter>(Lifetime.Singleton);
            builder.Register<VendorProximity>(Lifetime.Singleton);
            builder.Register<UIToolkitViewFactory>(Lifetime.Singleton);
            builder.Register<ScreenRegistry>(Lifetime.Singleton);
            builder.Register<IScreenScopeFactory, VContainerScreenScopeFactory>(Lifetime.Singleton);
            builder.Register<ScreenNavigator>(resolver => new ScreenNavigator(
                    resolver.Resolve<ScreenRegistry>(), resolver.Resolve<IScreenScopeFactory>(),
                    resolver.Resolve<UIToolkitViewFactory>(),
                    (Func<ViewLayers>)(() => resolver.Resolve<EconomyUiHost>().Layers)), Lifetime.Singleton)
                .As<IScreenNavigator>().AsSelf();
            builder.RegisterScreen<ShopViewModel, ShopView>(ShopView.AssetKey, ScreenOptions.Modal);

            // The Login screen (MVVM) on the same navigator: a full screen in the show layer, under
            // the Shop modal and the session overlay. The gate carries its choice to the session
            // driver; the describe function words a failed sign-in like the session overlay does.
            // Registered explicitly because VContainer resolves every constructor parameter and
            // ignores the ViewModel's optional default.
            builder.Register<LoginGate>(Lifetime.Singleton);
            builder.Register<NakamaLoginService>(Lifetime.Singleton).As<ILoginService>().AsSelf();
            builder.RegisterInstance<Func<Exception, string>>(DescribeLoginFailure);
            builder.RegisterScreen<LoginViewModel, LoginView>(LoginView.AssetKey, ScreenOptions.None);
            builder.RegisterEntryPoint<EconomySceneDriver>();

            // The session: login (automatic or the Login screen), gateway connect, harness
            // markers. An entry point so the scene carries no object for it and the scope's
            // disposal ends the session.
            builder.RegisterEntryPoint<MainSessionDriver>();

            // Core v3 gameplay surface: content download, inventory commands on the command
            // channel, and the runtime-hosted panel (stat block, statuses, inventory).
            builder.RegisterEntryPoint<GameplayPanelDriver>();

#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER && CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
            // Same pattern, same reason as the root installer's NetworkBootstrap callback: a build
            // callback injects the component when it is present and is a no-op when it is not,
            // where RegisterComponentInHierarchy resolves eagerly and would throw in any scene
            // without a DotsWorldBridge.
            builder.RegisterBuildCallback(container =>
            {
                var bridge = UnityEngine.Object.FindAnyObjectByType<DotsWorldBridge>();
                if (bridge != null)
                {
                    container.Inject(bridge);
                }
            });
#endif
        }

        /// <summary>
        /// The Login screen's error line for a failed sign-in: the session overlay's wording
        /// (<see cref="SessionFailureMapper.Describe"/>), with a fallback when the exception
        /// carries no message.
        /// </summary>
        internal static string DescribeLoginFailure(Exception exception)
        {
            var message = SessionFailureMapper.Describe(exception).Message;
            return string.IsNullOrWhiteSpace(message) ? "Sign-in failed." : message;
        }
    }
}
