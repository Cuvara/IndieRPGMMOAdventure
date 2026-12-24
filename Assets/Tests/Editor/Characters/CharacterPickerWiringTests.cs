namespace Tests.Editor.Characters
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Codec;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Nakama.Characters;
    using Scripts.Session;
    using Scripts.UI.Characters;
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
    /// The character picker in MainScene's session (<see cref="MainSessionDriver"/> over the real
    /// <see cref="NetworkClient"/> and a scripted backend): the interactive path waits on
    /// <see cref="CharacterPickerGate"/> before the gateway hop and writes the picked id to both the
    /// selection state and the client; the flag path and the automatic path keep
    /// <see cref="CharacterSelection.Decide"/> and never push the picker; a Retry reuses the choice.
    /// Plus the composition the picker needs from <see cref="MainSceneInstaller"/> and the roster
    /// adapter's error wording.
    /// </summary>
    public sealed class CharacterPickerWiringTests
    {
        private const string ScreenUser = "picker-wiring-user";
        private const string DeviceUser = "picker-wiring-device";

        /// <summary>Counts the automatic character selection and the gateway hops; connects go to the real client.</summary>
        private sealed class CountingEndpoint : MainSessionFlow.IEndpoint
        {
            private readonly NetworkClient client;

            public int Selects;
            public int Connects;
            public int DeviceAuths;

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

            public Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken ct)
            {
                this.Selects++;
                return Task.FromResult(CharacterChoice.Default);
            }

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
            public LoginGate LoginGate = new LoginGate();
            public CharacterPickerGate PickerGate = new CharacterPickerGate();
            public CharacterSelectionState Selection = new CharacterSelectionState();
            public MainSessionDriver Driver;
            public RecordingLog Log = new RecordingLog();
            public int LoginPushes;
            public int PickerPushes;

            /// <param name="requestedCharacter">The <c>-cuvara-character</c> value; null for none.</param>
            /// <param name="showPicker">Replaces the counting push; null keeps it.</param>
            public static Rig Create(
                ScriptedFactory factory, bool autoLogin, string requestedCharacter = null,
                Func<CancellationToken, UniTask> showPicker = null)
            {
                var rig = new Rig { Factory = factory };
                rig.Client = new NetworkClient(
                    FastSettings(), factory, new JsonWireCodec(), rig.Log, new StubAuth());
                rig.Endpoint = new CountingEndpoint(rig.Client);
                var backend = new BackendSettings
                {
                    Value = new BackendCommandLine.Settings
                    {
                        MapId = "map_01", GatewayHost = "gw", GatewayPort = 1, Character = requestedCharacter,
                    },
                };
                rig.Driver = new MainSessionDriver(
                    rig.Client, backend, () => rig.Endpoint, rig.View, rig.LoginGate,
                    () => autoLogin,
                    _ =>
                    {
                        rig.LoginPushes++;
                        return UniTask.CompletedTask;
                    },
                    rig.PickerGate,
                    showPicker ?? (_ =>
                    {
                        rig.PickerPushes++;
                        return UniTask.CompletedTask;
                    }),
                    rig.Selection);
                return rig;
            }

            public void SignIn() =>
                Assert.That(this.LoginGate.TryComplete(new LoginResult(LoginMethod.Guest, ScreenUser)), Is.True);
        }

        private static ScriptedFactory OneLogin() =>
            new ScriptedFactory().Then(GatewayOk()).Then(GameServerJoinOk());

        private static IEnumerator Until(Func<bool> condition, Func<string> describe)
        {
            for (var deadline = Deadline(); !condition() && DateTime.UtcNow < deadline;) yield return null;
            Assert.That(condition(), Is.True, describe());
        }

        [SetUp]
        [TearDown]
        public void ClearLastUsed()
        {
            PlayerPrefs.DeleteKey(MainSessionDriver.LastCharacterKey(ScreenUser));
            PlayerPrefs.DeleteKey(MainSessionDriver.LastCharacterKey(DeviceUser));
        }

        // ── the decision ─────────────────────────────────────────────────

        [Test]
        public void ShowsCharacterPicker_OnlyAfterTheLoginScreen_AndOnlyWithoutAnExplicitCharacter()
        {
            Assert.That(MainSessionDriver.ShowsCharacterPicker(true, null), Is.True);
            Assert.That(MainSessionDriver.ShowsCharacterPicker(true, string.Empty), Is.True);
            Assert.That(MainSessionDriver.ShowsCharacterPicker(true, "   "), Is.True, "a blank flag requests nothing");
            Assert.That(MainSessionDriver.ShowsCharacterPicker(true, "Scout1"), Is.False, "the flag path keeps Decide");
            Assert.That(MainSessionDriver.ShowsCharacterPicker(false, null), Is.False, "the automatic path keeps Decide");
            Assert.That(MainSessionDriver.ShowsCharacterPicker(false, "Scout1"), Is.False);
        }

        // ── the interactive path ─────────────────────────────────────────

        [UnityTest]
        public IEnumerator InteractivePath_WaitsOnThePicker_BeforeTheGatewayHop_AndSetsBothIds()
        {
            LogAssert.Expect(LogType.Log, MainSessionDriver.PickerLogPrefix + "waiting for the player");
            LogAssert.Expect(LogType.Log, MainSessionDriver.PickerLogPrefix + "picked 'Scout' (cid-1)");
            var rig = Rig.Create(OneLogin(), autoLogin: false);
            rig.Driver.Start();
            yield return null;
            rig.SignIn();

            yield return Until(
                () => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.SelectingCharacter && rig.PickerPushes == 1,
                () => "phase " + rig.Driver.Flow?.CurrentPhase + ", picker pushes " + rig.PickerPushes);
            for (var frame = 0; frame < 5; frame++) yield return null;

            Assert.That(rig.PickerPushes, Is.EqualTo(1), "the picker is pushed once");
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(0), "no gateway token before the choice");
            Assert.That(rig.Factory.Created, Is.Empty, "no transport was opened");
            Assert.That(rig.Endpoint.Selects, Is.EqualTo(0), "the automatic selection does not run");
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(0), "the screen's login is kept");

            Assert.That(rig.PickerGate.TryComplete(new CharacterPickResult("cid-1", "Scout", created: false)), Is.True);

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.Selection.CharacterId, Is.EqualTo("cid-1"), "the token's cid");
            Assert.That(rig.Client.CharacterId, Is.EqualTo("cid-1"), "the enter-world character_id names the same character");
            Assert.That(rig.Driver.Flow.Character.Id, Is.EqualTo("cid-1"));
            Assert.That(rig.Driver.Flow.Character.Created, Is.False);
            Assert.That(rig.Driver.Flow.UserId, Is.EqualTo(ScreenUser));
            Assert.That(PlayerPrefs.GetString(MainSessionDriver.LastCharacterKey(ScreenUser), string.Empty), Is.EqualTo("cid-1"),
                "the picked character becomes the account's last used one on this device");
            Assert.That(rig.Endpoint.Selects, Is.EqualTo(0));
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(1));

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator InteractivePath_ACreatedCharacter_IsFlaggedCreated()
        {
            var rig = Rig.Create(OneLogin(), autoLogin: false);
            rig.Driver.Start();
            yield return null;
            rig.SignIn();
            yield return Until(() => rig.PickerPushes == 1, () => "the picker was never pushed");

            LogAssert.Expect(LogType.Log, MainSessionDriver.PickerLogPrefix + "created 'Nova' (cid-9)");
            rig.PickerGate.TryComplete(new CharacterPickResult("cid-9", "Nova", created: true));

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.Driver.Flow.Character.Created, Is.True);
            Assert.That(rig.Selection.CharacterId, Is.EqualTo("cid-9"));
            Assert.That(rig.Client.CharacterId, Is.EqualTo("cid-9"));

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator Retry_ReusesThePickedCharacter_WithoutShowingThePickerAgain()
        {
            var rig = Rig.Create(OneLogin().Then(GatewayOk()).Then(GameServerJoinOk()), autoLogin: false);
            rig.Driver.Start();
            yield return null;
            rig.SignIn();
            yield return Until(() => rig.PickerPushes == 1, () => "the picker was never pushed");
            rig.PickerGate.TryComplete(new CharacterPickResult("cid-1", "Scout", created: true));

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            rig.Factory.Created[1].Deliver(Kick("duplicate_login"));
            yield return Until(() => rig.Client.State == NetworkClientState.Ended, () => rig.Log.ToString());
            Assert.That(rig.View.Last.CanRetry, Is.True);

            LogAssert.Expect(LogType.Log, MainSessionDriver.PickerLogPrefix + "reusing 'Scout' (cid-1)");
            var firstFlow = rig.Driver.Flow;
            rig.View.Click();

            yield return Until(
                () => rig.Client.State == NetworkClientState.InWorld && !rig.View.Last.IsVisible,
                () => rig.View.Last + "\n" + rig.Log);
            Assert.That(rig.Driver.Flow, Is.Not.SameAs(firstFlow), "retry runs a fresh MainSessionFlow");
            Assert.That(rig.PickerPushes, Is.EqualTo(1), "a retry does not show the picker again");
            Assert.That(rig.LoginPushes, Is.EqualTo(1), "nor the Login screen");
            Assert.That(rig.Driver.Flow.Character.Id, Is.EqualTo("cid-1"));
            Assert.That(rig.Selection.CharacterId, Is.EqualTo("cid-1"));
            Assert.That(rig.Client.CharacterId, Is.EqualTo("cid-1"));
            Assert.That(rig.Endpoint.Selects, Is.EqualTo(0));
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(2));

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator APickerThatCannotOpen_FallsBackToTheAutomaticSelection()
        {
            LogAssert.Expect(LogType.Error, new Regex(Regex.Escape(MainSessionDriver.PickerLogPrefix) + "could not open \\(no layers\\)"));
            var rig = Rig.Create(OneLogin(), autoLogin: false, showPicker: _ => throw new TimeoutException("no layers"));
            rig.Driver.Start();
            yield return null;
            rig.SignIn();

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.Endpoint.Selects, Is.EqualTo(1), "CharacterSelection.Decide's path ran instead");
            Assert.That(rig.PickerGate.IsCompleted, Is.False);
            Assert.That(rig.Driver.Flow.UserId, Is.EqualTo(ScreenUser), "the screen's login is kept");

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator Dispose_WhileThePickerWaits_CancelsTheFlow_AndLeavesTheGateOpen()
        {
            var rig = Rig.Create(OneLogin(), autoLogin: false);
            rig.Driver.Start();
            yield return null;
            rig.SignIn();
            yield return Until(() => rig.PickerPushes == 1, () => "the picker was never pushed");

            rig.Driver.Dispose();

            yield return Until(
                () => rig.Driver.Flow.CurrentPhase == MainSessionFlow.Phase.Cancelled,
                () => "the flow ended as " + rig.Driver.Flow.CurrentPhase);
            Assert.That(rig.PickerGate.IsCompleted, Is.False, "disposing ends the wait, not the gate");
            Assert.That(rig.Endpoint.Connects, Is.EqualTo(0));
            Assert.That(rig.Selection.CharacterId, Is.Null);
        }

        // ── the paths that skip it ───────────────────────────────────────

        [UnityTest]
        public IEnumerator FlagPath_KeepsTheAutomaticSelection_AndNeverPushesThePicker()
        {
            LogAssert.Expect(LogType.Log, MainSessionDriver.PickerLogPrefix + "skipped (character 'Scout1' requested explicitly)");
            var rig = Rig.Create(OneLogin(), autoLogin: false, requestedCharacter: " Scout1 ");
            rig.Driver.Start();
            yield return null;
            rig.SignIn();

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.PickerPushes, Is.EqualTo(0));
            Assert.That(rig.Endpoint.Selects, Is.EqualTo(1), "CharacterSelection.Decide's path ran");
            Assert.That(rig.PickerGate.IsCompleted, Is.False);

            rig.Driver.Dispose();
        }

        [UnityTest]
        public IEnumerator AutomaticPath_KeepsTheAutomaticSelection_AndNeverPushesThePicker()
        {
            var rig = Rig.Create(OneLogin(), autoLogin: true);
            rig.Driver.Start();

            yield return Until(() => rig.Driver.Flow?.CurrentPhase == MainSessionFlow.Phase.InWorld, () => rig.Log.ToString());
            Assert.That(rig.LoginPushes, Is.EqualTo(0));
            Assert.That(rig.PickerPushes, Is.EqualTo(0));
            Assert.That(rig.Endpoint.Selects, Is.EqualTo(1), "CharacterSelection.Decide's path ran");
            Assert.That(rig.Endpoint.DeviceAuths, Is.EqualTo(1));
            Assert.That(rig.PickerGate.IsCompleted, Is.False);

            rig.Driver.Dispose();
        }

        // ── composition ──────────────────────────────────────────────────

        [Test]
        public void MainSceneInstaller_ResolvesThePicker_InAScreenScope()
        {
            var settings = BackendCommandLine.Resolve(
                Array.Empty<string>(), _ => null, "127.0.0.1", 8000, "map_01", "http://127.0.0.1:9101/status");
            var args = new RootInstallerArgs
            {
                Backend = new BackendSettings { Value = settings },
                NakamaPinnedCertificate = new byte[] { 1, 2, 3 },
            };
#if CUVARA_DOTS && CUVARA_DOTS_VCONTAINER
            var world = new World("CharacterPickerWiringTests");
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
                Assert.That(scene.Resolve<ICharacterRosterService>(), Is.InstanceOf<MainSceneInstaller.NakamaCharacterRosterService>());
                Assert.That(scene.Resolve<CharacterPickerGate>(), Is.SameAs(scene.Resolve<CharacterPickerGate>()), "one gate per scene");
                Assert.That(scene.Resolve<IEnumerable<VContainer.Unity.IStartable>>(), Is.Not.Empty,
                    "the session driver resolves with the picker gate");

                using (var screen = scene.CreateScope())
                {
                    Assert.That(screen.Resolve<CharacterPickerViewModel>(), Is.Not.Null);
                    Assert.That(screen.Resolve<CharacterPickerGate>(), Is.SameAs(scene.Resolve<CharacterPickerGate>()),
                        "the picker completes the gate the session driver waits on");
                }

                var registration = scene.Resolve<ScreenRegistry>().Get(typeof(CharacterPickerViewModel));
                Assert.That(registration.ViewType, Is.EqualTo(typeof(CharacterPickerView)));
                Assert.That(registration.AssetKey, Is.EqualTo(CharacterPickerView.AssetKey));
                Assert.That(registration.Options, Is.EqualTo(ScreenOptions.None), "a full screen, not a modal");

                // The ViewModel's describe function passes the adapter's wording through.
                var describe = scene.Resolve<Func<Exception, string>>();
                var refusal = new CharacterException(
                    MainSceneInstaller.DescribeRosterFailure(new CharacterException("Nakama RPC 'character_create' was refused: character roster is full")));
                Assert.That(describe(refusal), Is.EqualTo(refusal.Message));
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

        // ── the roster adapter's wording ─────────────────────────────────

        [TestCase("Nakama RPC 'character_create' was refused: invalid character name", "That name is not allowed. Use 3-16 letters, digits or '_'.")]
        [TestCase("Nakama RPC 'character_create' was refused: character roster is full", "Your roster is full. Delete a character to make room.")]
        [TestCase("Nakama RPC 'character_delete' was refused: character not found", "That character no longer exists. Reload the list.")]
        [TestCase("Nakama RPC 'character_list' was refused: rate limited", "Too many requests. Wait a moment and try again.")]
        [TestCase("Nakama RPC 'character_create' was refused: roster is being modified concurrently, retry", "Your roster changed elsewhere. Try again.")]
        [TestCase("Nakama RPC 'character_create' was refused: character slot is taken", "The server refused: character slot is taken")]
        [TestCase("Nakama RPC 'character_list' returned a payload that is not JSON: <html>", "The server sent an unexpected answer. Try again.")]
        public void DescribeRosterFailure_WordsTheServersRefusals(string message, string expected)
        {
            Assert.That(MainSceneInstaller.DescribeRosterFailure(new CharacterException(message)), Is.EqualTo(expected));
        }

        [Test]
        public void DescribeRosterFailure_WordsATransportFailure_AndKeepsAnyOtherMessage()
        {
            Assert.That(
                MainSceneInstaller.DescribeRosterFailure(new InvalidOperationException("no Nakama session; authenticate before calling 'character_list'.")),
                Is.EqualTo("Could not reach the server. Check your connection and try again."));
            Assert.That(
                MainSceneInstaller.DescribeRosterFailure(new ArgumentException("name must not be empty")),
                Does.StartWith("name must not be empty"));
            Assert.That(MainSceneInstaller.DescribeRosterFailure(null), Is.EqualTo("The character request failed."));
        }
    }
}
