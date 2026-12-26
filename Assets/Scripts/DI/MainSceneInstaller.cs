namespace Scripts.DI
{
    using VContainer;
    using VContainer.Unity;
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Managers;
    using Cuvara.UIToolkit.Theme;
    using Cuvara.UIToolkit.VContainer;
    using Cuvara.UIToolkit.View;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Scripts.Nakama.Economy;
    using Scripts.UI.Hud.Currency;
    using Scripts.UI.Shop;
    using Scripts.UI.Inventory;
    using Scripts.UI.Party;
    using Scripts.UI.Settings;
    using Scripts.UI.Login;
    using Scripts.UI.Account;
    using Scripts.UI.Characters;
    using Scripts.Nakama;
    using Scripts.Nakama.Characters;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Social;
    using Scripts.Nakama.Social;
    using Scripts.Nakama.Moderation;
    using Scripts.UI.Social.Report;
    using Scripts.DI.Moderation;
    using Scripts.DI.Matchmaking;
    using Scripts.UI.Social.Matchmaking;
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

            // The inventory screen (docs/UI-ARCHITECTURE.md "Inventory screen"): a modal like the Shop
            // over the scene's InventoryService and the downloaded content, and the toggle the
            // gameplay panel driver calls on the inventory key (pop when on top, otherwise push).
            builder.RegisterScreen<InventoryViewModel, InventoryView>(InventoryView.AssetKey, ScreenOptions.Modal);
            builder.Register<InventoryScreenToggle>(Lifetime.Singleton).As<IInventoryScreenToggle>();

            // Settings uses the same navigator and one shared theme for its HUD entry and screen.
            // Pick the parameterless theme constructor explicitly (the other takes a StyleSheet).
            builder.Register<CuvaraThemeService>(_ =>
                {
                    var theme = new CuvaraThemeService();
                    var light = UnityEngine.Resources.Load<UnityEngine.UIElements.StyleSheet>("Settings/SettingsLight");
                    var dark = UnityEngine.Resources.Load<UnityEngine.UIElements.StyleSheet>("Settings/SettingsDark");
                    theme.RegisterModeSheets(light, dark);
                    theme.SetModeSheet(dark);
                    return theme;
                }, Lifetime.Singleton)
                .As<ICuvaraThemeService>().AsSelf();
            builder.Register<SettingsModel>(Lifetime.Singleton);
            builder.Register<SettingsRuntime>(Lifetime.Singleton).As<ISettingsRuntime>();
            builder.Register<NakamaSettingsSession>(Lifetime.Singleton).As<ISettingsSession>();
            builder.RegisterScreen<SettingsViewModel, SettingsView>(SettingsView.AssetKey, ScreenOptions.Modal);
            builder.Register<SettingsScreenToggle>(Lifetime.Singleton).As<ISettingsScreenToggle>();
            builder.Register<SettingsEntryPoint>(Lifetime.Singleton);
            // The package theme loads a Resources asset on construction. Defer the UI host's
            // resolution until Start, keeping entry-point construction free of Unity objects.
            builder.Register<Func<SettingsEntryPoint>>(
                resolver => () => resolver.Resolve<SettingsEntryPoint>(), Lifetime.Singleton);
            builder.RegisterEntryPoint<SettingsSceneEntryPoint>();

            // The Login screen (MVVM) on the same navigator: a full screen in the show layer, under
            // the Shop modal and the session overlay. The gate carries its choice to the session
            // driver; the describe function words a failed sign-in like the session overlay does.
            // Registered explicitly because VContainer resolves every constructor parameter and
            // ignores the ViewModel's optional default.
            builder.Register<LoginGate>(Lifetime.Singleton);
            builder.Register<NakamaLoginService>(Lifetime.Singleton).As<ILoginService>().AsSelf();
            builder.RegisterInstance<Func<Exception, string>>(DescribeLoginFailure);
            builder.RegisterScreen<LoginViewModel, LoginView>(LoginView.AssetKey, ScreenOptions.None);

            // Account recovery (docs/ACCOUNT-RECOVERY.md): the account seam over the same Nakama
            // session, the in-world "Secure your account" popup with its HUD entry button, and the
            // Recover screen. The Recover screen uses the Login screen's options, so it is pushed
            // into the same layer and covers the Login screen beneath it.
            builder.Register<NakamaAccountService>(Lifetime.Singleton).As<IAccountService>();
            builder.RegisterPopup<SecureAccountViewModel, SecureAccountView>(SecureAccountView.AssetKey);
            builder.RegisterScreen<RecoverAccountViewModel, RecoverAccountView>(RecoverAccountView.AssetKey, ScreenOptions.None);
            builder.RegisterEntryPoint<AccountEntryPoint>();
            builder.RegisterScreen<SocialChatViewModel, SocialChatView>(SocialChatView.AssetKey, ScreenOptions.Modal);
            builder.RegisterScreen<FriendsViewModel, FriendsView>(FriendsView.AssetKey, ScreenOptions.Modal);
            builder.RegisterScreen<GuildViewModel, GuildView>(GuildView.AssetKey, ScreenOptions.Modal);
            // Transient, not scoped: each newly pushed screen resolves the current SocialService client.
            // A screen already open during reconnect keeps its original facade until the screen closes.
            builder.Register<IChatService>(resolver => resolver.Resolve<SocialService>().Chat, Lifetime.Transient);
            builder.Register<IFriendsService>(resolver => resolver.Resolve<SocialService>().Friends, Lifetime.Transient);
            builder.Register<IGuildService>(resolver => resolver.Resolve<SocialService>().Guild, Lifetime.Transient);
            builder.RegisterEntryPoint<SocialSceneDriver>();

            // The party screen (docs/UI-ARCHITECTURE.md "Party screen"): a modal over the root's
            // PartyService through the NakamaPartyClient adapter (the one PartyService, so a party the
            // session flow created is the one the screen shows), the toggle, and the P-key driver.
            builder.RegisterScreen<PartyViewModel, PartyView>(PartyView.AssetKey, ScreenOptions.Modal);
            builder.Register<NakamaPartyClient>(Lifetime.Singleton).As<IPartyClient>();
            builder.Register<PartyScreenToggle>(Lifetime.Singleton).As<IPartyScreenToggle>();
            builder.RegisterEntryPoint<PartySceneDriver>();

            // The report-player screen (docs/UI-ARCHITECTURE.md "Report-player screen"): a modal the
            // friends and chat rows push with the target, over the Nakama report_player RPC through
            // the NakamaReportPlayerClient adapter. The friends and chat ViewModels also read the
            // adapter's UserId to hide the Report action on the player's own row and messages.
            builder.RegisterScreen<ReportPlayerViewModel, ReportPlayerView>(ReportPlayerView.AssetKey, ScreenOptions.Modal);
            builder.Register<ReportPlayerRpc>(Lifetime.Singleton);
            builder.Register<NakamaReportPlayerClient>(Lifetime.Singleton).As<IReportPlayerClient>();

            // The matchmaking screen (docs/UI-ARCHITECTURE.md "Matchmaking screen"): a modal over the
            // root's one ISocialMatchSource (SocialService) through the NakamaMatchmakingClient adapter,
            // the content ids from -cuvara-matchmaking-content / CUVARA_MATCHMAKING_CONTENT (none
            // built in), the toggle, and the M-key driver. MatchEnterWorldBridge (root) still routes a
            // found match into the world; the adapter only mirrors the ticket state for the screen.
            builder.RegisterScreen<MatchmakingViewModel, MatchmakingView>(MatchmakingView.AssetKey, ScreenOptions.Modal);
            builder.Register<NakamaMatchmakingClient>(Lifetime.Singleton).As<IMatchmakingClient>();
            builder.Register<ConfiguredMatchmakingContentCatalog>(Lifetime.Singleton).As<IMatchmakingContentCatalog>();
            builder.Register<MatchmakingScreenToggle>(Lifetime.Singleton).As<IMatchmakingScreenToggle>();
            builder.RegisterEntryPoint<MatchmakingSceneDriver>();

            builder.RegisterEntryPoint<EconomySceneDriver>();

            // The character picker (docs/UI-ARCHITECTURE.md "Character picker"): the roster seam
            // over the Nakama character module, the gate the session driver waits on between the
            // login and the gateway token, and the full screen in the Login screen's layer. The
            // ViewModel's describe function is the Func registered above; the adapter already
            // words every roster failure, so it passes the text through.
            builder.Register<CharacterPickerGate>(Lifetime.Singleton);
            builder.Register<NakamaCharacterRosterService>(Lifetime.Singleton).As<ICharacterRosterService>();
            builder.RegisterScreen<CharacterPickerViewModel, CharacterPickerView>(CharacterPickerView.AssetKey, ScreenOptions.None);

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

        /// <summary>Which <see cref="IAccountService"/> call failed; decides how an HTTP 401 reads.</summary>
        internal enum AccountOperation
        {
            GetRecoveryEmail,
            LinkEmail,
            RecoverWithEmail,
        }

        /// <summary>
        /// The account screens' <see cref="IAccountService"/> over <see cref="NakamaSessionService"/>:
        /// the same session the Login screen and the session driver use. Recovery never creates an
        /// account (<see cref="NakamaSessionService.RecoverWithEmailAsync"/> pins <c>create</c> to
        /// <c>false</c>).
        /// </summary>
        /// <remarks>
        /// Every failure except a cancellation leaves as an <see cref="AccountException"/>
        /// (<see cref="MapFailure"/>). Nothing here logs; the email and the password are only
        /// passed on to Nakama.
        /// </remarks>
        public sealed class NakamaAccountService : IAccountService
        {
            private readonly NakamaSessionService nakama;

            public NakamaAccountService(NakamaSessionService nakama)
            {
                this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
            }

            /// <inheritdoc />
            public bool HasSession => this.nakama.IsSessionValid;

            /// <inheritdoc />
            public async Task<string> GetRecoveryEmailAsync(CancellationToken cancellationToken)
            {
                try
                {
                    return await this.nakama.GetRecoveryEmailAsync(cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    throw MapFailure(exception, AccountOperation.GetRecoveryEmail);
                }
            }

            /// <inheritdoc />
            public async Task LinkEmailAsync(string email, string password, CancellationToken cancellationToken)
            {
                try
                {
                    await this.nakama.LinkEmailAsync(email, password, cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    throw MapFailure(exception, AccountOperation.LinkEmail);
                }
            }

            /// <inheritdoc />
            public async Task<string> RecoverWithEmailAsync(string email, string password, CancellationToken cancellationToken)
            {
                try
                {
                    var session = await this.nakama.RecoverWithEmailAsync(email, password, cancellationToken);
                    return session?.UserId;
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    throw MapFailure(exception, AccountOperation.RecoverWithEmail);
                }
            }

            /// <summary>
            /// Classifies a failed account call as an <see cref="AccountException"/>; the table in
            /// <c>docs/ACCOUNT-RECOVERY.md</c> "Error mapping".
            /// </summary>
            /// <remarks>
            /// Nakama's HTTP status decides: 400 invalid input, 401 wrong password on a recovery and
            /// an expired session otherwise, 404 unknown account, 409 email in use, 408, 5xx and a
            /// transport failure (status 0 or below) network. <see cref="InvalidOperationException"/>
            /// (no session), <see cref="ArgumentException"/> (empty email or password) and the
            /// transport exceptions map by type. The message names the operation, the failure and the
            /// status only, never the email or the password; the original exception is the inner
            /// exception. Callers let <see cref="OperationCanceledException"/> pass instead.
            /// </remarks>
            internal static AccountException MapFailure(Exception exception, AccountOperation operation)
            {
                if (exception == null) throw new ArgumentNullException(nameof(exception));
                if (exception is AccountException account) return account;

                long? status = null;
                AccountFailure failure;
                switch (exception)
                {
                    case global::Nakama.ApiResponseException api:
                        status = api.StatusCode;
                        failure = FromStatus(api.StatusCode, operation);
                        break;
                    // Before InvalidOperationException: WebException derives from it.
                    case TimeoutException _:
                    case System.Net.Http.HttpRequestException _:
                    case System.Net.WebException _:
                        failure = AccountFailure.Network;
                        break;
                    case InvalidOperationException _:
                        failure = AccountFailure.NoSession;
                        break;
                    case ArgumentException _:
                        failure = AccountFailure.InvalidInput;
                        break;
                    default:
                        failure = AccountFailure.Unknown;
                        break;
                }

                var message = status.HasValue
                    ? $"{operation} failed: {failure} (HTTP {status.Value})."
                    : $"{operation} failed: {failure} ({exception.GetType().Name}).";
                return new AccountException(failure, message, exception);
            }

            private static AccountFailure FromStatus(long status, AccountOperation operation)
            {
                switch (status)
                {
                    case 400: return AccountFailure.InvalidInput;
                    // A recovery sign-in is the only call that sends a password Nakama checks; on
                    // the other two a 401 is the session token being refused.
                    case 401:
                        return operation == AccountOperation.RecoverWithEmail
                            ? AccountFailure.WrongPassword
                            : AccountFailure.NoSession;
                    case 404: return AccountFailure.UnknownAccount;
                    case 409: return AccountFailure.EmailInUse;
                    case 408: return AccountFailure.Network;
                }

                return status <= 0 || status >= 500 ? AccountFailure.Network : AccountFailure.Unknown;
            }
        }

        /// <summary>
        /// The character picker's <see cref="ICharacterRosterService"/> over
        /// <see cref="CharacterService"/> (ADR-31): the same Nakama session the Login screen
        /// authenticated. Create takes the lowest free slot; delete removes the roster entry only,
        /// and the character's state stays on the game server.
        /// </summary>
        /// <remarks>
        /// Every failure except a cancellation leaves as a <see cref="CharacterException"/> whose
        /// message is the player-facing line (<see cref="DescribeRosterFailure"/>); the original
        /// exception is the inner exception. Nothing here logs.
        /// </remarks>
        public sealed class NakamaCharacterRosterService : ICharacterRosterService
        {
            private readonly CharacterService characters;

            public NakamaCharacterRosterService(CharacterService characters)
            {
                this.characters = characters ?? throw new ArgumentNullException(nameof(characters));
            }

            /// <inheritdoc />
            public async Task<CharacterRosterSnapshot> ListAsync(CancellationToken cancellationToken)
            {
                CharacterRoster roster;
                try
                {
                    roster = await this.characters.ListAsync(cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    throw MapRosterFailure(exception);
                }

                var entries = new CharacterRosterEntry[roster.Characters.Count];
                for (var i = 0; i < entries.Length; i++)
                {
                    entries[i] = ToEntry(roster.Characters[i]);
                }

                return new CharacterRosterSnapshot(entries, roster.MaxSlots);
            }

            /// <inheritdoc />
            public async Task<CharacterRosterEntry> CreateAsync(string name, CancellationToken cancellationToken)
            {
                Scripts.Nakama.Characters.CharacterInfo created;
                try
                {
                    created = await this.characters.CreateAsync(name, -1, cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    throw MapRosterFailure(exception);
                }

                return ToEntry(created);
            }

            /// <inheritdoc />
            public async Task DeleteAsync(string characterId, CancellationToken cancellationToken)
            {
                try
                {
                    await this.characters.DeleteAsync(characterId, cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    throw MapRosterFailure(exception);
                }
            }

            // CharacterService drops id-less entries from a list and refuses an id-less create,
            // so the entry's non-empty id requirement holds.
            private static CharacterRosterEntry ToEntry(in Scripts.Nakama.Characters.CharacterInfo info) =>
                new CharacterRosterEntry(info.Id, info.Name, info.Slot);

            private static CharacterException MapRosterFailure(Exception exception) =>
                new CharacterException(DescribeRosterFailure(exception), exception);
        }

        /// <summary>
        /// The character picker's error line for a failed roster call. The Nakama character
        /// module's refusals (<c>backend/nakama/character/errors.go</c>) are worded for a player;
        /// a transport failure or no session asks to check the connection; any other refusal
        /// keeps the server's own text.
        /// </summary>
        internal static string DescribeRosterFailure(Exception exception)
        {
            if (exception == null) return "The character request failed.";

            // CharacterService wraps the server's refusal as "Nakama RPC '<rpc>' was refused: <text>".
            var message = exception.Message ?? string.Empty;
            if (Has(message, "invalid character name"))
            {
                return $"That name is not allowed. Use {Scripts.Session.CharacterSelection.NameMinLength}-" +
                       $"{Scripts.Session.CharacterSelection.NameMaxLength} letters, digits or '_'.";
            }

            if (Has(message, "character roster is full")) return "Your roster is full. Delete a character to make room.";
            if (Has(message, "character not found")) return "That character no longer exists. Reload the list.";
            if (Has(message, "rate limited")) return "Too many requests. Wait a moment and try again.";
            if (Has(message, "concurrently")) return "Your roster changed elsewhere. Try again.";
            if (Has(message, "unauthenticated")) return "Your session has expired. Sign in again.";

            if (exception is CharacterException)
            {
                const string refused = "was refused: ";
                var at = message.IndexOf(refused, StringComparison.Ordinal);
                return at >= 0 && at + refused.Length < message.Length
                    ? "The server refused: " + message.Substring(at + refused.Length)
                    : "The server sent an unexpected answer. Try again.";
            }

            // CharacterService raises InvalidOperationException for no session and for a transport
            // failure (the RPC never got an answer).
            if (exception is InvalidOperationException || exception is TimeoutException)
            {
                return "Could not reach the server. Check your connection and try again.";
            }

            return string.IsNullOrWhiteSpace(message) ? "The character request failed." : message;
        }

        private static bool Has(string message, string text) =>
            message.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// Signs out of the root-owned Nakama session and ends the root-owned netcode connection
        /// before replacing this scene. The new MainSessionDriver shows Login unless the existing
        /// harness/CLI policy requests automatic login again.
        /// </summary>
        public sealed class NakamaSettingsSession : ISettingsSession
        {
            private readonly NakamaSessionService nakama;
            private readonly Cuvara.Netcode.Client.NetworkClient client;
            private bool reloading;

            public NakamaSettingsSession(NakamaSessionService nakama, Cuvara.Netcode.Client.NetworkClient client)
            {
                this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
                this.client = client ?? throw new ArgumentNullException(nameof(client));
            }

            public bool HasSession => this.nakama.IsSessionValid;

            public async UniTask LogoutAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (this.reloading) return;
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (!scene.IsValid() || scene.buildIndex < 0)
                    throw new InvalidOperationException("The active scene cannot be reloaded for logout.");

                this.reloading = true;
                try
                {
                    this.nakama.SignOut();
                    // Disconnect suppresses reconnect and releases both connections immediately.
                    // MainSessionDriver.Dispose also disconnects when the scene scope ends.
                    this.client.Disconnect();
                    UnityEngine.Debug.Log("[Settings] logout");
                    var reload = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(
                        scene.buildIndex, UnityEngine.SceneManagement.LoadSceneMode.Single);
                    if (reload == null) throw new InvalidOperationException("The logout scene reload did not start.");
                    // Scene teardown cancels the calling screen's lifetime. Once signed out,
                    // finish the reload even if that screen has already been disposed.
                    await reload.ToUniTask();
                }
                finally
                {
                    this.reloading = false;
                }
            }
        }

        /// <summary>Adapts the UI assembly's Settings host to VContainer's scene lifecycle.</summary>
        public sealed class SettingsSceneEntryPoint : IStartable, ITickable, IDisposable
        {
            private readonly Func<SettingsEntryPoint> createEntry;
            private SettingsEntryPoint entry;
            private bool started;
            private bool disposed;

            public SettingsSceneEntryPoint(Func<SettingsEntryPoint> createEntry)
            {
                this.createEntry = createEntry ?? throw new ArgumentNullException(nameof(createEntry));
            }

            public void Start()
            {
                if (this.disposed || this.started || UnityEngine.Application.isBatchMode) return;
                this.started = true;
                this.entry = this.createEntry();
                this.entry.Start();
            }

            public void Tick() => this.entry?.Tick();

            public void Dispose()
            {
                if (this.disposed) return;
                this.disposed = true;
                this.entry?.Dispose();
                this.entry = null;
            }
        }

        /// <summary>
        /// Hosts the in-world "Secure account" entry (<see cref="AccountEntryView"/>): one button,
        /// shown while a session exists, that opens the "Secure your account" popup.
        /// </summary>
        /// <remarks>
        /// <para><b>Its own UIDocument.</b> The gameplay panel's driver is not this feature's to
        /// change, so the entry is a separate <see cref="UnityEngine.UIElements.UIDocument"/> on the
        /// same <c>Resources/GameplayPanelSettings</c> at <see cref="SortingOrder"/>, below the
        /// navigator's layers (<see cref="EconomyUiHost"/>, 20): the popup always draws over the
        /// button. The layout is the Addressable <see cref="AccountEntryView.AssetKey"/>.</para>
        /// <para><b>Headless when it cannot show.</b> In batchmode nothing is created; missing
        /// panel settings or layout is one warning and no entry, like
        /// <see cref="GameplayPanelDriver"/>. The constructor touches no Unity object, so
        /// <c>ContainerResolutionTests</c> can build it.</para>
        /// </remarks>
        public sealed class AccountEntryPoint : IStartable, ITickable, IDisposable
        {
            /// <summary>The entry document's sorting order: below the navigator's 20.</summary>
            public const int SortingOrder = 10;

            private readonly IAccountService account;
            private readonly IScreenNavigator navigator;
            private readonly Cuvara.UIToolkit.Core.IVisualTreeAssetLoader loader;
            private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
            private AccountEntryViewModel viewModel;
            private AccountEntryView view;
            private UnityEngine.GameObject host;
            private bool disposed;

            public AccountEntryPoint(IAccountService account, IScreenNavigator navigator,
                Cuvara.UIToolkit.Core.IVisualTreeAssetLoader loader)
            {
                this.account = account ?? throw new ArgumentNullException(nameof(account));
                this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
                this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
            }

            public void Start()
            {
                if (this.disposed || UnityEngine.Application.isBatchMode) return;

                var settings = UnityEngine.Resources.Load<UnityEngine.UIElements.PanelSettings>(
                    GameplayPanelDriver.PanelSettingsResource);
                if (settings == null)
                {
                    Headless("panel settings missing in Resources");
                    return;
                }

                this.CreateAsync(settings, this.lifetime.Token).Forget();
            }

            public void Tick()
            {
                this.viewModel?.Refresh(this.account.HasSession);
            }

            public void Dispose()
            {
                if (this.disposed) return;
                this.disposed = true;
                this.lifetime.Cancel();
                this.lifetime.Dispose();

                // View first: DestroySelf unbinds it from the ViewModel.
                this.view?.DestroySelf();
                this.view = null;
                this.viewModel = null;
                if (this.host != null) UnityEngine.Object.Destroy(this.host);
                this.host = null;
            }

            private async UniTaskVoid CreateAsync(UnityEngine.UIElements.PanelSettings settings, CancellationToken token)
            {
                UnityEngine.UIElements.VisualTreeAsset layout;
                try
                {
                    layout = await this.loader.LoadAsync(AccountEntryView.AssetKey);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    Headless($"layout '{AccountEntryView.AssetKey}' did not load ({exception.GetType().Name})");
                    return;
                }

                if (this.disposed || token.IsCancellationRequested || layout == null)
                {
                    if (layout == null && !this.disposed) Headless($"layout '{AccountEntryView.AssetKey}' missing");
                    return;
                }

                // Inactive while wiring, so the document attaches to its panel exactly once.
                this.host = new UnityEngine.GameObject("AccountEntry");
                this.host.SetActive(false);
                var document = this.host.AddComponent<UnityEngine.UIElements.UIDocument>();
                document.panelSettings = settings;
                document.sortingOrder = SortingOrder;
                this.host.SetActive(true);

                this.view = new AccountEntryView(layout);
                document.rootVisualElement.Add(this.view.Root);
                Scripts.UI.Hud.SafeArea.DocumentSafeArea.Attach(document.rootVisualElement);
                this.viewModel = new AccountEntryViewModel(this.OpenAsync);
                this.view.Bind(this.viewModel);
                this.view.Show();
                this.viewModel.Refresh(this.account.HasSession);
            }

            private async UniTask OpenAsync()
            {
                // One popup: a second click while it opens, or while it is on top, does nothing.
                if (this.disposed || this.navigator.IsBusy || this.navigator.Top is SecureAccountViewModel) return;

                try
                {
                    await this.navigator.PushAsync<SecureAccountViewModel>();
                }
                catch (OperationCanceledException)
                {
                    // The scene is closing.
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[Account] secure account popup did not open ({exception.GetType().Name}).");
                }
            }

            private static void Headless(string reason)
            {
                UnityEngine.Debug.LogWarning($"[Account] secure account entry not shown: {reason}.");
            }
        }
    }
}
