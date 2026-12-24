# Social client wiring

How the client wires the Netcode social Nakama adapter (chat, friends, guild, matchmaking)
into its VContainer scopes, and how a found match enters the world. Sources: `com.cuvara.netcode`
v0.56.0 (`Cuvara.Netcode.Social`, `Cuvara.Netcode.Social.Nakama`), `com.cuvara.uitoolkit` v0.12.0
(MVVM screens) and Shared.GameLogic sgl-v0.14.0 (`ChatHooks.Filter`).

## What is registered where

| Scope | Registered in | Types |
|---|---|---|
| Root (`GameLifetimeScope`) | `NakamaRegistration.RegisterNakama` | `SharedChatFilter` as `IChatFilter`; `SocialService` (entry point, also `ISocialMatchSource` and itself); `NetworkClientSocialWorldConnector` as `ISocialWorldConnector`; `MatchEnterWorldBridge` (entry point) |
| `MainSceneScope` | `MainSceneInstaller.Install` | one screen per ViewModel (`SocialChatViewModel`, `FriendsViewModel`, `GuildViewModel`) through `RegisterScreen`, all `ScreenOptions.Modal`; `IChatService`, `IFriendsService`, `IGuildService` as transient factories over `SocialService`; `SocialSceneDriver` (entry point) |

The three service facades are **transient on purpose**. A reconnect replaces the
`NakamaSocialClient` inside `SocialService`, so a cached facade would point at a closed client.
Each newly pushed screen reads the current one. A screen that remains open across a reconnect keeps
the facade it resolved when it opened and must be closed before opening again. Resolving a facade
while `SocialService` is not connected throws `InvalidOperationException("Social services are not connected.")`.

Assemblies: the registration code lives in `NDC.Scripts.Nakama` (`Assets/Scripts/Nakama/Social`,
`Assets/Scripts/Nakama/DI`), the screens in `NDC.Scripts.UI.Social` (`Assets/Scripts/UI/Social`),
and `SocialSceneDriver` in `NDC.Scripts.DI`. The UI talks only to `IChatService`,
`IFriendsService` and `IGuildService`; it never sees Nakama types.

## Session and connect lifecycle

`SocialService.Start` begins a poll loop (100 ms) over `NakamaSessionService`:

1. No session: if a client exists, close it, then keep polling.
2. An expired session is restored from Nakama's persisted refresh token; the restored login
   generation then reconnects social with a fresh client. A failed restore is retried with the
   normal backoff.
3. Valid session and no client, or `LoginGeneration` changed (sign-out, refresh, then login): connect.
4. Connect reads the `game` session variable. The client sends none at authenticate, and ADR-33
   reads a missing or empty variable as the default game id, so `SocialService.ResolveGameId`
   falls back to `SocialService.DefaultGameId` (`cuvara`). A connect failure is logged and the
   loop backs off 5 s (placeholder, no reconnect policy yet).
5. Connect builds a `NakamaSocialClient` with `NakamaSocial.Create`, passing a
   `ChatSendGuard` over the registered `IChatFilter`, connects the socket, records the login
   generation and raises `Connected`.

`ConnectAsync` calls made while a connect is pending share that operation. A failed connect closes
and disposes its local Nakama client before releasing the pending operation, so `IsConnected` stays
false and a later retry can build a fresh client. Closing a connected client clears it before the
socket is closed, so close-then-connect and a new login generation both reconnect cleanly.
`CloseAsync` raises `Closed` before it nulls the client, closes the socket and disposes it. `Dispose` cancels the poll
loop and starts a fire-and-forget close.

## Match to enter-world flow

`MatchEnterWorldBridge` subscribes to `SocialService.Connected` and `Closed`. While a client is
connected it listens to `IMatchmakingService.MatchFound`:

1. `MatchFound` arrives. If an enter-world is already running the match is ignored (one log line).
2. The bridge calls `ISocialWorldConnector.ConnectToDungeonAsync(match.ContentId, match.PartyIdForEnterWorld, ct)`.
3. `NetworkClientSocialWorldConnector` forwards to the single root `NetworkClient.ConnectToDungeonAsync`,
   the existing enter-world path. No second path exists.

`PartyIdForEnterWorld` is `m:<match id>` (ADR-37 decision 5), so players of one match share a
`party_id` and land in the same instance. It is not a Nakama party id and is not produced by
`PartyService`. On `Closed` the handler is removed. An in-flight enter-world connect continues
because it uses the gameplay network path and does not depend on the social socket; it is cancelled
only when the bridge is disposed.
Failures are logged and swallowed; the bridge returns to idle either way.

## Chat filter is advisory

`SharedChatFilter` adapts `ChatHooks.Filter` (Shared.GameLogic) to `IChatFilter`:

| `ChatFilterOutcome` | Result |
|---|---|
| `Clean` | `Allowed`, original text |
| `Modified` | `Masked` with the filtered text when it has the same length as the input; otherwise `Allowed` with the original text |
| anything else | `Rejected` |

The check is client-side convenience only (ADR-37 decision 6). The Nakama hook filters every send
again and is authoritative, so a client that skips or fails this filter is still masked or refused
by the server. `ChatSendGuard` runs checks in the order empty, too long, filter, rate limit; the
rate limit runs last so a refused send never takes a token.

## Opening the screens

`SocialSceneDriver` polls the keyboard in `MainSceneScope` (new Input System):

| Key | Screen | Notes |
|---|---|---|
| `T` | `SocialChatViewModel` | zone chat for `zone.<game>.<map_id>`; needs `NetworkClient.CurrentMapId` and the `game` session variable |
| `F` | `FriendsViewModel` | list, add, accept, remove, presence |
| `G` | `GuildViewModel` | my guild, members, invite, leave |

Pressing the key of the screen on top closes it. The driver refuses to open a screen, with a
warning, when `SocialService.IsConnected` is false, and for chat also when no map is current. The
chat game id comes from `SocialService.ResolveGameId`, so a missing `game` variable reads as the
default game. It ignores keys while a navigation is running (`IScreenNavigator` busy)
or while a UI Toolkit `TextField` in the active screen has keyboard focus, so typed `t`, `f` and
`g` characters do not open or close screens. The screens go through the shared `ScreenNavigator`
that `EconomySceneDriver` owns. Closing chat leaves its zone channel; leave failures are logged and
swallowed during teardown.

## Tests

EditMode assembly `NDC.Tests.Editor.Social` (`Assets/Tests/Editor/Social`):

- `SharedChatFilterTests`: outcome mapping.
- `SocialServiceTests`: construction does not connect; chat before connect and connect without a
  session throw; new-generation, failed-connect retry and close-then-connect reconnects are covered.
- `MatchEnterWorldBridgeTests`: match to connector call with the content id and party id, one connect at a time,
  no forward after `Closed`, a throwing connector is logged, `Dispose` unsubscribes.
- `SocialChatViewModelTests`, `FriendsViewModelTests`, `GuildViewModelTests`: ViewModel behaviour
  against fake services, including error display, zone-channel leave and unsubscribe on close.
- `ContainerResolutionTests`: root social registrations and the shortcut text-focus gate.

## Limitations

- **The UXML loader is Addressables-only** (`AddressableAssetLoader`). The keys `Social/SocialChat`,
  `Social/SocialFriends` and `Social/SocialGuild` are registered in the `Default Local Group`, so
  each screen can load in a player. The UXML and USS sources are under
  `Assets/Scripts/UI/Social/Resources/Social`.
- Zone chat only; the other channel kinds of ADR-37 have no screen.
- Reconnect backoff is a fixed 5 s placeholder.
- Automatic expiry restore reads Nakama's session tokens from `PlayerPrefs`, which is shared by
  player instances on one machine. In a multi-client run, another instance's most recently saved
  tokens can therefore be restored after expiry and switch the social identity; use per-instance
  device/session isolation when running multiple players on one machine.
- No matchmaking screen: nothing in the client calls the matchmaking service to queue; the bridge
  only reacts to `MatchFound`.
- Keyboard shortcuts only; no touch entry point for Android.
