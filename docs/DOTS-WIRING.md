# com.cuvara.dots wiring

How the client wires the `com.cuvara.dots` package (ECS views, netcode adapter, prediction
driver) into its VContainer scopes. Wired 2026-09-04; the package was installed but orphaned —
present in `manifest.json` and `testables`, referenced by nothing — until this change.

## The shape

Two halves, split by lifetime, mirroring how networking is already wired:

| Half | Where | Owns |
|---|---|---|
| Root | `GameLifetimeScope` → `ClientRootInstaller.Install` → `builder.RegisterDots(viewRoot: transform, ...)` | MessagePipe brokers for the 5 package messages, `IViewAssetProvider`, `EntityViewRegistry` + `ChunkViewProvisioner` + `DotsViewBootstrap` install (via `RegisterDotsViews`), `ISimulationModel`, the session's single `LocalMovePredictor` |
| Scene | `MainSceneScope` → `MainSceneInstaller.Install`, whose build callback injects a `DotsWorldBridge` found in the scene | `DotsSimulationBootstrap`, the code-built `ViewConfigCatalog`, `TypeArchetypeResolver`, `DotsEntityView`, `DotsNetcodeBootstrap` + `DotsPredictionBootstrap`, the per-frame `WorldViewBinder.Tick`, input send + `RecordInput` |

The scene half is split again: `DotsWorldBridge` (a `MonoBehaviour`) keeps the serialized fields
and method injection, and drives an `InputEgress` (input sampling/send/aim/cast) and an `EcsSessionInstallation` (plain
C#, `IDisposable`) that owns everything installed into the world, the `SessionResetGate`, the
per-frame ingress tick (binder tick, projectile advance, elevation feed, predicted views) and the
exact-reverse teardown on `Dispose`. The world comes from the root-scoped `IEcsWorldProvider`
(`DefaultEcsWorldProvider`: `World.DefaultGameObjectInjectionWorld`, throwing a named
`InvalidOperationException` when it is null; `RootInstallerArgs.World` pins a throwaway world in
tests). It is a seam for one world, not multi-World support. `HudWorldBridge`, the benchmark and
the TestLab still read the default world directly.

Per-frame order in `DotsWorldBridge.Update` is unchanged: install (once), prewarm poll, then
`installation.Tick(SendInput)`, which runs the session-reset gate, then `SendInput` (which hands
the serialized `driveInput` to `InputEgress.DriveInput` and calls `InputEgress.Step`), then the
ingress tick.

`InputEgress` is plain C#. It samples the injected `IGameplayInputSource`, latches jump/cast
presses until the next send, paces sends with `InputSendSchedule` at
`InputCadence.RecommendedSendHz`, and per send builds the `InputMessage` (cast and aim included),
stamps the binder's render tick, sends it, calls `predictor.RecordInput` with the same tick and
values, and tells the prediction clock steering. Its invariant is that the input recorded is the
input sent. It reaches the session only through `IInputEgressPort` (`InstallationInputPort` in
production: client state and session, content, the installation's binder, world and projectile
predictor), which is also the test seam. Moved from the bridge: `SendInput` body, `inputTick`,
`sendSchedule`, `sendScheduleStarted`, `pendingJump`, `pendingCast`, `castWarningLogged`,
`TryAddProjectileCast`, `TryGetLocalFeet`, `AimFrom` -> `InputEgress` (same names); the 10-unit
no-pointer aim distance is now `InputEgress.NoPointerAimDistance`.

All of it lives in `Assets/Scripts/DI/Dots/` (assembly `NDC.Scripts.Integration.Dots`; the
`DotsRegistration` installer is composition and stays in `Assets/Scripts/DI/`, assembly `NDC.Scripts.DI`). The bridge hangs off
the **same** `NetworkClient` that `RegisterNetworking()` registers and `NetworkBootstrap`
prefers — there is one connection, one merged `WorldState`, one predictor.
The social match entry (`MatchEnterWorldBridge`, `docs/SOCIAL.md`) also goes through that one `NetworkClient`.

### Registration order inside `RegisterDots` is load-bearing

`RegisterDotsViews` calls the package's `RegisterDotsMessaging`, whose MessagePipe adapters
resolve `IPublisher<T>` at container build. MessagePipe's `RegisterMessagePipe()` plus one
`RegisterMessageBroker<T>` per message type (`ViewSpawned`, `ViewDespawned`, `ChunkWarmed`,
`ChunkReleased`, `ChunkCascadeReleased`) must therefore already be on the builder — they are the
first thing `RegisterDots` does. This is also the project's first `RegisterMessagePipe` call:
future consumers add brokers to it, never a second `RegisterMessagePipe`.

### View provider: primitive fallback, not GameFoundation — deliberately

The package ships `RegisterGameFoundationViewProvisioning()`, which resolves GameFoundation's
`IAssetsManager` + `IObjectPoolManager`. **This project's container registers neither** —
`GameLifetimeScope` never calls `RegisterGameFoundation()`, and standing up the whole
GameFoundation service stack (audio, pooling, asset management) to feed the view layer is a
project decision, not DOTS wiring. Until then, `PrimitiveViewAssetProvider` (adapted from the
package's NetworkedPrediction sample) pools capsules/spheres for real, so the recycle path is
exercised. The swap instructions live on that class; the test
`ViewAssetProvider_IsThePrimitiveFallback` is the assertion to flip when it happens.

Similarly the `ViewConfigCatalog` is built in code (no authored art exists); when `ViewConfig`
assets exist, list them in a `ViewArchetypeLibrary` asset and give `DotsWorldBridge` a
serialized reference instead.

### Session boundary

Every new session is a boundary, not only a netcode `Reconnected`. `SessionBoundary` remembers the
`GameSessionClient` object last begun; the first `Update` in `InWorld` that sees a new one (and
`OnReconnected`, which goes through the same check) runs `OnSessionBegan` once per object, before
that frame's `binder.Tick`: `view.BeginGeneration()`, `binder.Reset()`, `predictor`,
`projectilePredictor` and `elevationFeeder` reset, the protocol/geometry selection below, then the
camera smoothing reset. Retry, dungeon joins, map transfers and a fresh connect after a failed one
all build a new session object, so all take this path. Logged as
`[DotsWorldBridge] Session began:`; a reconnect additionally logs `[DotsWorldBridge] Reconnected:`
(saying so when the per-frame check had already begun that session).

The routing is `SessionResetGate<GameSessionClient>`: `Update` calls `gate.Tick(inWorld, session,
OnSessionBegan, RunFrame)`, which begins a new session before `RunFrame` (input send and the binder
feed); `OnReconnected` calls `gate.OnReconnected(session, OnSessionBegan)`. The event relies on
com.cuvara.netcode v0.50.0 setting `NetworkClient._session` to the new session before raising
`Reconnected`; with no session at callback time it warns and the per-frame check begins it.

### Protocol 3 additions (Core v3)

The bridge also owns, per session: the protocol switch (`UseServerProtocol`) and map geometry
for the predictor, a `ProjectilePredictor`, `EntityElevationSystem` (client system in
`ViewSystemGroup`, after `ViewInterpolationGroup`, before `ViewLifecycleGroup`: wire `z` ->
Unity `y`, extrapolated projectiles) fed by `EntityElevationFeeder`, and
`PredictedProjectileViews`. Install/uninstall sit beside the netcode adapter's in
`TryInstall`/`OnDestroy`. Archetypes are now `player-local`, `player-remote`, `mob`,
`projectile`, `item`. Details: `docs/CORE-V3-CLIENT.md`.

## Defines: they do not flow from package asmdefs

`versionDefines` are per-asmdef. `NDC.Scripts.DI`, `NDC.Scripts.Integration.Dots` (and `NDC.Tests.Editor`) declare their own:

| Define | Set by |
|---|---|
| `CUVARA_DOTS` | `com.cuvara.dots` (any) |
| `CUVARA_DOTS_VCONTAINER` | `jp.hadashikick.vcontainer` (any) |
| `CUVARA_DOTS_MESSAGEPIPE` | `com.cysharp.messagepipe` (any) |
| `CUVARA_NETCODE` | `com.cuvara.netcode` ≥ 0.19.0 |
| `CUVARA_SHARED_GAMELOGIC` | `com.rpgmmo.shared-gamelogic` (any) |

All five activate in today's manifest/lock. The guards exist so removing an optional package
degrades to absent code, not compile errors — the same contract the package holds itself to.

## Traps this wiring respects (from the package docs)

- **`WorldViewBinder` uses the no-predictor overload with `DotsEntityView`.** The predictor
  overload hands `SetState` the *predicted* position, and the adapter stores what it receives as
  the authoritative `ReconciliationAnchor` — prediction would reconcile against its own output.
  ECS-side prediction is `LocalPredictionSystem`'s job.
- **Never feed one entity both `binder.Tick` and `SetStateAtTick`** — the ticked path buffers
  and re-interpolates the binder's already-interpolated output: double `TargetDelay`, remote
  entities smoothly twice as far behind.
- **One input owner.** `DotsWorldBridge.driveInput` samples, sends, and records the same tick
  stream. `NetworkBootstrap`'s `SendSyntheticInput` must be OFF in any scene hosting the bridge,
  or the server integrates input the predictor never saw.
- **Input values come from the injected `IGameplayInputSource`** (`GameplayInputRouter`, root scope): devices by default, a scripted source in a testlab run (`docs/TESTLAB.md`). The owner above is unchanged; only where the values come from is pluggable.
- **Wire hp lands on `NetworkEntityState`, not `Health`** (`writeHealth` stays false): `Health`
  means "destroy at zero", and the server owns entity lifetime.
- **Teardown order** (bridge `OnDestroy`): prediction → netcode adapter → destroy the mirrored
  `NetworkEntity` entities (the default world outlives the scene) → `catalog.Dispose()` (blob) →
  destroy the code-built ScriptableObjects. The view bootstrap is root-scoped and is *not*
  uninstalled by the bridge.
- **Prewarm shutdown**: `Dispose` cancels the prewarm token first, then runs the teardown above;
  it never blocks on async work. Each key's prewarm task is observed: the cancellation `Dispose`
  causes is silent, any other fault is logged once with `Debug.LogException`. The pooled
  provider creates instances synchronously and checks the token before each, and the leased
  provider completes a release that arrives while a prefab loads, so a cancelled key leaves no
  warm lease or pooled instance. A provider that ignores the token and settles successfully after
  `Dispose` has its key released again on settle — but only while no newer claimant took the key:
  `LeasedViewAssetProvider` (one lease per key, shared by every scene installation) raises
  `ClaimEpoch(key)` each time a prewarm or async acquire starts, the installation records it
  (`IViewClaimEpochs`), and the late release is skipped when the epoch moved. Providers without
  `IViewClaimEpochs` keep the plain late release. A release requested while the shared load is
  in flight is withdrawn when the key is claimed again. The shared prefab load is started with no
  caller token; each caller honours its own token only at its await (`AwaitOrCancel`), so cancelling
  one installation never cancels the load another waits on. Pooled-instance prewarm keeps per-caller
  cancellation: it is synchronous, tracks what it created, and a later prewarm only tops up.
  `EcsSessionInstallation.TeardownRecorder`
  (internal, tests only; the `Step` calls are `[Conditional("UNITY_EDITOR")]`, absent from player
  builds) records every teardown step; `EcsSessionInstallationTests` assert the whole sequence.
- **Input backend**: this project runs Input System (new) only (`activeInputHandler: 1`), under
  which legacy `UnityEngine.Input` throws; the bridge reads `Keyboard.current` under
  `ENABLE_INPUT_SYSTEM` and falls back per define, same as the netcode DOTS sample.
- **ECS never touches UI Toolkit** — no `com.cuvara.uitoolkit` bridge here. The HUD side of
  that bridge exists now and lives in `Assets/Scripts/UI/Hud/` — see `docs/HUD-BRIDGE.md`; the
  contract itself is `docs/UI-ARCHITECTURE.md`.

## Tests

`Assets/Tests/Editor` (`NDC.Tests.Editor`, EditMode) — the project's first Assets-side test
assembly. `DotsRegistrationTests` builds a real container through `RegisterDots` against a
throwaway `World` and asserts the resolutions above; `DotsBootstrapLifecycleTests` runs the
bridge's install/uninstall sequence and asserts the group tree, the singletons, idempotence,
and that uninstall + `catalog.Dispose()` leaves no singleton and no live blob.

Run in the Editor via Test Runner, or batch mode EditMode as CI does for the packages.

Session lifecycle tests (reconnect classification, the status overlay, driver dispose order) and
their design are in `docs/SESSION-RECOVERY.md`.
