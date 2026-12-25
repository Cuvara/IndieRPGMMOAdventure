namespace Scripts.DI
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Cuvara.Netcode.Client;
    using Cysharp.Threading.Tasks;
    using System.Collections.Generic;
    using Scripts.Nakama;
    using Scripts.Nakama.Characters;
    using Scripts.Nakama.Social;
    using Scripts.Session;
    using Scripts.Gameplay.Economy;
    using Scripts.UI.Characters;
    using Scripts.UI.Login;
    using Scripts.UI.Session;
    using Cuvara.UIToolkit.Flow;
    using UnityEngine;
    using VContainer.Unity;

    /// <summary>
    /// Backend addresses and the device identity this process plays as, resolved once by
    /// <c>GameLifetimeScope</c> from the command line / <c>CUVARA_*</c> environment and shared
    /// with whatever needs them.
    /// </summary>
    public sealed class BackendSettings
    {
        public BackendCommandLine.Settings Value;

        /// <summary>Device id to authenticate with; null means the machine's own identifier.</summary>
        public string DeviceId;
    }

    /// <summary>
    /// The MainScene session: authenticates the device with Nakama, connects to the map through
    /// the gateway, and reports each step with the markers the multi-client harness reads. Runs
    /// as a VContainer entry point of <c>MainSceneScope</c>, so it starts with the scene and is
    /// cancelled and disconnected when the scope is disposed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A container entry point rather than a scene component: the scene needs no object added,
    /// the dependencies (<c>NetworkClient</c>, <c>NakamaSessionService</c>, the resolved backend)
    /// arrive by injection instead of <c>FindObjectOfType</c>, and the scope's disposal is the one
    /// place a session end is guaranteed to run. <c>IStartable</c> plus an owned
    /// <see cref="CancellationTokenSource"/> rather than <c>IAsyncStartable</c>, whose return type
    /// depends on VContainer's UniTask-integration define.
    /// </para>
    /// <para>
    /// The sequence itself is <see cref="MainSessionFlow"/> (pure, tested); this class adapts the
    /// real stack to its endpoint seam. Input and presentation are <c>DotsWorldBridge</c>'s and
    /// start on their own once <c>NetworkClient.State</c> reaches <c>InWorld</c> and the bridge's
    /// prewarm completes. Reconnects are the client's policy; the bridge hooks <c>Reconnected</c>.
    /// </para>
    /// <para>
    /// <b>Login.</b> <see cref="LoginPolicy.ShouldAutoLogin"/> decides, once, at <see cref="Start"/>.
    /// Automatic (testlab, batchmode, the multi-client harness, an explicit <c>-autoLogin</c>):
    /// exactly the device-auth flow this driver has always run. Otherwise the driver pushes the
    /// Login screen, waits on <see cref="LoginGate"/>, and runs the same flow with an endpoint that
    /// returns the user id the screen already authenticated instead of authenticating the device
    /// again (an email login must not be overwritten by a device login). The flow's markers are
    /// unchanged either way. See <c>docs/UI-ARCHITECTURE.md</c> "Login screen".
    /// </para>
    /// <para>
    /// <b>Character.</b> After the Login screen, and only then, the flow's character step pushes
    /// the character picker and waits on <see cref="CharacterPickerGate"/> before the gateway token
    /// is minted (<see cref="ShowsCharacterPicker"/>). An explicit <c>-cuvara-character</c> /
    /// <c>CUVARA_CHARACTER</c> and the automatic login keep <see cref="CharacterSelection.Decide"/>
    /// and never show it. A Retry reuses the picked character. See <c>docs/UI-ARCHITECTURE.md</c>
    /// "Character picker".
    /// </para>
    /// </remarks>
    public sealed class MainSessionDriver : IStartable, ITickable, IDisposable
    {
        private const string DeviceIdPrefix = "mainscene";

        private readonly NetworkClient client;
        private readonly NakamaSessionService nakama;
        private readonly BackendSettings backend;
        private readonly PartyService party;
        private readonly CharacterService characters;
        private readonly CharacterSelectionState characterSelection;
        private readonly Func<MainSessionFlow.IEndpoint> endpointFactory;
        private readonly Func<SessionStatusView> statusViewFactory;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly int instanceId = Interlocked.Increment(ref instances);
        private static int instances;
        private SessionStatusView statusView;
        private bool disposed;
        private readonly IResourceService resources;
        private readonly LoginGate loginGate;
        private readonly Func<string> autoLoginReason;
        private readonly Func<CancellationToken, UniTask> showLogin;
        private readonly CharacterPickerGate pickerGate;
        private readonly Func<CancellationToken, UniTask> showPicker;
        private GameSessionClient economyLoadedFor;
        private LoginResult login;
        private bool pickerUnavailable;

        /// <summary>How long a screen (Login, character picker) may wait for the scene's UI layers before giving up.</summary>
        private const float ScreenHostTimeoutSeconds = 10f;

        /// <summary>Prefix of the driver's character picker log lines; not a harness marker.</summary>
        internal const string PickerLogPrefix = MainSessionFlow.Tag + " character picker: ";

        [VContainer.Inject]
        public MainSessionDriver(
            NetworkClient client,
            NakamaSessionService nakama,
            BackendSettings backend,
            PartyService party,
            CharacterService characters,
            CharacterSelectionState characterSelection,
            IResourceService resources,
            LoginGate loginGate,
            CharacterPickerGate pickerGate,
            IScreenNavigator navigator,
            EconomyUiHost uiHost)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            this.party = party ?? throw new ArgumentNullException(nameof(party));
            this.characters = characters ?? throw new ArgumentNullException(nameof(characters));
            this.characterSelection = characterSelection ?? throw new ArgumentNullException(nameof(characterSelection));
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.loginGate = loginGate ?? throw new ArgumentNullException(nameof(loginGate));
            this.pickerGate = pickerGate ?? throw new ArgumentNullException(nameof(pickerGate));
            if (navigator == null) throw new ArgumentNullException(nameof(navigator));
            if (uiHost == null) throw new ArgumentNullException(nameof(uiHost));
            this.endpointFactory = () => new Endpoint(
                this.client, this.nakama, this.party, this.characters, this.characterSelection,
                this.backend.Value.Character);
            this.autoLoginReason = () => AutoLoginReason(
                this.backend.Value, LoginPolicy.TestLabBuild, Application.isBatchMode);
            this.showLogin = ct => ShowScreenAsync<LoginViewModel>(navigator, uiHost, ct);
            this.showPicker = ct => ShowScreenAsync<CharacterPickerViewModel>(navigator, uiHost, ct);
        }

        /// <summary>
        /// Test seam: a driver over a caller-supplied endpoint and status view factory, with the real
        /// <see cref="NetworkClient"/>. Everything the driver does with the client (its events,
        /// its disconnect on dispose) is the production code. A null <paramref name="statusViewFactory"/>
        /// falls back to the real overlay, which is absent in a headless run; a factory returning
        /// null runs without any view (the status is still readable from <see cref="StatusModel"/>).
        /// </summary>
        internal MainSessionDriver(
            NetworkClient client,
            BackendSettings backend,
            Func<MainSessionFlow.IEndpoint> endpointFactory,
            Func<SessionStatusView> statusViewFactory)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            this.endpointFactory = endpointFactory ?? throw new ArgumentNullException(nameof(endpointFactory));
            this.statusViewFactory = statusViewFactory;
            this.autoLoginReason = () => "test seam";
        }

        /// <summary>
        /// Test seam for the login decision: the driver above plus the gate the screen completes,
        /// the automatic-login decision and the action that would push the Login screen.
        /// </summary>
        internal MainSessionDriver(
            NetworkClient client,
            BackendSettings backend,
            Func<MainSessionFlow.IEndpoint> endpointFactory,
            Func<SessionStatusView> statusViewFactory,
            LoginGate loginGate,
            Func<bool> autoLogin,
            Func<CancellationToken, UniTask> showLogin)
            : this(client, backend, endpointFactory, statusViewFactory)
        {
            this.loginGate = loginGate ?? throw new ArgumentNullException(nameof(loginGate));
            if (autoLogin == null) throw new ArgumentNullException(nameof(autoLogin));
            this.autoLoginReason = () => autoLogin() ? "test seam" : null;
            this.showLogin = showLogin ?? throw new ArgumentNullException(nameof(showLogin));
        }

        /// <summary>
        /// Test seam for the character picker: the login seam above plus the gate the picker
        /// completes, the action that would push the picker, and the selection state the choice is
        /// written to (with the real <see cref="NetworkClient.CharacterId"/>).
        /// </summary>
        internal MainSessionDriver(
            NetworkClient client,
            BackendSettings backend,
            Func<MainSessionFlow.IEndpoint> endpointFactory,
            Func<SessionStatusView> statusViewFactory,
            LoginGate loginGate,
            Func<bool> autoLogin,
            Func<CancellationToken, UniTask> showLogin,
            CharacterPickerGate pickerGate,
            Func<CancellationToken, UniTask> showPicker,
            CharacterSelectionState characterSelection)
            : this(client, backend, endpointFactory, statusViewFactory, loginGate, autoLogin, showLogin)
        {
            this.pickerGate = pickerGate ?? throw new ArgumentNullException(nameof(pickerGate));
            this.showPicker = showPicker ?? throw new ArgumentNullException(nameof(showPicker));
            this.characterSelection = characterSelection ?? throw new ArgumentNullException(nameof(characterSelection));
        }

        /// <summary>
        /// Whether the flow's character step shows the character picker: only after the Login
        /// screen authenticated (<paramref name="interactiveLogin"/>) and only when no character was
        /// requested explicitly (<c>-cuvara-character</c> / <c>CUVARA_CHARACTER</c>). The automatic
        /// login (testlab, batchmode, the harness, <c>-autoLogin</c>) and the flag path keep
        /// <see cref="CharacterSelection.Decide"/>.
        /// </summary>
        internal static bool ShowsCharacterPicker(bool interactiveLogin, string requestedCharacter) =>
            interactiveLogin && string.IsNullOrWhiteSpace(requestedCharacter);

        /// <summary>PlayerPrefs key of the last character an account played on this device.</summary>
        internal static string LastCharacterKey(string userId) => "character.last_used." + userId;

        /// <summary>
        /// Makes <paramref name="choice"/> the character this session plays: the same id in
        /// <see cref="CharacterSelectionState.CharacterId"/> (the token's <c>cid</c>) and
        /// <see cref="NetworkClient.CharacterId"/> (the enter-world <c>character_id</c>), and the
        /// account's last-used character on this device. The automatic selection and the picker
        /// both end here.
        /// </summary>
        internal static void ApplyCharacter(
            CharacterChoice choice, string userId, CharacterSelectionState selection, NetworkClient client)
        {
            if (selection == null) throw new ArgumentNullException(nameof(selection));
            if (client == null) throw new ArgumentNullException(nameof(client));

            // Both, always: the token's cid (minted by the auth provider from the selection)
            // and the enter-world character_id must name the same character, or the gateway
            // answers character_mismatch.
            var id = choice.IsDefault ? null : choice.Id;
            selection.CharacterId = id;
            client.CharacterId = id;

            if (!choice.IsDefault && !string.IsNullOrEmpty(userId))
            {
                PlayerPrefs.SetString(LastCharacterKey(userId), choice.Id);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Why <see cref="LoginPolicy.ShouldAutoLogin"/> chose the automatic login, or null when it
        /// chose the Login screen. The decision is the policy's; this only names the clause for the
        /// log line, in the policy's order.
        /// </summary>
        internal static string AutoLoginReason(in BackendCommandLine.Settings settings, bool testLabBuild, bool isBatchMode)
        {
            if (!LoginPolicy.ShouldAutoLogin(settings, testLabBuild, isBatchMode)) return null;
            if (settings.AutoLogin.HasValue) return "auto-login flag";
            if (testLabBuild) return "testlab build";
            if (isBatchMode) return "batchmode";
            if (!string.IsNullOrEmpty(settings.DeviceId)) return "explicit device id";
            return "policy";
        }

        /// <summary>The Login screen's choice; null on the automatic path and until the player chooses.</summary>
        public LoginResult Login => this.login;

        /// <summary>
        /// What the player is told about the connection; null until <see cref="Start"/>. Retry
        /// runs a fresh <see cref="MainSessionFlow"/> (replacing <see cref="Flow"/>).
        /// </summary>
        public SessionRecovery Recovery { get; private set; }

        /// <summary>
        /// The ViewModel of the session-status overlay; null until <see cref="Start"/>. Exists
        /// with or without a view, so the status is readable in a headless run.
        /// </summary>
        public SessionStatusViewModel StatusModel { get; private set; }

        /// <summary>The overlay over the gameplay panel's settings, or null when they are not in Resources.</summary>
        private static SessionStatusView CreateStatusView() =>
            SessionStatusView.TryCreate(GameplayPanelDriver.PanelSettingsResource);

        /// <summary>The sequence this driver ran; null until <see cref="Start"/>.</summary>
        public MainSessionFlow Flow { get; private set; }

        public void Start()
        {
            var settings = this.backend.Value;
            Debug.Log(
                $"{MainSessionFlow.Tag} backend gateway={settings.GatewayHost}:{settings.GatewayPort} " +
                $"nakama={settings.NakamaBaseUrl} map={settings.MapId} device={this.backend.DeviceId ?? "<machine>"}");

            // Probe, kept on purpose: a session that logs "Cancelled" straight after starting is
            // either a token cancelled before its first await or a cancel from somewhere else,
            // and this line plus the one in Dispose tell the two apart from a player log.
            Debug.Log(
                $"{MainSessionFlow.Tag} session driver #{this.instanceId} start: disposed={this.disposed} " +
                $"tokenCancelled={this.lifetime.IsCancellationRequested} clientState={this.client.State}");

            this.Recovery = new SessionRecovery(this.RunFlowAsync, SessionFailureMapper.Describe);
            this.StatusModel = new SessionStatusViewModel(this.Recovery, this.lifetime.Token);
            this.statusView = this.statusViewFactory != null ? this.statusViewFactory() : CreateStatusView();
            this.statusView?.Bind(this.StatusModel);

            this.client.Reconnected += this.OnReconnected;
            this.client.ReconnectFailed += this.OnReconnectFailed;
            this.client.ReconnectProgress += this.OnReconnectProgress;
            this.client.StateChanged += this.OnStateChanged;
            this.client.ConnectionStateChanged += this.OnConnectionStateChanged;

            this.RunAsync(this.lifetime.Token).Forget();
        }

        private async UniTaskVoid RunAsync(CancellationToken cancellationToken)
        {
            var reason = this.autoLoginReason();
            if (reason != null)
            {
                Debug.Log($"{MainSessionFlow.Tag} login: automatic ({reason})");
            }
            else if (!await this.WaitForLoginAsync(cancellationToken))
            {
                return;
            }

            var flow = await this.RunFlowAsync(cancellationToken);
            this.Recovery.FlowFinished(flow);
        }

        /// <summary>
        /// Pushes the Login screen and waits for its choice. False when the scope ended first. A
        /// screen that cannot open falls back to the automatic device login, loudly, rather than
        /// leaving the player in an empty scene.
        /// </summary>
        private async UniTask<bool> WaitForLoginAsync(CancellationToken cancellationToken)
        {
            Debug.Log($"{MainSessionFlow.Tag} login: waiting for the login screen");
            try
            {
                await this.showLogin(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"{MainSessionFlow.Tag} login: the login screen could not open ({exception.Message}); " +
                    "falling back to the automatic device login");
                Debug.Log($"{MainSessionFlow.Tag} login: automatic (login screen unavailable)");
                return true;
            }

            LoginResult result;
            try
            {
                result = await this.loginGate.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            this.login = result;
            Debug.Log($"{MainSessionFlow.Tag} login: {result.Method} chosen");
            return true;
        }

        /// <summary>
        /// Waits for the scene's UI layers (<see cref="EconomyUiHost.CanShowScreens"/>), then pushes
        /// <typeparamref name="TViewModel"/> (the Login screen, the character picker) on the scene's
        /// one navigator.
        /// </summary>
        private static async UniTask ShowScreenAsync<TViewModel>(
            IScreenNavigator navigator, EconomyUiHost host, CancellationToken cancellationToken)
            where TViewModel : class, IUIToolkitScreen
        {
            var deadline = Time.realtimeSinceStartup + ScreenHostTimeoutSeconds;
            while (!host.CanShowScreens)
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    throw new TimeoutException(
                        $"the scene's UI layers were not attached within {ScreenHostTimeoutSeconds:0} s " +
                        $"(Resources/{GameplayPanelDriver.PanelSettingsResource} missing?)");
                }

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            await navigator.PushAsync<TViewModel>();
        }

        /// <summary>
        /// The flow's character step on the interactive path (<see cref="ShowsCharacterPicker"/>):
        /// pushes the character picker, waits on <see cref="CharacterPickerGate"/> and applies the
        /// choice (<see cref="ApplyCharacter"/>). The gate is the held choice: a Retry finds it
        /// completed and reuses it without showing the picker again. A picker that cannot open
        /// falls back to <paramref name="inner"/>'s automatic selection, loudly, and later Retries
        /// stay on that path rather than wait for the UI layers again.
        /// </summary>
        private async Task<CharacterChoice> PickCharacterAsync(
            MainSessionFlow.IEndpoint inner, string userId, CancellationToken cancellationToken)
        {
            if (this.pickerUnavailable)
            {
                return await inner.SelectCharacterAsync(userId, cancellationToken);
            }

            var reused = this.pickerGate.IsCompleted;
            if (!reused)
            {
                Debug.Log(PickerLogPrefix + "waiting for the player");
                try
                {
                    await this.showPicker(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    this.pickerUnavailable = true;
                    Debug.LogError(
                        $"{PickerLogPrefix}could not open ({exception.Message}); " +
                        "falling back to the automatic character selection");
                    return await inner.SelectCharacterAsync(userId, cancellationToken);
                }
            }

            // Never Reset here: a completed gate is the choice a Retry reuses, and Reset leaves an
            // open gate alone, so no waiter is ever orphaned.
            var result = await this.pickerGate.WaitAsync(cancellationToken);
            var choice = new CharacterChoice(result.Id, result.Name, result.Created);
            var how = reused ? "reusing" : result.Created ? "created" : "picked";
            Debug.Log($"{PickerLogPrefix}{how} '{result.Name}' ({result.Id})");
            ApplyCharacter(choice, userId, this.characterSelection, this.client);
            return choice;
        }

        public void Tick()
        {
            // The player loop starts UnityWebRequests on the main thread. Never await economy
            // I/O in the join flow; either read may fail without delaying a playable session.
            if (this.disposed || this.resources == null || this.client.State != NetworkClientState.InWorld) return;
            var session = this.client.Session;
            if (session == null || ReferenceEquals(session, this.economyLoadedFor)) return;
            this.economyLoadedFor = session;
            this.RefreshEconomyAsync(this.resources.RefreshCatalogAsync, "catalog", this.lifetime.Token).Forget();
            this.RefreshEconomyAsync(this.resources.RefreshAccountBalancesAsync, "wallet", this.lifetime.Token).Forget();
        }

        private async UniTask RefreshEconomyAsync(
            Func<CancellationToken, UniTask> refresh, string name, CancellationToken ct)
        {
            try { await refresh(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception exception) { Debug.LogWarning($"[Economy] initial {name} load failed: {exception.Message}"); }
        }

        /// <summary>One attempt of the session sequence, on a flow of its own (a flow is single-shot).</summary>
        private async Task<MainSessionFlow> RunFlowAsync(CancellationToken cancellationToken)
        {
            var flow = new MainSessionFlow();
            this.Flow = flow;
            var endpoint = this.endpointFactory();
            var chosen = this.login;
            if (chosen != null)
            {
                // The screen authenticated already, and NakamaSessionService holds that session.
                // Authenticating the device here would replace an email login with a guest one.
                // The character step is the picker's unless a character was asked for explicitly.
                var picker = this.pickerGate != null && this.showPicker != null && this.characterSelection != null;
                var requested = this.backend.Value.Character;
                var pick = picker && ShowsCharacterPicker(interactiveLogin: true, requested)
                    ? this.PickCharacterAsync
                    : (Func<MainSessionFlow.IEndpoint, string, CancellationToken, Task<CharacterChoice>>)null;
                if (picker && pick == null)
                {
                    Debug.Log($"{PickerLogPrefix}skipped (character '{requested.Trim()}' requested explicitly)");
                }

                endpoint = new ScreenAuthenticatedEndpoint(endpoint, chosen.UserId, pick);
            }

            await flow.RunAsync(
                endpoint,
                this.backend.DeviceId,
                this.backend.Value.MapId,
                this.backend.Value.CreatesParty,
                this.backend.Value.PartyIdToJoin,
                this.backend.Value.DungeonContentId,
                Debug.Log,
                Debug.LogError,
                cancellationToken);

            // Once per failed attempt, here rather than where the overlay is fed, because both the
            // first run and every Retry end in this method. Names both ids; the overlay only says
            // to update.
            SessionFailureMapper.LogSglMismatch(flow.Error, Debug.LogError);
            return flow;
        }

        private void OnStateChanged(NetworkClientState state) => Debug.Log($"{MainSessionFlow.Tag} State -> {state}");

        /// <summary>
        /// The player-facing mapping of the client's states. Ended with reason "user" is our own
        /// Disconnect() and says nothing to the player; any other Ended is a close nothing will
        /// undo (a kick, a protocol mismatch, an exhausted reconnect). A close the client does
        /// reconnect from passes through Ended and into Reconnecting within one call chain, so
        /// no frame renders it.
        /// </summary>
        private void OnConnectionStateChanged(ConnectionStateChangedEvent change)
        {
            switch (change.Current)
            {
                case NetworkClientState.Ended when change.Reason != "user":
                    this.Recovery.Ended(change.Reason);
                    break;
                case NetworkClientState.Reconnecting:
                    this.Recovery.Reconnecting();
                    break;
                case NetworkClientState.InWorld:
                    this.Recovery.InWorld();
                    break;
            }
        }

        private void OnReconnected()
        {
            Debug.Log($"{MainSessionFlow.Tag} Reconnected as {this.client.UserId}");
            this.Recovery.InWorld();
        }

        /// <summary>
        /// Netcode retries a transient first-connect failure (up to the reconnect budget) while the
        /// state stays Authenticating, and reports each round here. <see cref="SessionRecovery"/>
        /// shows it only before the session first reached the world; a later round is a reconnect
        /// and <c>ConnectionStateChanged</c> already said so.
        /// </summary>
        private void OnReconnectProgress(ReconnectionProgress progress) =>
            this.Recovery.ConnectRetrying(progress.Attempt, progress.MaxAttempts);

        private void OnReconnectFailed(Exception exception)
        {
            Debug.LogWarning($"{MainSessionFlow.Tag} Reconnect gave up: {exception?.Message}");

            SessionFailureMapper.LogSglMismatch(exception, Debug.LogError);

            // After the Ended transition, so the cause shown is the exception's, not "reconnect exhausted".
            // Failed, not Ended(message): a refusal of this build is worded as "update" and offers no Retry.
            this.Recovery.Failed(exception);
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;

            // The stack trace is a development diagnostic (who disposed the scope); release players
            // log the same line without it.
            var phase = this.Flow?.CurrentPhase.ToString() ?? "not started";
            Debug.Log(Debug.isDebugBuild
                ? $"{MainSessionFlow.Tag} session driver #{this.instanceId} disposed (phase {phase}) at:\n" + Environment.StackTrace
                : $"{MainSessionFlow.Tag} session driver #{this.instanceId} disposed (phase {phase})");

            this.client.Reconnected -= this.OnReconnected;
            this.client.ReconnectFailed -= this.OnReconnectFailed;
            this.client.ReconnectProgress -= this.OnReconnectProgress;
            this.client.StateChanged -= this.OnStateChanged;
            this.client.ConnectionStateChanged -= this.OnConnectionStateChanged;
            this.StatusModel?.Dispose();

            this.lifetime.Cancel();
            this.lifetime.Dispose();

            // The scope owned the session; the root-scoped client outlives it and must not keep a
            // dead scene's connection open into the next one.
            this.client.Disconnect();

            // Last: nothing listens any more, and Disconnect() above cannot reach a destroyed view.
            this.statusView?.DestroySelf();
            this.statusView = null;
        }

        /// <summary>
        /// The flow's endpoint after the Login screen authenticated: device authentication returns
        /// the screen's user id (the session is already held), everything else is the inner endpoint.
        /// A Retry runs a fresh flow over the same held session. With a <c>pick</c> function the
        /// character step is the character picker's instead of the inner endpoint's automatic
        /// selection; the function receives the inner endpoint for its fallback.
        /// </summary>
        private sealed class ScreenAuthenticatedEndpoint : MainSessionFlow.IEndpoint
        {
            private readonly MainSessionFlow.IEndpoint inner;
            private readonly string userId;
            private readonly Func<MainSessionFlow.IEndpoint, string, CancellationToken, Task<CharacterChoice>> pick;

            public ScreenAuthenticatedEndpoint(
                MainSessionFlow.IEndpoint inner,
                string userId,
                Func<MainSessionFlow.IEndpoint, string, CancellationToken, Task<CharacterChoice>> pick)
            {
                this.inner = inner;
                this.userId = userId;
                this.pick = pick;
            }

            public string UserId => this.inner.UserId;

            public Task<string> AuthenticateDeviceAsync(string deviceId, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(this.userId);
            }

            public Task ConnectAsync(string mapId, CancellationToken cancellationToken) =>
                this.inner.ConnectAsync(mapId, cancellationToken);

            public Task<string> EnsurePartyAsync(bool create, string partyIdToJoin, CancellationToken cancellationToken) =>
                this.inner.EnsurePartyAsync(create, partyIdToJoin, cancellationToken);

            public Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken cancellationToken) =>
                this.pick != null
                    ? this.pick(this.inner, userId, cancellationToken)
                    : this.inner.SelectCharacterAsync(userId, cancellationToken);

            public Task ConnectToDungeonAsync(string contentId, string partyId, CancellationToken cancellationToken) =>
                this.inner.ConnectToDungeonAsync(contentId, partyId, cancellationToken);
        }

        /// <summary>Adapts the Nakama service and the netcode client to the flow's seam.</summary>
        private sealed class Endpoint : MainSessionFlow.IEndpoint
        {
            private readonly NetworkClient client;
            private readonly NakamaSessionService nakama;
            private readonly PartyService party;
            private readonly CharacterService characters;
            private readonly CharacterSelectionState selection;
            private readonly string requestedCharacter;

            public Endpoint(
                NetworkClient client,
                NakamaSessionService nakama,
                PartyService party,
                CharacterService characters,
                CharacterSelectionState selection,
                string requestedCharacter)
            {
                this.client = client;
                this.nakama = nakama;
                this.party = party;
                this.characters = characters;
                this.selection = selection;
                this.requestedCharacter = requestedCharacter;
            }

            public async Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken cancellationToken)
            {
                CharacterRoster roster;
                try
                {
                    roster = await this.characters.ListAsync(cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException) &&
                                                  string.IsNullOrEmpty(this.requestedCharacter))
                {
                    // Rollout tolerance, not a silent fallback: a Nakama predating ADR-31 has no
                    // roster RPCs, and the account's default character (no cid) is exactly what
                    // such a backend serves. Said out loud; an explicit -cuvara-character still
                    // fails, because then the caller asked for something specific.
                    Debug.LogWarning(
                        $"{MainSessionFlow.Tag} character roster unavailable ({exception.Message}); " +
                        "playing the account's default character.");
                    this.Apply(CharacterChoice.Default, userId);
                    return CharacterChoice.Default;
                }

                var entries = new List<CharacterEntry>(roster.Characters.Count);
                foreach (var character in roster.Characters)
                {
                    entries.Add(new CharacterEntry(character.Id, character.Name, character.Slot));
                }

                var lastUsed = PlayerPrefs.GetString(LastCharacterKey(userId), string.Empty);
                var decision = CharacterSelection.Decide(entries, this.requestedCharacter, lastUsed, userId);

                CharacterChoice choice;
                if (decision.Create)
                {
                    var created = await this.characters.CreateAsync(decision.Name, -1, cancellationToken);
                    choice = new CharacterChoice(created.Id, created.Name, created: true);
                }
                else
                {
                    choice = new CharacterChoice(decision.Id, decision.Name, created: false);
                }

                Debug.Log(
                    $"{MainSessionFlow.Tag} character roster: {entries.Count}/{roster.MaxSlots} " +
                    $"-> {(decision.Create ? "create" : "use")} '{choice.Name}' ({decision.Reason})");
                this.Apply(choice, userId);
                return choice;
            }

            private void Apply(CharacterChoice choice, string userId) =>
                ApplyCharacter(choice, userId, this.selection, this.client);

            public string UserId => this.client.UserId;

            public async Task<string> AuthenticateDeviceAsync(string deviceId, CancellationToken cancellationToken)
            {
                // Explicit device auth first, so the IAuthProvider the client resolves finds a
                // valid session for THIS device and only mints the gateway token.
                var session = await this.nakama.AuthenticateDeviceAsync(deviceId, cancellationToken);
                return session.UserId;
            }

            public async Task ConnectAsync(string mapId, CancellationToken cancellationToken)
            {
                // The provider overload: the registered NakamaAuthProvider turns the session into
                // a gateway JWT, and the client keeps the provider for its own reconnects.
                await this.client.ConnectAsync(mapId, cancellationToken);
            }

            public async Task<string> EnsurePartyAsync(
                bool create, string partyIdToJoin, CancellationToken cancellationToken)
            {
                var info = create
                    ? await this.party.CreateAsync(cancellationToken)
                    : await this.party.JoinAsync(partyIdToJoin, cancellationToken);
                return info.PartyId;
            }

            public async Task ConnectToDungeonAsync(
                string contentId, string partyId, CancellationToken cancellationToken)
            {
                // Same provider overload as ConnectAsync above, for the same reason: the client
                // keeps the provider so its own reconnects re-authenticate -- and a dungeon
                // reconnect must re-enter the SAME instance, which it does because the client
                // remembers the party id alongside the map.
                await this.client.ConnectToDungeonAsync(contentId, partyId, cancellationToken);
            }
        }
    }

    /// <summary>
    /// The Login screen's <see cref="ILoginService"/> over <see cref="NakamaSessionService"/>:
    /// guest = device authentication with this process's device id, email = sign-in to an
    /// existing account only (<c>create: false</c>). The service keeps the session, which the
    /// session driver then uses for the gateway hop.
    /// </summary>
    public sealed class NakamaLoginService : ILoginService
    {
        private readonly NakamaSessionService nakama;
        private readonly BackendSettings backend;

        public NakamaLoginService(NakamaSessionService nakama, BackendSettings backend)
        {
            this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        public async Task<string> AuthenticateGuestAsync(CancellationToken cancellationToken)
        {
            var session = await this.nakama.AuthenticateDeviceAsync(this.backend.DeviceId, cancellationToken);
            return session.UserId;
        }

        public async Task<string> AuthenticateEmailAsync(string email, string password, CancellationToken cancellationToken)
        {
            var session = await this.nakama.AuthenticateEmailAsync(email, password, create: false, ct: cancellationToken);
            return session.UserId;
        }
    }
}
