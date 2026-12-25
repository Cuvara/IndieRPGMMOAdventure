namespace Tests.Editor.Login
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Codec;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Session;
    using Scripts.UI.Login;
    using UnityEngine;
    using UnityEngine.TestTools;
    using VContainer;
    using static Tests.Editor.ScriptedNetcode;
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
    using Cuvara.DOTS.Views;
    using Scripts.DI.Dots;
    using Unity.Entities;
#endif

    /// <summary>
    /// <see cref="MainSessionDriver"/>'s login decision over the real <see cref="NetworkClient"/>
    /// and a scripted backend: the gated path waits for <see cref="LoginGate"/> before any
    /// authentication or gateway hop and never replaces the screen's login with a device login;
    /// the automatic path is the flow the driver always ran. Plus the composition the Login screen
    /// needs from <see cref="MainSceneInstaller"/>.
    /// </summary>
    public sealed class LoginDriverTests
    {
        private const string DeviceUser = "device-user";

        /// <summary>The flow's endpoint, counting device authentications; connects go to the real client.</summary>
        private sealed class CountingEndpoint : MainSessionFlow.IEndpoint
        {
            private readonly NetworkClient client;

            public int DeviceAuths;
            public int Connects;

            public CountingEndpoint(NetworkClient client) => this.client = client;

            public string UserId => this.client.UserId;

            public Task<string> AuthenticateDeviceAsync(string deviceId, CancellationToken ct)
            {
                this.DeviceAuths++;
                return Task.FromResult(DeviceUser);
            }

            public async Task ConnectAsync(string mapId, CancellationToken ct)
            {
                this.Connects++;
                await this.client.ConnectAsync(mapId, ct);
            }

            public Task<string> EnsurePartyAsync(bool create, string partyIdToJoin, CancellationToken ct) =>
                Task.FromResult(string.Empty);

            public Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken ct) =>
                Task.FromResult(CharacterChoice.Default);

            public Task ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct) =>
                Task.CompletedTask;
        }

        private sealed class FakeView : ISessionStatusView
        {
            public readonly List<SessionStatus> Shown = new List<SessionStatus>();

            public event Action RetryClicked;

            public SessionStatus Last => this.Shown.Count == 0 ? null : this.Shown[this.Shown.Count - 1];

            public void Show(SessionStatus status) => this.Shown.Add(status);

            public void Click() => this.RetryClicked?.Invoke();
        }

        private sealed class Rig
        {
            public ScriptedFactory Factory;
            public NetworkClient Client;
            public CountingEndpoint Endpoint;
            public FakeView View = new FakeView();
            public LoginGate Gate = new LoginGate();
            public MainSessionDriver Driver;
            public RecordingLog Log = new RecordingLog();
            public int ScreenPushes;

            public static Rig Create(ScriptedFactory factory, bool autoLogin)
            {
                var rig = new Rig { Factory = factory };
                rig.Client = new NetworkClient(
                    FastSettings(), factory, new JsonWireCodec(), rig.Log, new StubAuth());
                rig.Endpoint = new CountingEndpoint(rig.Client);
                var backend = new BackendSettings
                {
                    Value = new BackendCommandLine.Settings { MapId = "map_01", GatewayHost = "gw", GatewayPort = 1 },
                };
                rig.Driver = new MainSessionDriver(
                    rig.Client, backend, () => rig.Endpoint, rig.View, rig.Gate,
                    () => autoLogin,
                    _ =>
                    {
                        rig.ScreenPushes++;
                        return UniTask.CompletedTask;
                    });
                return rig;
            }
        }

        private static ScriptedFactory OneLogin() =>
            new ScriptedFactory().Then(GatewayOk()).Then(GameServerJoinOk());

        private static IEnumerator Until(Func<bool> condition, Func<string> describe)
        {
            for (var deadline = Deadline(); !condition() && DateTime.UtcNow < deadline;) yield return null;
            Assert.That(condition(), Is.True, describe());
        }

        // ── the gated path ───────────────────────────────────────────────

        [UnityTest]
        public IEnumerator GatedDriver_ShowsTheScreen_AndDoesNotAuthenticateBeforeTheGateCompletes()
        {
            LogAssert.Expect(LogType.Log, "[DOTSNet] login: waiting for the login screen");
            var rig = Rig.Create(OneLogin(), autoLogin: false);
            rig.Driver.Start();

            for (var frame = 0; frame < 10; frame++) yield return null;

            Assert.That(rig.ScreenPushes, Is.EqualTo(1), "the Login screen is pushed once");
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(0), "no authentication before the choice");
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(0), "no gateway hop before the choice");
            Assert.That(rig.Factory.Created, Is.Empty, "no transport was opened");
            Assert.That(rig.Driver.Flow, Is.Null, "the session flow has not started");
            Assert.That(rig.Driver.Login, Is.Null);

            rig.Driver.Dispose();
            Assert.That(rig.Gate.IsCompleted, Is.False, "disposing ends the wait, not the gate");
        }

        [UnityTest]
        public IEnumerator EmailChoice_SkipsTheDeviceAuth_AndReachesInWorldAsTheScreensUser()
        {
            LogAssert.Expect(LogType.Log, "[DOTSNet] login: Email chosen");
            var rig = Rig.Create(OneLogin(), autoLogin: false);
            rig.Driver.Start();
            yield return null;

            Assert.That(rig.Gate.TryComplete(new LoginResult(LoginMethod.Email, "email-user")), Is.True);

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(0), "an email login must not be overwritten by a device login");
            Assert.That(rig.Driver.Flow.UserId, Is.EqualTo("email-user"), "Auth OK names the screen's user");
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(1));
            Assert.That(rig.Driver.Login.Method, Is.EqualTo(LoginMethod.Email));

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator GuestChoice_RetryAfterAKick_ReusesTheScreensSession()
        {
            LogAssert.Expect(LogType.Log, "[DOTSNet] login: Guest chosen");
            var rig = Rig.Create(OneLogin().Then(GatewayOk()).Then(GameServerJoinOk()), autoLogin: false);
            rig.Driver.Start();
            yield return null;
            rig.Gate.TryComplete(new LoginResult(LoginMethod.Guest, "guest-user"));

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            rig.Factory.Created[1].Deliver(Kick("duplicate_login"));
            yield return Until(() => rig.Client.State == NetworkClientState.Ended, () => rig.Log.ToString());
            Assert.That(rig.View.Last.CanRetry, Is.True);

            var firstFlow = rig.Driver.Flow;
            rig.View.Click();

            yield return Until(
                () => rig.Client.State == NetworkClientState.InWorld && !rig.View.Last.IsVisible,
                () => rig.View.Last + "\n" + rig.Log);
            Assert.That(rig.Driver.Flow, Is.Not.SameAs(firstFlow), "retry runs a fresh MainSessionFlow");
            Assert.That(rig.Driver.Flow.UserId, Is.EqualTo("guest-user"));
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(0), "the retry reuses the screen's session");
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(2));
            Assert.That(rig.ScreenPushes, Is.EqualTo(1), "a retry does not show the Login screen again");

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator AScreenThatCannotOpen_FallsBackToTheAutomaticDeviceLogin()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("login screen could not open"));
            var rig = Rig.Create(OneLogin(), autoLogin: false);
            var backend = new BackendSettings
            {
                Value = new BackendCommandLine.Settings { MapId = "map_01", GatewayHost = "gw", GatewayPort = 1 },
            };
            rig.Driver = new MainSessionDriver(
                rig.Client, backend, () => rig.Endpoint, rig.View, rig.Gate,
                () => false,
                _ => throw new TimeoutException("no layers"));
            rig.Driver.Start();

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(1));
            Assert.That(rig.Driver.Flow.UserId, Is.EqualTo(DeviceUser));

            rig.Driver.Dispose();
        }

        // ── the automatic path ───────────────────────────────────────────

        [UnityTest]
        public IEnumerator AutomaticPath_AuthenticatesTheDevice_AndNeverShowsTheScreen()
        {
            LogAssert.Expect(LogType.Log, "[DOTSNet] login: automatic (test seam)");
            var rig = Rig.Create(OneLogin(), autoLogin: true);
            rig.Driver.Start();

            Assert.That(rig.Driver.Flow, Is.Not.Null, "the flow starts inside Start, as it always did");
            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.ScreenPushes, Is.EqualTo(0));
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(1));
            Assert.That(rig.Driver.Flow.UserId, Is.EqualTo(DeviceUser));
            Assert.That(rig.Driver.Login, Is.Null);
            Assert.That(rig.Gate.IsCompleted, Is.False);

            rig.Driver.Dispose();
        }

        [Test]
        public void AutoLoginReason_NamesThePolicyClause_AndIsNullWhenTheScreenIsShown()
        {
            var plain = new BackendCommandLine.Settings();
            Assert.That(MainSessionDriver.AutoLoginReason(plain, false, false), Is.Null, "an ordinary player shows the screen");
            Assert.That(MainSessionDriver.AutoLoginReason(plain, true, false), Is.EqualTo("testlab build"));
            Assert.That(MainSessionDriver.AutoLoginReason(plain, false, true), Is.EqualTo("batchmode"));
            Assert.That(
                MainSessionDriver.AutoLoginReason(new BackendCommandLine.Settings { DeviceId = "mc-1" }, false, false),
                Is.EqualTo("explicit device id"));
            Assert.That(
                MainSessionDriver.AutoLoginReason(new BackendCommandLine.Settings { AutoLogin = true }, false, false),
                Is.EqualTo("auto-login flag"));
            Assert.That(
                MainSessionDriver.AutoLoginReason(new BackendCommandLine.Settings { AutoLogin = false }, true, true),
                Is.Null, "an explicit false shows the screen even in a testlab batchmode run");
        }

        // ── composition ──────────────────────────────────────────────────

        [Test]
        public void MainSceneInstaller_ResolvesTheLoginScreen_InAScreenScope()
        {
            var settings = BackendCommandLine.Resolve(
                Array.Empty<string>(), _ => null, "127.0.0.1", 8000, "map_01", "http://127.0.0.1:9101/status");
            var args = new RootInstallerArgs
            {
                Backend = new BackendSettings { Value = settings },
                NakamaPinnedCertificate = new byte[] { 1, 2, 3 },
            };
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            var world = new World("LoginDriverTests");
            var library = ScriptableObject.CreateInstance<DotsViewLibraryAsset>();
            args.World = world;
            args.Library = library;
            args.Loader = new Tests.Editor.FakeViewPrefabLoader();
#endif
            var builder = new ContainerBuilder();
            ClientRootInstaller.Install(builder, args);
            var root = builder.Build();
            var scene = root.CreateScope(MainSceneInstaller.Install);
            try
            {
                Assert.That(scene.Resolve<ILoginService>(), Is.InstanceOf<NakamaLoginService>());
                Assert.That(scene.Resolve<IEnumerable<VContainer.Unity.IStartable>>(), Is.Not.Empty,
                    "the session driver resolves with its new dependencies");

                using (var screen = scene.CreateScope())
                {
                    Assert.That(screen.Resolve<LoginViewModel>(), Is.Not.Null);
                    Assert.That(screen.Resolve<LoginGate>(), Is.SameAs(scene.Resolve<LoginGate>()),
                        "the screen completes the gate the session driver waits on");
                }

                var registration = scene.Resolve<ScreenRegistry>().Get(typeof(LoginViewModel));
                Assert.That(registration.ViewType, Is.EqualTo(typeof(LoginView)));
                Assert.That(registration.AssetKey, Is.EqualTo(LoginView.AssetKey));
                Assert.That(registration.Options, Is.EqualTo(ScreenOptions.None), "a full screen, not a modal");

                var describe = scene.Resolve<Func<Exception, string>>();
                Assert.That(describe(new InvalidOperationException("Invalid credentials.")), Is.EqualTo("Invalid credentials."));
                Assert.That(describe(new Exception(string.Empty)), Is.EqualTo("Sign-in failed."));
            }
            finally
            {
                scene.Dispose();
                root.Dispose();
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
                if (world.IsCreated)
                {
                    DotsViewBootstrap.Uninstall(world);
                    world.Dispose();
                }

                UnityEngine.Object.DestroyImmediate(library);
#endif
            }
        }
    }
}
