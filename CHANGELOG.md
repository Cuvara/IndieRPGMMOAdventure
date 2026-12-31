# Changelog

All notable changes to this project are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- **`com.cuvara.netcode` v0.57.1 to v0.58.0.** Adds the GameObject-first presentation path (`Cuvara.Netcode.GameObjects`)
  beside DOTS, with no wire change (`WireProtocolVersion` stays 3); the client keeps the DOTS path, so nothing changes in its behaviour.
  The DOTS Sample copy is refreshed to the v0.58.0 tag (`.sample-source`).
- **`com.cuvara.dots` v0.35.1 to v0.36.0.** `IEntityAnimationReceiver` now comes from Netcode (requires `com.cuvara.netcode` >= 0.58.0),
  and `DotsEntityView` carries the server height `z` to `LocalTransform` instead of flattening it to 0.
- **Android frame pacing.** Android keeps the **Low** default quality; the explicit frame cap and Optimized Frame Pacing
  added with it are reverted. Standalone and WebGL are unchanged.
  - Android defaults to the **Low** quality level (`QualitySettings.asset` `m_PerPlatformDefaultQuality`).
    Mobile stays selectable in Settings, and a saved Settings choice still wins at startup.
  - `Application.targetFrameRate` is no longer an explicit 30 on Android: it is uncapped (-1), as on every other platform.
    `-targetFps N` still overrides it; `vSyncCount` stays 0.
  - **Optimized Frame Pacing** (Swappy, `androidUseSwappy`) is off again (`androidUseSwappy: 0`).

  Basis for Low: the s38 device perf attribution on an SM-A025F, Mobile versus Low: frames over 50 ms fell from 19.91% to
  9.68%, the render-thread `QueuePresentKHR` wait median from 23.2 ms to 5.6 ms, and the fence wait from
  21.3 ms to 4.2 ms.
  Basis for the revert: MVP stability gate leg e `gate-e-20261227` (Low, explicit 30 fps, Swappy on) measured world frame
  median/p90/p99 33.407/49.992/50.273 ms, frames >=45 ms 20.183% and >50 ms 9.634%. The s38 perf attribution Low arm
  (Swappy off, uncapped) measured >=45 ms 14.36% and >50 ms 9.68%. The explicit cap plus Swappy did not help, so pacing
  returns to the measured Low-arm configuration; the gate re-measures it as `gate-e-20261227-r2`.
  A device that saved a graphics choice in an earlier install keeps it until the app data is cleared; see
  [DEVICE-BENCHMARK.md](docs/DEVICE-BENCHMARK.md#android-frame-pacing-and-default-quality).

### Added

- **Entity-cap harness (G14).** `Assets/Scripts/Benchmark/EntityCap/` (assembly `NDC.Scripts.Benchmark.EntityCap`) measures
  frame time against entity count for the GameObject path and the DOTS path with no server. A deterministic
  `SyntheticEntityStream` (seeded orbits, half mobs and half remote players, first snapshot full, a keyframe every 30 ticks,
  removals on shrink, 15 Hz = `GameConstants.DefaultTickRate`) feeds one `SyntheticPresentationSession`; the `gameobject` arm
  presents it through `NetworkEntityViews` + `NetworkWorldPresenter`, the `dots` arm through `DotsEntityView` +
  `DotsNetcodeBootstrap` with `PrimitiveViewAssetProvider` views. Both arms read the same stream with the same interpolation
  settings and primitive meshes. Counts follow the existing `BenchmarkRecorder` phases, so results are the usual JSON file and
  `[BENCH-RESULT]` line, labelled `entitycap-gameobject` or `entitycap-dots`. `-benchArm`, `-benchSeed`, `-benchSnapshotHz` and
  `-benchMaxFps` join the desktop flags. Desktop runs force `vSyncCount 0` and `targetFrameRate -1` (logged once) and size the
  recorder's sample buffer for 5000 fps, so an uncapped run is not truncated; mobile keeps the recorder default. `EntityCapPlayerBuilder.Build` (batch mode) generates the boot scene, bakes the plan into it (an
  Android player gets no command line), builds a Win64 or Android player under `Builds/EntityCap/` and deletes the scene;
  `EditorBuildSettings` is not written. EditMode tests in `Assets/Tests/Editor/EntityCap/`. Usage:
  `Assets/Scripts/Benchmark/EntityCap/README.md`. Measured in `docs/measurements/G14-ENTITY-CAP.md` (next entry).
- **G14 entity-cap measurement (PC).** `docs/measurements/G14-ENTITY-CAP.md`, written with its expected values, cap criterion
  and run ids before any run, now holds the PC result; raw recorder JSON, log excerpts and per-run checks are under
  `docs/measurements/g14/runs/<run id>/`. Windows 64 development players, main-thread CPU frame time, cap = largest tested
  count whose phase P95 stays within 16.67 ms (60 fps) in every valid repeat. Both arms hold **at least 1600** entities
  (largest tested; P95 at 1600: `gameobject` 1.83 ms, `dots` 5.13 ms, medians of three valid repeats), so on this PC the
  entity presentation is not the limit; the cap is an upper bound for the real client, whose frame also carries the HUD,
  terrain and the rest of the game. The `dots` arm costs about 2.9 us per entity against 0.9 us for the `gameobject` arm
  (ratio 2.6 at 800), with equal floors; probably its per-view sync of position, rotation and scale, not profiled. Zero GC
  allocation per frame in every steady phase, both arms. The first leg of six runs disagreed by more than 10% between
  repeats under host load and is kept as DEGRADED; the repeated leg and the 1600 extension agree within 7.5%. Android
  (SM-A025F) is NOT_RUN: phone not attached.
  Per-run log excerpts are `player-excerpt.txt` (the `.log` name was gitignored). `GpuMeanMs` in the reports is
  filled but untrusted (values up to about 3.6e9 ms) and is not read; GPU time is not measured.
- **`BenchmarkRecorder.Config`.** A recorder added from code can now be given a `BenchmarkConfig` before it enables (as with
  `ApplyPlan`), so its sample buffer can be sized with `MaxExpectedFps`. Behaviour is unchanged when it is not set.
- **GameObject TestLab scene (G11).** `Assets/Scenes/Tests/GameObjectTestLab.unity` presents the world through the
  `Cuvara.Netcode.GameObjects` path (no DOTS ingress) so the rpg-factory testlab can prove "A sees B" for move, jump (Z), fight and
  reconnect with two clients. It is generated by `TestLab.Editor.GameObjectTestLabSceneBuilder.Build` (never hand-edited), runs under
  the root `GameLifetimeScope` with the same session flow and `[DOTSNet]` log markers as `MainScene`, and ships only in a player built with
  `PlayerBuilder -bootScene Assets/Scenes/Tests/GameObjectTestLab.unity -extraDefines CUVARA_TESTLAB` (the scene is not in Build Settings).
  Runtime code lives in the new `NDC.TestLab.GameObjects` assembly (test-only, `CUVARA_TESTLAB || UNITY_INCLUDE_TESTS`).
  `TestLabRunner` now records `presentation` (`gameobject` or `dots`) in the `configured` event and `summary.json`, adds rendered and
  received wire Z to entity rows of `samples.ndjson` (`[id,type,local,rx,ry,x,y,rz,z]`), and writes one `game_event` line per game
  event to `events.ndjson`. Expected values and the grader are in `docs/testlab/g11/`.
  The recorded two-client run against the external scratch stack is in `docs/testlab/g11/RESULT.md` and `docs/testlab/g11/runs/`:
  33 of 34 rows PASS in two runs (move, jump, fight and reconnect inside the 30 s hold), and C12 is INCONCLUSIVE because its 1 s window
  held only one server sample.
- **Android Low graphics quality** is available beside Mobile in Settings; Mobile stays selectable (Low became the Android default, see
  Changed, "Android frame pacing").
  Low uses render scale 0.7, shadows off, LOD bias 0.5, half-resolution textures and no MSAA.
  It is appended after PC to preserve existing saved indices; choices follow the platform's
  `QualitySettings.names`, apply immediately and persist through `SettingsModel`.
  The first HUD-entry tap also logs `[Settings] picked <element> (<pickingMode>)` alongside
  the existing first-tap diagnostic.
- **A Settings screen** opens from the safe-area HUD entry and provides master volume, graphics quality,
  English language and confirmed logout controls, with settings persisted through `SettingsModel` on commit.
  Volume applies live without saving or reapplying quality during a drag; it saves when Settings closes
  or a quality/language selection commits. Quality changes apply only the selected quality level.
  Opening only displays values, using live volume and quality when no preference is saved; saved choices
  restore once at scene startup. The runtime adapter applies master volume and quality without assigning
  fullscreen or VSync. The client uses dark mode; light-sheet switching and release are covered by an
  EditMode regression, with rendered theme validation pending.

### Fixed

- **The in-world Settings entry now opens on device.** `BaseUIToolkitView.Show()` resets the view root's
  `pickingMode` to `Position`, so the Secure account entry's full-screen root (same panel, sort 10, above
  Settings) swallowed every tap except on its own button. The SM-A025F (attempt 3 of the 2026-12-26 Android
  device UI check) logged zero `[Settings] entry pressed` lines, which proved the click never reached the
  handler. Entry views are now mounted through `Scripts.UI.Hud.EntryDocument.Mount`, which re-applies `Ignore`
  after `Show`; the gameplay panel root (sort 0) is pass-through the same way. A PlayMode test sends real
  pointer events through the shared panel in both document orders (it collects failures by hand because
  Unity's NUnit 3.5 has no `Assert.Multiple`). A removable `[Settings] first tap at ...` Info diagnostic logs
  what the first tap picked.
- **The HUD Settings entry now only opens Settings.** A repeated click after the first push no longer closes the
  screen; the screen's Back button owns closing. Each opener invocation writes an Info diagnostic beginning
  `[Settings] entry pressed:` and identifying `opening`, `ignored (opening)`, `ignored (busy)` or
  `ignored (already open)`.
- **Android builds supply the `AssetPackManager` API Unity probes at startup.** An Android post-generation hook
  adds `com.google.android.play:asset-delivery:2.3.0` and its transitive WorkManager/Google Play libraries to
  `unityLibrary`. This client does not request asset packs. Generated manifest rules strip the foreground-service
  permissions and `dataSync` service type, the PAD session receiver, WorkManager's automatic initializer and its
  boot/wake permissions. Both extraction services stay declared and become non-exported because the API factory
  enables them during initialization; removing them would break startup. The startup provider and unrelated
  initializers remain. No Play Console foreground-service declaration is needed for this PAD-unused build once
  the APK manifest checks in [BUILDS.md](docs/BUILDS.md#android-play-asset-delivery-startup-probe) confirm the result;
  device launch validation is pending. Foreground extraction would fail without the stripped permission, so
  adopting PAD requires removing these rules and declaring foreground-service use in Play Console.
- **Matchmaking offers only content IDs from the configured catalog.** An empty catalog shows
  `No matchmaking content is available in this build.` and disables Queue; expected server refusals appear as a
  notice without a `MatchmakingClientException` path.
- **Cloud-test players now bake their content origin from `CLOUD_TEST_CONTENT_HOST`.** The baker
  validates the `CUVARA_STATUS_URL` build override as an absolute HTTPS URL and never logs its value,
  preventing status and content requests from falling back to device loopback.

- **The Nakama social WebSocket pin now runs on the real handshake.** Unity's `ClientWebSocket` (Mono and IL2CPP class
  libraries, 6000.6.7f1) ignores `ClientWebSocketOptions.RemoteCertificateValidationCallback`, so the pin never ran and a
  pinned self-signed Nakama was always refused (`UNITYTLS_X509VERIFY_FLAG_NOT_TRUSTED`). `PinnedSocketAdapter` now opens
  TCP itself (one socket per resolved address, so IPv4 and IPv6 work), runs TLS 1.2 through an `SslStream` with the
  leaf-pin callback, performs the RFC 6455 upgrade itself, then wraps the stream with `WebSocket.CreateFromStream`.
  The pin is still an exact leaf DER match. The pinned socket is `wss` only, and error messages never contain the URI
  (its query carries the session token). EditMode loopback tests prove the pinned self-signed leaf is accepted and an
  impostor refused on the real handshake, and cover bad upgrade responses, the connect deadline, close during a stalled
  handshake and reconnects. With no pin, the SDK system-trust path is unchanged; WebGL uses browser TLS and cannot pin
  this socket. Android device behaviour is confirmed only by the device rerun.
- **Matchmaking and report-player layouts now load from Resources** when Addressables has no location for their key.
  The screen-key EditMode test checks that each registered screen key resolves to an existing layout.
- **In-game UI documents now honour the safe area**, including Android stable system-bar insets, keeping HUD and
  overlay controls clear of status and navigation bars.

### Removed

- **Submodules `Packages/com.gdk.core` (GameFoundation) and `Packages/com.gdk.3rd` (ThirdPartyServices)**, with their
  `.gitmodules` entries and lock-only dependencies (`com.frostbun.unit.*` x5, `org.nuget.sylvan.data.csv`). The client
  does not use GameFoundation. `org.nuget.r3` 1.3.0 is promoted to a direct manifest dependency because
  `com.cysharp.r3` and `com.ivanmurzak.unity.mcp` reference `R3.dll`. Reason: `com.gdk.core` tests referenced
  `BaseUIToolkitItemPresenter` / `BaseUIToolkitItemView`, removed in com.cuvara.uitoolkit 0.13 (PR #200 01-ci run
  51764853811). Docs and the `PrimitiveViewAssetProvider` comments no longer present GameFoundation as a route.
  Also removed: `Assets/Resources/SceneToolBarExtend.asset` (its script was `com.gdk.core`'s `SceneToolBarExtend`) and
  `Assets/Packages/com.gdk.core` (Odin `TypeRegistryUserConfig` left over from `com.gdk.core`).

- **The `unity-build-workflows` auto-updater in `update-submodule.yml`**: the weekly schedule, the
  `repository_dispatch` trigger, the pull request step and the Discord failure report. It checked out toolkit
  `origin/main` and opened a pull request, which moved the gitlink off the pinned tag, and it failed on a bot 403
  (issue #40). The file now holds the read-only pin guard (see Changed). `docs/CI.md` no longer describes the
  updater.

### Changed

- **Toolkit moved v7.6.0 -> v7.6.1** (workflow refs, `toolkit-ref`, and submodule gitlink `6e13523` -> `9a02a95`). The Unity Tests job now parses EditMode and PlayMode counts from the test-run XML correctly, reports EditMode counts in the job summary, and fails CI on EditMode failures. The UPM package remains 2.5.0 / `#v7.5.0`; v7.6.1 does not change it.

- **`com.company.build-pipeline` pin moved from `#v5.2.0` (package 2.2.5) to `#v7.5.0` (package 2.5.0)** in both
  `Packages/manifest.json` and `Packages/packages-lock.json`, matching the `unity-build-workflows` submodule and the
  caller workflows. Package 2.5.0 ships `BuildEnvironmentLoader` (`[InitializeOnLoad]`, batch mode only), which reads
  the toolkit's build-env file so the game-ci docker lane exposes variables such as `BUILD_BACKEND_PROFILE` to the
  Unity build. Package 2.2.5 had no loader, so those variables never reached the build.
  The pin alone does not bake: on the game-ci lane `build-method` is empty and game-ci runs
  `UnityBuilderAction.Builder.BuildProject` (run 51931359645), so the project's `PlayerBuilder.Build` and
  `BackendProfileBaker.Bake` do not run there. `BackendProfileBuildHook` (see Added) bakes on that lane, using the
  variables the loader delivers. Side effect: with the variable now visible, `SglIdentityBuildCheck` compares the
  SGL id on cloud-test game-ci builds instead of logging that it skipped, so a mismatch now fails the build.
  Package 2.5.0 also ships namespaced `Company.BuildPipeline.Editor.PlayerBuilder` / `AddressableBuilder`; the
  project's own global `PlayerBuilder` / `AddressableBuilder` stay the build entry points (no name clash, nothing
  references the package namespace).

- **Android players now target ARMv7 + ARM64.** ARMv7 support lets 32-bit armv7 phones such as the SM-A025F install the player; they could not install the arm64-only build. `ANDROID_ABIS` still overrides this setting in `Assets/BuildScripts/Editor/PlayerBuilder.cs`. `BuildConfig`'s `android.architecture` is inert on the CI lane and cannot express the ARMv7 + ARM64 pair.

- **`update-submodule.yml` is now a read-only `unity-build-workflows` pin guard.** It runs on pull requests and
  pushes that touch `unity-build-workflows`, `.gitmodules` or `.github/workflows/**`, and on
  `workflow_dispatch`. It reads the tag from every `Cuvara/unity-build-workflows` caller `uses: ...@vX.Y.Z`
  (the `@main` licence callers excluded), requires every `toolkit-ref` to equal it, resolves the tag's peeled
  commit with `git ls-remote` and fails when the `unity-build-workflows` gitlink differs, so the gitlink cannot
  move off the pinned tag. Callers in both `*.yml` and `*.yaml` are scanned. A toolkit bump moves every caller
  tag, every `toolkit-ref` and the gitlink in one commit. Docs: `docs/BUILDS.md` ("Toolkit pin guard"),
  `docs/CI.md` ("Toolkit pin").
- **`IIapServices`, `DummyIapServices`, `IAPModel`, `ProductType` and `ProductData` are now client-owned**
  (`Assets/Scripts/Nakama/Economy/Purchase/Store/`, namespace `Scripts.Nakama.Economy.Purchase.Store`), a minimal
  port of the `3rd.IAP` adapter of the removed `com.gdk.3rd` with the same type names and member signatures. No
  asmdef references `3rd.IAP` any more. Behaviour is unchanged: only `DummyIapServices` validates (store `fake`).

- **`GameVersion` namespace** is now `BuildScripts.Runtime` (was `GameFoundation.BuildScripts.Runtime`); it has no callers.

- **Merged `develop` (3ea529d, PR #199) into the uitoolkit v0.14.0 topic.** The pins are now
  com.cuvara.uitoolkit v0.14.0 (topic), com.cuvara.netcode v0.57.1 and unity-build-workflows v7.5.0 (develop),
  dots v0.35.1; manifest and lock agree. netcode v0.57.1 only adds `WorldState.CountRemotePlayers(selfId)`, so
  the topic's client code needs no change. Only `Packages/manifest.json` and this file conflicted.
- **Merged `develop` (4e802cf, PR #198) into the uitoolkit v0.14.0 topic and moved its new code to the 0.13 names.**
  develop's party screen toggle, inventory toggle, `MainSessionDriver` and TestLab screen capture used
  `IUIToolkitScreenPresenter` / `ScreenRegistry.PresenterTypes`, removed in com.cuvara.uitoolkit 0.13; they now use
  `IUIToolkitScreen` / `ScreenTypes` (MIGRATION-0.13.md). No behaviour change; the pins stay uitoolkit v0.14.0,
  dots v0.35.1, netcode v0.57.0.
- **`unity-build-workflows` pinned to the exact tag `v7.5.0`** (was the moving `@v7` = v7.1.2) in every caller
  (`01-ci`, `10-build-development`, `11-build-release`, `20-release-android`, `22-release-webgl`,
  `23-release-windows`, `24-release-linux`: the `uses:` line and `toolkit-ref`) and in the submodule gitlink
  (`67d3a598`). The `@main` licence callers are unchanged. `com.company.build-pipeline` stays at v5.2.0 in
  manifest and lock: the workflow installs the v7.5.0 package as an embedded copy for each build. Caller
  changes with the bump: `10-build-development.yml` now passes the toolkit's `build-env` input, so a
  `cloud-test` build bakes the backend profile (`BUILD_BACKEND_PROFILE=cloud-test`, `CUVARA_GATEWAY_HOST` and
  `CUVARA_NAKAMA_HOST` from the **repository** variables `CLOUD_TEST_GATEWAY_HOST` and
  `CLOUD_TEST_NAKAMA_HOST`; development and staging get no variables); `01-ci.yml` has `workflow_dispatch`
  again (toolkit >= v7.2.0 accepts platform `None`), so `gh workflow run 01-ci.yml --ref <branch>` runs the
  EditMode and PlayMode suites with no player build, and passes `environment: cloud-test` on a dispatch
  (`production`, the toolkit default, on push and pull request) because the `production`, `development` and
  `staging` GitHub Environments reject a dispatch from a topic branch and `cloud-test` has no branch policy.
  Docs: `docs/CI.md`, `docs/BACKEND-PROFILE.md`,
  `docs/BUILDS.md`.
- **`com.cuvara.netcode` v0.57.0 → v0.57.1**, DOTS Sample recopied from the tag (`.sample-source` updated; the
  sample files are byte-identical to v0.57.0). Manifest and lock both move; the lock is what resolves. No wire
  change: the release adds `WorldState.CountRemotePlayers(selfId)` and refreshes the package docs and CI pins.
  No client code change.
- **`com.cuvara.netcode` v0.56.0 → v0.57.0**, DOTS Sample recopied from the tag (`.sample-source`
  updated; the sample files are byte-identical to v0.56.0). Manifest and lock both move; the lock is what
  resolves. No wire change; the package's own CI moved to the current sgl pin and the E2ECertification
  sample's TLS handling was fixed. No client code change.
- **`com.cuvara.dots` v0.35.0 → v0.35.1**. Manifest and lock both move; the lock is what resolves. Patch
  release: a StressBenchmark sample fix, no runtime change. `com.cuvara.uitoolkit` (v0.12.0) and
  `com.rpgmmo.shared-gamelogic` (sgl-v0.14.0) are unchanged.
- **`cloud-test` backend profile keeps the address out of git.** `BuildConfig/cloud-test.json` now holds
  the placeholder `CLOUD_TEST_HOST` in `backend.gatewayHost` and `backend.nakamaHost`; `BackendProfileBaker`
  refuses to bake a host containing `_` or ending in `.invalid`. Host precedence at build time, lowest to
  highest: `base.json`, `<env>.json`, the optional machine-local `BuildConfig/<env>.local.json` (gitignored
  via `/BuildConfig/*.local.json`, same key rules, secrets still forbidden), then the build process
  environment `CUVARA_GATEWAY_HOST` / `CUVARA_NAKAMA_HOST`. `SglIdentityBuildCheck` merges the same overlay.
- **`backend.expectedSglId` refreshed for `cloud-test`.** It is now set to the id of the pinned
  `sgl-v0.14.0`, so the build-time SGL gate runs for this profile.
- **`10-build-development.yml` accepts `environment: cloud-test`.** The address is meant to come from the
  GitHub Environment `cloud-test` variables `CLOUD_TEST_GATEWAY_HOST` and `CLOUD_TEST_NAKAMA_HOST`.
  Known limitation: toolkit `unity-pipeline.yml@v7` cannot forward environment variables or
  `-backendProfile` to the Unity build step, so a CI cloud-test build bakes no profile until the toolkit
  changes. Platform `All` resolves to the release list for this environment; name a platform.
- **`docs/BACKEND-PROFILE.md`** no longer names an address; it documents the placeholder, the local overlay,
  the environment overrides and precedence, the CI variables and the limitation.

### Added

- **Inline baked TLS pin from `CUVARA_BUILD_TLS_PIN_PEM_B64`** (base64 of the server's public certificate PEM). The
  baker validates it (strict base64, UTF-8, parseable X.509), bakes the decoded PEM into `gatewayTlsPinPem` and
  `nakamaTlsPinPem`, and clears `gatewayTlsCertFile` / `nakamaTlsCertFile`, so a pinned player needs no PEM file on
  the device. An unset or empty variable is "not supplied"; a malformed one fails the build naming the variable, never
  its content. The baker logs a `TLS pin supplied` boolean, never a value. Runtime precedence per hop: explicit
  `-cuvara-*-tls-cert` path, then baked inline PEM, then the platform trust store. EditMode tests cover the decode,
  the profile compose and the pin precedence. See `docs/BACKEND-PROFILE.md`.
  Toolkit moved v7.5.0 -> v7.6.0 (workflow callers, `toolkit-ref`, and submodule pointer); the cloud-test
  secrets (`CLOUD_TEST_NAKAMA_SERVER_KEY`, `CLOUD_TEST_TRANSPORT_KEY`, `CLOUD_TEST_TLS_PIN_PEM_B64`)
  are mapped by name via `build-env-secrets` for cloud-test only, with `secrets: inherit`. Package
  `com.company.build-pipeline` stays at 2.5.0 / `#v7.5.0` because v7.6.0 did not change it.

- **`BackendProfileBuildHook`** (`Assets/BuildScripts/Editor/`, `IPreprocessBuildWithReport` /
  `IPostprocessBuildWithReport`) bakes the BuildConfig backend profile for builds that do not go through
  `PlayerBuilder.Build`, such as the game-ci lane of the CI toolkit. It bakes when `-backendProfile` or
  `BUILD_BACKEND_PROFILE` is set and `PlayerBuilder` has not already baked for this build (no double bake);
  it does nothing when neither is set. The hook removes the temporary resource after the build, at the next
  pre-process after a failed build, and on editor quit. It logs the bake as
  `[BackendProfileBuildHook] Baked backend profile <environment> (build not started by PlayerBuilder)`.
  EditMode tests cover the decision logic.

- **TestLab `rejoin_state` and `pre_drop_state` events** (`events.ndjson`), for the rejoin-churn measurement.
  `rejoin_state` is written once, at the first snapshot after every join and every reconnect
  (`unix_ms`, `user_id`, `entity_id`, `present`, `keyframe`, `tick`, `x`, `y`, `hp`, `generation`; `x`, `y`, `hp`
  use the merged world for field-level deltas and are null when the own entity is not in that snapshot).
  `pre_drop_state` is the last own state observed before a
  session ends (`unix_ms` of the observation, `user_id`, `entity_id`, `tick`, `x`, `y`, `hp`, `trigger`), written
  once per session by a successful `reconnect` action (including synchronous close callbacks), the `quit` action,
  or, for a cut the client cannot see coming such as a
  firewall drop, retroactively when the session closes. The state tracking and JSON formatting live in
  `RejoinStateTracker` (`NDC.TestLab`), covered by `RejoinStateTrackerTests`. `in_world`, `reconnect_attempt`,
  `reconnected`, `reconnect_failed` and `session_closed` are unchanged. See `docs/TESTLAB.md`, "Rejoin events".

- **Matchmaking screen wired into MainScene.** The matchmaking screen (`MatchmakingViewModel` /
  `MatchmakingView`, Resources key `Social/Matchmaking`) opens on the **M** key through
  `MatchmakingSceneDriver` (skipped while a text field has focus or the navigator is busy, like the party
  screen's P key). A player can queue for a content id and cancel; the ticket state is shown and a timeout or
  a server cancel shows one notice line. `NakamaMatchmakingClient` (`Assets/Scripts/DI/Matchmaking/`)
  adapts the root `ISocialMatchSource` / `IMatchmakingService` to the screen's `IMatchmakingClient`: it
  attaches on Connected and detaches on Closed and Dispose, maps `SocialException` to Refused, Unavailable or
  Network, and raises a notice only for a server-side end of the search, never for the player's own cancel.
  `MatchEnterWorldBridge` still routes a found match into the world. `ConfiguredMatchmakingContentCatalog`
  reads the content ids from `-cuvara-matchmaking-content` or `CUVARA_MATCHMAKING_CONTENT` (comma-separated,
  trimmed, de-duplicated, ids outside `^[A-Za-z0-9_.-]{1,64}$` dropped with one warning); no content id is
  built in. The server's `MATCHMAKING_CONTENT` is empty by default and refuses every ticket until it is
  configured. EditMode tests: `NakamaMatchmakingClientTests`, `ConfiguredMatchmakingContentCatalogTests`,
  `MatchmakingSceneDriverTests` (assembly `NDC.Tests.Editor.UI.Social.Matchmaking`, now referencing
  `NDC.Scripts.DI` and `NDC.Scripts.Nakama`). Docs: `docs/UI-ARCHITECTURE.md` "Matchmaking screen".
- **Report-player screen (moderation).** A player can report another player from the friends list and
  from zone chat. Each friend row and each chat message from another player has a **Report** button
  (hidden on the player's own row and own messages, and on a message without a sender) that pushes the
  modal `ReportPlayerViewModel` / `ReportPlayerView` (Resources key `Social/ReportPlayer`) with the
  target; a chat report also carries the channel's join target as `channel_id` and the message id as
  `message_id`. The screen offers the fixed reasons `spam`, `harassment`, `cheating`,
  `offensive_name`, `other`, an optional note, and checks the server's byte bounds before sending. It
  calls the Nakama `report_player` RPC once through `NakamaReportPlayerClient`
  (`Assets/Scripts/DI/Moderation/`), the `IReportPlayerClient` adapter over `ReportPlayerRpc`
  (`Assets/Scripts/Nakama/Moderation/`), with the payload
  `{target_user_id, reason, note, channel_id, message_id}`. gRPC 3, 8 and 16 refusals become
  `ReportPlayerFailure.InvalidArgument`, `RateLimited` and `Unauthenticated`; an outage, a 5xx, a
  malformed reply or no session becomes `Unavailable`; a cancel stays a cancel. `MainSceneInstaller`
  registers the screen (`ScreenOptions.Modal`), `ReportPlayerRpc` and the adapter after the party block.
  `FriendsViewModel` and `SocialChatViewModel` now take `IReportPlayerClient` (for the player's own
  user id) and expose `Report` and `CanReport`. EditMode tests: `ReportPlayerViewModelTests`
  (`NDC.Tests.Editor.UI.Social.Report`), `NakamaReportPlayerClientTests`, `ReportPlayerRpcTests`, and new report cases in
  `FriendsViewModelTests` and `SocialChatViewModelTests` (`NDC.Tests.Editor.Social`). See
  `docs/UI-ARCHITECTURE.md` "Report-player screen".
- **PlayMode binding tests for the gameplay panel and the shop, and bind-once tests.** `Tests.Runtime.GameplayPanelViewBindingTests` binds `GameplayPanelView` over its enrolled UXML to a real ViewModel (captions follow the ViewModel, rows appear in the `ListView`, a row button runs the command with that row, `Unbind` leaves no live binding). `Tests.Runtime.ShopViewBindingTests` opens `ShopView` through the real `ScreenNavigator` with fake services (offers and bag lists, error text, the close command). `NDC.Tests.Runtime.asmdef` gains the references they need. EditMode `Tests.Editor.BindOnce.HudWorldBridgeBindOnceTests` and `Tests.Editor.BindOnce.GameplayPanelDriverBindOnceTests` assert that `HudWorldBridge` and `GameplayPanelDriver` bind their view to one ViewModel exactly once.
- **Android builds in `docs/BUILDS.md`.** Records `10-build-development.yml` `platform=Android`: run 51697055678
  (`environment=development`, failed at environment branch protection) and run 51697275609
  (`environment=cloud-test`, success, 63644324-byte APK zip, validation 9 of 9 checks, EditMode 3504/3505 passed,
  PlayMode 520/526 passed). The APK is an IL2CPP ARM64 build with managed stripping (ProjectSettings, not
  `BuildConfig`, decides the backend in this lane); no IL2CPP or stripping failure found. The signed Android
  release AAB (`11-build-release.yml`) is DEFERRED / HUMAN_REQUIRED: it needs a `main` or `release-*` branch plus
  a self-hosted `build-engine=local` runner named through `RUNNER_LABELS` (the Linux GameCI lane passes no
  keystore to Unity), a custom keystore on that runner, and `ANDROID_KEYSTORE_PASS` / `ANDROID_KEY_PASS`.
  Follow-ups listed: WebGL and Linux, `BuildConfig`
  Android overlay not applied by the game-ci builder, no device install yet.
- **`docs/BUILDS.md`.** A reusable build ledger: one row per recorded CI build with run id, head sha, result,
  artifact and size. First entries: `10-build-development.yml` `environment=cloud-test` `platform=Windows`
  (run 51690604219, success) and `11-build-release.yml` `platform=Windows` (run 51690609495, failed at
  environment protection, DEFERRED). It notes that a CI cloud-test build bakes no backend profile until the
  toolkit passes `-backendProfile`, and holds the "Boot against the cloud test stack" section (result PASS: the CI artifact reached IN WORLD against a scratch stack).
- **`docs/CI.md`.** Explains which workflow owns the real Unity test gate (`01-ci.yml`), that the ~2 s
  `CI / Unity Tests / All` check on docs-only PRs is the `01-ci-docs.yml` shim (same required context names,
  `echo` no-ops), where the EditMode/PlayMode counts are in the run log (`<test-run` lines), and that a
  topic branch proves its tests through its PR run. Records the HUMAN_REQUIRED upstream change: a test-only
  `workflow_dispatch` needs `unity-build-workflows` to accept platform `None`. Evidence: develop run
  51678482983, EditMode 3112/3112, PlayMode 520 passed of 526.
- **Party screen (MVVM).** `PartyViewModel`/`PartyView`/`PartyMemberRowView` on `com.cuvara.uitoolkit`
  (`Assets/Scripts/UI/Party/`, `Assets/UI/Party/`, Addressables key `Party`) create a party, join one by
  its party id, list its members in server order (leader and "you" marked, an "n/4" count) and leave it.
  The screen talks only to an `IPartyClient` seam and renders only the server's answer; the 4-member cap
  is a label, the server enforces it. A refusal shows the server's message on one line, an unreachable
  service a fixed line. `MainSceneInstaller` registers it next to the social screens (which are
  unchanged): `RegisterScreen<PartyViewModel, PartyView>(PartyView.AssetKey, ScreenOptions.Modal)`,
  `NakamaPartyClient` as `IPartyClient`, `PartyScreenToggle` as `IPartyScreenToggle`, and the new
  `PartySceneDriver` entry point, which toggles the screen on the **P** key unless a text field has focus
  or the navigator is busy. `NakamaPartyClient` (in `Assets/Scripts/DI/PartySceneDriver.cs`) adapts the
  one `PartyService`, so a party created from `-cuvara-party` is the one the screen shows, and maps
  `PartyException` to `PartyClientException(refused: true)` and `InvalidOperationException` to
  `PartyClientException(refused: false)`. See `docs/UI-ARCHITECTURE.md` "Party screen".
- **`PartyService` RPC seam, current-party tracking and tests.** `PartyService` now calls through an
  `IPartyRpc` seam (production `NakamaPartyRpc` over the Nakama session) and tracks the `Current` party
  with a `Changed` event and the caller's `UserId`. The `party_*` RPC names and JSON are unchanged
  (nakama-rpc contract). EditMode tests in `Assets/Tests/Editor/Party/` (assembly
  `NDC.Tests.Editor.Party`): `PartyServiceTests`, `NakamaPartyRpcTests`, `PartyViewModelTests`,
  `PartyScreenToggleTests`, `NakamaPartyClientTests` and `PartySceneDriverTests`.
- **Opt-in CloudTest of `PartyService` against a live Nakama.** `PartyServiceCloudTests` (category
  `CloudTest`) runs create, join, get and leave with two fresh device accounts. It reads the server only
  from `CUVARA_CLOUDTEST_NAKAMA_HOST`, `CUVARA_CLOUDTEST_NAKAMA_PORT` and `CUVARA_CLOUDTEST_NAKAMA_KEY`
  (optional `CUVARA_CLOUDTEST_NAKAMA_SCHEME`); without them it reports Ignored, so CI stays offline. Run it
  with `-runTests -testPlatform EditMode -testCategory CloudTest` (docs/UI-ARCHITECTURE.md "The CloudTest
  case").

- **Inventory screen (MVVM).** `InventoryViewModel`/`InventoryView`/`InventoryItemView` on
  `com.cuvara.uitoolkit` (`Assets/Scripts/UI/Inventory/`, `Assets/UI/Inventory/`, Addressables key
  `Inventory`) show the server's inventory view as a list with the selected item's details. Use (opcode 5,
  after a `ConfirmDialog`), Equip (3), Unequip (4) and Refresh (1) only send commands over
  `IGameplayCommandChannel` through `IInventoryService`; rows, counts and effects change only when the
  server's view arrives (ADR-10), and a refusal shows as a short line. There is no Drop: the gameplay
  protocol has no drop opcode. Presenter EditMode tests in `Assets/Tests/Editor/Inventory/`.
- **Inventory screen wiring in MainScene.** `MainSceneInstaller` registers
  `RegisterScreen<InventoryViewModel, InventoryView>(InventoryView.AssetKey, ScreenOptions.Modal)` next to
  the Shop, and `InventoryScreenToggle` as the new `IInventoryScreenToggle` seam. The **I** key in
  `GameplayPanelDriver.Tick()` now calls the toggle, which pops the inventory screen when it is on top of
  the navigator and otherwise pushes it; presses while the navigator is busy are skipped, and a failure is
  logged once and never thrown. Without the seam the driver keeps the gameplay panel's own inventory
  toggle. `InventoryScreenToggleTests` cover push, pop, busy skip, logging and the registration. See
  `docs/UI-ARCHITECTURE.md` "Inventory screen".
- **Character picker in MainScene (ADR-31).** After the Login screen and before the gateway token, the
  player now lists the account's roster, creates a character (name pre-checked by `CharacterNameRules`:
  trimmed, non-empty, at most 16 characters; the server applies the rest), deletes one after a
  `ConfirmDialog` (the roster entry only; the character's state stays on the game server) and plays the
  selected one. `CharacterPickerViewModel`/`CharacterPickerView` on `com.cuvara.uitoolkit` 0.12
  (`Assets/Scripts/UI/Characters/`, `Assets/UI/Characters/`, Addressables key `CharacterPicker`) talk to an
  `ICharacterRosterService` seam; `MainSceneInstaller.NakamaCharacterRosterService` implements it over
  `CharacterService` and words every roster failure for the player (`DescribeRosterFailure`: invalid name,
  roster full, not found, rate limited, concurrent change, no session, transport). `MainSceneInstaller`
  registers `CharacterPickerGate` (scene singleton), the adapter and
  `RegisterScreen<CharacterPickerViewModel, CharacterPickerView>(CharacterPickerView.AssetKey,
  ScreenOptions.None)`. `MainSessionDriver` shows the picker only on the interactive path (the Login screen
  authenticated) and only when no `-cuvara-character` / `CUVARA_CHARACTER` was given
  (`ShowsCharacterPicker`); it awaits the gate in the flow's character step and applies the choice through
  the same `ApplyCharacter` the automatic selection now uses (`CharacterSelectionState.CharacterId` and
  `NetworkClient.CharacterId` set to the same id, last-used PlayerPrefs written), logging
  `[DOTSNet] character picker: <picked|created|reusing> '<name>' (<id>)`. The automatic login (testlab,
  batchmode, harness, `-autoLogin`) and the flag path keep `CharacterSelection.Decide` and never show it; a
  Retry reuses the picked character without showing the picker again; a picker that cannot open falls back
  loudly to `CharacterSelection.Decide`. Existing `[DOTSNet]` marker lines are unchanged. EditMode tests:
  `CharacterPickerViewModelTests`, `CharacterNameRulesTests`, `CharacterPickerWiringTests`. See
  `docs/UI-ARCHITECTURE.md` "Character picker".

- **Account recovery in MainScene: "Secure your account" popup, HUD entry and "Recover your account"
  screen.** Both halves of recovery are now player-facing, MVVM on `com.cuvara.uitoolkit` 0.12 and on the
  scene's one navigator. An `IAccountService` seam (`Assets/Scripts/UI/Account/`) keeps the ViewModels free
  of Nakama types; `MainSceneInstaller.NakamaAccountService` implements it over `NakamaSessionService`
  (`HasSession`, `GetRecoveryEmailAsync`, `LinkEmailAsync`, `RecoverWithEmailAsync` with `create: false`)
  and maps every failure but a cancellation into `AccountException`/`AccountFailure` through
  `MapFailure` (400 invalid input, 401 wrong password on a recovery and no session otherwise, 404 unknown
  account, 409 email in use, 408/5xx/transport network). `SecureAccountViewModel`/`SecureAccountView`
  (Addressables key `SecureAccount`, `RegisterPopup`) loads the recovery email on open and links one;
  `AccountEntryViewModel`/`AccountEntryView` (key `AccountEntry`) is a "Secure account" button shown while
  a session exists, hosted by `MainSceneInstaller.AccountEntryPoint` as its own `UIDocument` on
  `Resources/GameplayPanelSettings` at sorting order 10 (below the navigator's 20; headless in batchmode
  and with one warning when the settings or layout are missing); `RecoverAccountViewModel`/
  `RecoverAccountView` (key `RecoverAccount`, `RegisterScreen` with `ScreenOptions.None`) recovers through
  `RecoverWithEmailAsync` only, completes the Login screen's `LoginGate` with `LoginMethod.Email` and pops
  both screens. `CredentialRules` validates before any request (email shape and 10 to 255 characters,
  password at least 8 per Nakama, at most 128 for new links); password fields are masked in UXML and code;
  no email or password is logged or put in an exception message. EditMode tests: `CredentialRulesTests`,
  `SecureAccountViewModelTests`, `AccountEntryViewModelTests`, `RecoverAccountViewModelTests`,
  `NakamaAccountServiceTests`. See `docs/ACCOUNT-RECOVERY.md`.

- **MainScene Login screen (MVVM) and the automatic-login rule.** A person who launches the player by hand
  now sees a Login screen before the gateway hop: "Play as guest" (device authentication) or "Sign in with
  email" (existing accounts only, `create: false`), plus a disabled "Forgot password / recover account" hook
  for the account-recovery task. `LoginViewModel`/`LoginView` on `com.cuvara.uitoolkit` 0.12
  (`Assets/Scripts/UI/Login/`, `Assets/UI/Login/`, Addressables key `Login`) are registered with
  `RegisterScreen<LoginViewModel, LoginView>(LoginView.AssetKey, ScreenOptions.None)` on the scene's one
  navigator; `NakamaLoginService` implements `ILoginService` over `NakamaSessionService`, and the screen's
  error line uses the session overlay's wording (`SessionFailureMapper.Describe`). `MainSessionDriver` waits
  on `LoginGate` for the choice, logs `[DOTSNet] login: waiting for the login screen` and
  `[DOTSNet] login: <Guest|Email> chosen`, and then runs the unchanged `MainSessionFlow` without a second
  device authentication, so an email login is never replaced by a guest one and the `Auth OK` / `IN WORLD`
  markers are unchanged. `LoginPolicy.ShouldAutoLogin` keeps the automatic device login, logged as
  `[DOTSNet] login: automatic (<reason>)`, for an explicit `-cuvara-auto-login` / `-autoLogin` /
  `CUVARA_AUTO_LOGIN` value, a testlab build, a batchmode player and an explicit device id (the
  multi-client harness), so testlab S01, `run-clients.sh` and `verify-multiclient.sh` need no change;
  `-cuvara-auto-login 0` shows the screen on purpose. A screen that cannot open falls back to the automatic
  login with an error line. EditMode tests: `LoginPolicyTests`, `LoginViewModelTests`, `LoginDriverTests`.
  See `docs/UI-ARCHITECTURE.md` "Login screen" and `docs/ACCOUNT-RECOVERY.md`.

- **TestLab screen capture (`-testlab-open-screens`, plan action `open_screen`).** In a player built with
  `CUVARA_TESTLAB`, the runner can push registered screens by asset key through `IScreenNavigator`
  (for example `Shop`), wait a frame, take a labelled screenshot (`shots/c<client>-<frame>-screen-<key>.png`)
  through the existing `Screenshot` path, and pop the screen on a later frame. The list starts after `InWorld`
  by default, or before authentication with `-testlab-open-screens-phase pre_auth`. A bad key or a failed
  push, capture or pop writes a `screen_error` event and is skipped; the run is not failed. Unused, S01 and
  the `[DOTSNet]` log lines are unchanged. A key may carry a string model (`Shop=<vendorId>`, or the
  `model` field of the `open_screen` action) and is then pushed with `PushAsync<TPresenter, string>(model)`;
  a screen that takes another model type, an empty model or an empty key is a `screen_error`. Without it
  the Shop screen failed with `id must not be empty`. The label stays `screen-<key>`, the model is not in the
  file name. See `docs/TESTLAB.md`, "Screen capture".

- **EditMode guard for the Penpot bridge output.** `PenpotBridgeUxmlTests` (`Assets/Tests/Editor/PenpotBridge/`)
  loads each `Assets/UI/PenpotTest/<Screen>/<Screen>.uxml` (MainMenu, UseConfirm, Inventory, KitchenSinkSupported,
  CrossfadeDemo), clones it, and asserts that every element named by the screen's `*.bindings.g.cs`
  `Require<T>` calls exists with a compatible type and that every `<Style src>` and USS `url(...)` (sprites,
  fonts) resolves. A folder guard fails when a screen is added without a case.
- **Social client wiring (chat, friends, guild, matchmaking).** The root scope registers
  `SocialService` (owns the Netcode `NakamaSocialClient` per login generation, reconnects on a new
  login), `SharedChatFilter` and `MatchEnterWorldBridge`; `MainSceneScope` registers the chat,
  friends and guild screens, transient `IChatService`/`IFriendsService`/`IGuildService` facades and
  `SocialSceneDriver` (keys `T`, `F`, `G`). The chat filter binds `IChatFilter` to Shared.GameLogic
  `ChatHooks.Filter` and is advisory: the server hook filters again (ADR-37). A `MatchFound` is
  bridged to the existing `NetworkClient.ConnectToDungeonAsync` with `party_id` `m:<match id>`.
  The screens are `com.cuvara.uitoolkit` 0.12 MVVM (`NDC.Scripts.UI.Social`). EditMode tests in
  `NDC.Tests.Editor.Social`. Chat shortcuts are ignored while a UI Toolkit text field has focus.
  Chat leaves its zone channel when closed and logs and swallows leave failures. Social reconnects
  safely after a failed connect, close, or new login generation, with EditMode coverage for each
  path. A connect that completes or fails synchronously reports its real error, social
  reconnects after the Nakama session expires and is restored, and the match-to-world bridge
  cancels a pending enter only on disposal. The `Social/SocialChat`, `Social/SocialFriends` and
  `Social/SocialGuild` UXML keys are registered in the `Default Local Group` Addressables group.
  Automatic expiry restore also reads session tokens from shared `PlayerPrefs`, so a multi-client
  run on one machine can restore another instance's most recently saved identity after expiry; use
  per-instance device/session isolation for multi-client runs. A Nakama session without a
  non-empty `game` variable now reads as the default game id `cuvara` (ADR-33) in `SocialService`
  and the zone chat opener, instead of throwing on every 5 s reconnect retry. See `docs/SOCIAL.md`.

- **The client advertises the engine contract it was built with.** `ClientRootInstaller` sets
  `NetworkSettings.EngineContract` to `Shared.GameLogic.SglIdentity.EngineContract` next to `SglId`, so the
  `enter_world` request carries it and the gateway can refuse a server that does not serve it
  (`engine_contract_mismatch`). It is read from the pinned package, never configured. EditMode test:
  `ContainerResolutionTests.NetworkSettings_AdvertiseTheEngineContractTheClientWasCompiledWith`.

- **`cloud-test` profile pins the stack's SGL id.** `BuildConfig/cloud-test.json` sets `backend.expectedSglId`
  to `sgl1-sha256:76940bea4dde2f61688823d5b1fa0333d298b3364f786f425eb87de757f896b5` (Shared.GameLogic
  sgl-v0.10.0, which the cloud test VM now runs), so a cloud-test build fails early when the client pin
  and the stack drift apart.
- **`docs/SGL-PIN.md`, the customer guide to pinning the Shared.GameLogic of a release.** It explains
  why client and stack must compile the same SGL, where the package lives and how `SglIdentity.cs`
  is regenerated (`SglTools/sgl-identity.py --sgl-dir <package dir> --write`; the offline build refuses
  a stale one with `SGL_ID_STALE`), the `Build.client_pin` pin line of hosting-platform API 0.4.0 (tag
  pin, SHA pin, never a branch) and how to apply it to `manifest.json` and `packages-lock.json`, and
  the three id checks: build time (`backend.expectedSglId` / `-expectedSglId`), join time
  (`sgl_version_mismatch`, `GAMESERVER_REQUIRE_SGL_ID`, `GAMESERVER_SGL_MISMATCH`) and stack side
  (`io.cuvara.sgl.id`, `/status` `sgl.*`), with a troubleshooting table. Linked from `README.md` and `docs/BACKEND-PROFILE.md`.

- **Build-time Shared.GameLogic id gate.** `SglIdentityBuildCheck` fails a build whose compiled-in
  `SglIdentity.Id` differs from the id the target stack runs, instead of shipping a player that
  every join refuses with `sgl_version_mismatch`. The expected id comes from
  `backend.expectedSglId` in the selected `BuildConfig` profile (`sgl1-sha256:` + 64 lowercase hex;
  empty or absent skips with one log line) or from `-expectedSglId <id>`, which wins and lets CI
  pass the stack's id without editing JSON. `PlayerBuilder` runs it before `BuildPlayer`, and
  `IPreprocessBuildWithReport` covers other build paths. A mismatch or malformed id throws
  `BuildFailedException` naming both ids, the profile file, `SglIdentity.Version` and the fix
  (move the `com.rpgmmo.shared-gamelogic` pin in manifest and lock to the stack release's pin
  line). `BackendProfileBaker` accepts and validates the key but does not bake it. `cloud-test`
  leaves the key out until the VM's game server reports `sgl.id` in `/status`. EditMode tests:
  `SglIdentityBuildCheckTests`, `BackendProfileTests`. See `docs/BACKEND-PROFILE.md`.

- **The client advertises the Shared.GameLogic it was built with, and tells the player to update
  when the server refuses it.** `ClientRootInstaller` sets `NetworkSettings.SglId` to
  `Shared.GameLogic.SglIdentity.Id`, so every join carries the id of the simulation code this player
  was compiled with and cannot claim another. A game server that checks it refuses a different build
  with `sgl_version_mismatch`; the overlay then reads "Your game version is out of date. Please
  update your client." and offers no Retry (asking again can never succeed, and Netcode does not
  retry it either). The mapping lives in `SessionFailureMapper` (`NDC.Scripts.DI`), which
  `SessionRecovery` takes as a delegate, so `NDC.Scripts.Session` keeps zero references. It also
  unwraps a reconnect that ended on the refusal. Both ids are logged once, at error level, as
  `[DOTSNet] SGL version mismatch: client=<id> server=<id>`; no existing `[DOTSNet]` marker line
  changes. EditMode tests: `SessionFailureMapperTests`, and
  `ContainerResolutionTests.NetworkSettings_AdvertiseTheSharedGameLogicTheClientWasCompiledWith`.
  `docs/SESSION-RECOVERY.md` does not describe the mapping yet.

- **`cloud-test` overlay targets the cloud test VM.** `BuildConfig/cloud-test.json` now points at
  `16.178.84.194` (gateway `8000/tcp` with TLS, Nakama `https` `7350`, sealed gameplay) instead of
  `.invalid` placeholders. The pins `gateway.pem` and `nakama.pem` stay uncommitted.
  `BackendProfileTests` now assert the overlay has no `.invalid` host and the expected scheme, TLS
  and sealed values. `docs/BACKEND-PROFILE.md` explains where the pins come from (the VM's public
  `tls.crt`, never `tls.key`), that the Nakama server key is injected through
  `CUVARA_BUILD_NAKAMA_KEY`, and that a certificate rotation means re-injecting both pins.

- **Baked backend profile.** A build can ship default backend settings (gateway and Nakama
  address, map id, gateway TLS, certificate pin file names, sealing) so a cloud test player starts
  aimed at its backend. Selection order is now flags > `CUVARA_*` environment > `backend.env` >
  baked profile > loopback defaults; nothing changes when no profile is present. The profile can
  only turn TLS and sealing on, and there is no accept-any-certificate mode. `PlayerBuilder` bakes
  one with `-backendProfile <environment>` (fallback `BUILD_BACKEND_PROFILE`) from the `backend.*`
  metadata of a `BuildConfig` overlay, and deletes the generated resource after the build. The
  Nakama server key and transport key come only from the build-time variables
  `CUVARA_BUILD_NAKAMA_KEY` and `CUVARA_BUILD_TRANSPORT_KEY`, never from git. New overlay
  `BuildConfig/cloud-test.json` uses `.invalid` placeholder hosts that the baker refuses until
  they are replaced. EditMode tests: `BackendCommandLineTests`, `BackendProfileTests`. Docs:
  `docs/BACKEND-PROFILE.md`.

- **Remote Addressables content build (ADR-34 decision 11).** `.github/workflows/30-content-build.yml`
  is a dispatch-only workflow. It builds remote Addressables content for one target (`new`, or `update`
  against the previous version's `addressables_content_state.bin`) through
  `Cuvara.ContentBuild.ContentBuildRunner.Run` and keeps the output as a 90-day artifact. With
  `publish: true` it uploads the output to object storage under `content/<game>/<version>/<BuildTarget>/`,
  and uploads `manifest.json` last. Publishing refuses to overwrite, and versions are immutable with no
  copy-forward. `ContentManifestWriter` emits every addressable key with its labels in the hub's
  `cuvara.addressables-manifest/1` format: unique keys, ordinal order, byte-stable output, hub limits
  enforced. Storage access uses the secrets `CONTENT_STORAGE_ACCESS_KEY_ID`/`CONTENT_STORAGE_SECRET_ACCESS_KEY`
  (the MinIO uploader identity) and the variables `CONTENT_STORAGE_ENDPOINT`, `CONTENT_STORAGE_BUCKET`
  and `ASSET_PUBLIC_BASE_URL`. The workflow references them by name only. EditMode tests:
  `Cuvara.ContentBuild.Tests.Editor` (filter `ContentBuild`). Docs: `docs/CONTENT-BUILD.md` (new) and
  the CLAUDE.md CI/CD section.

  **Not done yet.** The build fails clearly until the HUMAN_REQUIRED Remote Addressables Editor steps
  in `docs/ECONOMY.md` are done. An installed client cannot move to a new content version until a
  runtime-evaluated catalog load path exists. AC10 (a new drop model visible in the hub and loading in
  an installed client) is an owner review step, described in `docs/CONTENT-BUILD.md`. The workflow
  calls `game-ci/unity-builder` directly, because the `unity-build-workflows` reusable workflows cannot
  pass the runner's arguments without a submodule change (a pin-bump follow-up).

- **Client economy (ADR-34).** The client reads the server-owned economy and sends intents only:
  - **Catalog and resources.** `ResourceService` reads the live catalog from the game server's `/content`
    (`GameServerCatalogSource`, `?hash=` with 304). `NakamaCatalogSource` (`catalog_get`) is also available.
    The catalog is refetched when push 102 `CatalogVersionChanged` names another version or hash. Account
    balances come from the Nakama wallet (`NakamaWalletSource`), and character balances and bag rows from
    push 101 `ResourcesChanged`, de-duplicated by `operation_id`. `Changed` is raised only from the
    main-thread `Pump()`.
  - **Currency HUD.** A HUD built from the catalog's HUD-visible currencies, with no hard-coded gold. It
    attaches to the existing `game-hud` element without changing `HudView.uxml`.
  - **Shop.** `ShopService` sends opcodes 6/7/8 (`ShopList`/`Buy`/`Sell`) carrying ids only, beside
    `InventoryService` on one shared command channel. A UI Toolkit modal shop (`Assets/UI/Shop/Shop.uxml`,
    Addressables key `Shop`) opens within a vendor point's interaction radius. Vendor points come from the
    game server's `/content` `vendor_points`; the repeatable `-cuvara-vendor-point map_id,point_id,vendor_id,x,y,z`
    flag is a dev override (see Changed).
  - **Localization.** Catalog text follows the device locale, falling back to the language prefix and then
    the catalog's default locale.
  - **Asset cache.** A hash-keyed on-device 2D cache under `persistentDataPath/asset-cache/<sha256>`: a
    placeholder until loaded, sha256 checked before use and before writing, a corrupt file deleted and
    re-downloaded, and failed downloads retried with backoff (and again later in the session, see Fixed).
  - **Purchases.** `PurchaseService` runs purchases on `IIapServices` and calls `purchase_validate` once
    per transaction id (in-flight calls share one attempt, and a retry reuses the exact receipt). It then
    applies the returned balances and re-reads the wallet. Only `DummyIapServices` supplies a receipt, and
    `com.unity.purchasing` stays absent. Purchase state lives for the MainScene scope.
  - **Visuals.** `AddressableAssetLoader.LoadVisualAsync` loads catalog visuals by visual key and falls
    back to the generic `visual-placeholder`.

  The new `NDC.Scripts.Nakama.Economy` assembly holds the Nakama side. VContainer registrations are in
  `ClientRootInstaller`/`MainSceneInstaller`. EditMode tests cover the parser, locale fallback, resource,
  shop, shop screen, HUD, asset cache, Nakama sources, purchase, visual placeholder, vendor flag and
  container resolution, using `FakeNakamaHttp`. Docs are `docs/ECONOMY.md` (new) and `docs/HUD-BRIDGE.md`
  §"Currency HUD".

  **Not done yet: Editor steps under the human gate `unity-asset-edit`.** Turn the remote catalog on, add a
  `RemoteVisuals` group, add a `visual-placeholder` prefab and enroll `Shop.uxml` at key `Shop`. Until then
  the shop screen cannot load and a missing visual loads nothing. Play Mode buy/sell against a local
  backend is also still to be recorded as owner evidence.

- **TestLab `frames.csv` per-frame GC, main-thread and memory columns (UCF F-21, step 1).** Four
  columns are appended after `scenario_t`: `gc_alloc_b` (Profiler "GC Allocated In Frame"),
  `gc_count` (cumulative `GC.CollectionCount(0)`; the analyzer takes deltas), `main_ms` (Profiler
  "Main Thread" frame time, empty where the counter is unavailable) and `used_mb` ("Total Used
  Memory"). The runner-owned `FrameCsv` reuses its `StringBuilder` and numeric buffer, so only the
  final row string allocates (bounded by row length * 2 + 64 bytes) before going through the existing
  `BackgroundFileWriter`. `delivery.csv` is unchanged: per-snapshot receive timestamps wait for the
  netcode diagnostics hook.

- **Penpot bridge test screens (`Assets/UI/PenpotTest/`).** Five screens generated from approved Penpot
  boards by the private penpot-uitoolkit-bridge tool (MainMenu, Inventory, UseConfirm,
  KitchenSinkSupported, CrossfadeDemo: UXML, USS, `*.bindings.g.cs`, `flow.json`, motion presets, 9-slice
  art with `.slice.json` sidecars, Source Sans Pro font assets, `rpg-tokens.uss`), the bridge profile
  (`penpot-bridge.profile.yaml`, art source path relative) and the preview scene `PenpotPreview.unity`,
  which plays the prototype with `Cuvara.UIToolkit.Prototype.PrototypeRunner`. Nothing here depends on
  the bridge package: it stays a local `file:` development dependency and is not in the committed
  manifest. `ProjectSettings/CuvaraSlicedArtSettings.json` enables the uitoolkit `SlicedArtImporter` for
  `Assets/UI/PenpotTest/Art/` only (9-slice borders and pixel-exact import settings from the sidecars).
  The preview scene also holds `PenpotPrototypeEditorHost` (Editor-only, from the local bridge package),
  which fills lists with the designer's sample items; without the bridge's `file:` package that
  component is a missing script and the lists stay empty, while the runner still plays the prototype.
  The scene is not in the build settings.

### Changed

- **`com.cuvara.uitoolkit` v0.13.0 -> v0.14.0.** Manifest and lock both move; the lock is what resolves. v0.14.0 adds the opt-in `[ObservableProperty]` / `[UICommand]` source generator (shipped as an analyzer DLL; the LoadingFlow sample uses it); its dependencies are unchanged. The client does not adopt the generator, so no client code change. The `0.12` version mentions in UI doc comments and docs are dropped.
- **`com.cuvara.uitoolkit` v0.12.0 -> v0.13.0.** Manifest and lock both move; the lock is what resolves. v0.13.0 removes the MVP presenter bases (`BaseUIToolkit*Presenter*`, the presenter item adapters) and renames `IUIToolkitScreenPresenter` to `IUIToolkitScreen`; the client already uses MVVM, so no client code change was needed. Docs: MVP guidance is removed from `docs/UI-ARCHITECTURE.md` and `docs/SESSION-RECOVERY.md`, and two test comments name the ViewModel.
- **The Login screen's "Forgot password / recover account" button is enabled.** `LoginViewModel.Recover`
  was a command that could never execute; it now pushes the "Recover your account" screen while the Login
  screen is idle (`LoginViewModelTests` updated). `docs/ACCOUNT-RECOVERY.md` describes the shipped flow,
  validation rules, error mapping and the no-credential-logging rule in place of "What is still missing".

- **`com.cuvara.netcode` v0.54.0 -> v0.56.0**, DOTS Sample recopied from the tag (`.sample-source` updated; no sample
  file differed from v0.54.0). Manifest and lock both move; the lock is what resolves. v0.55.0 adds the
  `ConnectionProfile` asset, `NetworkSettings.ApplyProfile` and the Quickstart sample; v0.56.0 adds the transport-neutral
  social client (`Cuvara.Netcode.Social`, ADR-37: chat, friends, guilds, matchmaking) and its Nakama services. No wire
  change (`WireProtocolVersion` stays 3).
- **`com.rpgmmo.shared-gamelogic` sgl-v0.11.0 -> sgl-v0.14.0** (s10 analytics export, ADR 0004 F1 client leg; tag
  commit `763e2c15`). Manifest and lock both move; the lock is what resolves. The release passes through 0.12.0
  (client chat filter), 0.13.0 (customer command hooks, custom content fields) and 0.14.0 (engine contract 0.3 -> 0.4;
  adds `EngineHooks/AnalyticsHooks`, `CustomEventData` and `AnalyticsRejectReason`). All of it is additive and golden
  vectors are unchanged. The client never sets `AnalyticsHooks.Sink`, so `AnalyticsHooks.Emit` would return `NoSink`
  on it, and no client code calls `Emit`. The client now advertises engine contract 0.4 through
  `SglIdentity.EngineContract`. This pin is the floor for the other client runs: `s9-social-client` (pins
  `sgl-v0.13.0` before merging develop, now `sgl-v0.14.0`) and `s14-client-mvp` must not lower it when they merge; keep `sgl-v0.14.0`.
  `BuildConfig/cloud-test.json` `backend.expectedSglId` is not moved here and must be refreshed together with the
  cloud test stack before a cloud-test build.

- **`com.cuvara.netcode` v0.53.0 -> v0.54.0**, DOTS Sample recopied from the tag (`.sample-source` updated; no sample
  file differed from v0.53.0). Manifest and lock both move; the lock is what resolves. v0.54.0 adds the gateway
  SGL/engine-contract check (`NetworkSettings.EngineContract`, `NetworkException.Refusal`, `IsEngineContractMismatch`,
  `KickReasons.EngineContractMismatch`) and the typed command API (ADR-36), which is additive.
- **`com.rpgmmo.shared-gamelogic` sgl-v0.10.0 -> sgl-v0.11.0**. Manifest and lock both move; the lock is what resolves.
  sgl-v0.11.0 adds `SglIdentity.EngineContract` (`MAJOR.MINOR`), which the client now sends at join.
- **`SessionFailureMapper` words both build-compatibility refusals.** `engine_contract_mismatch` (raised by the
  gateway at `enter_world`) and `sgl_version_mismatch` (now also raised by the gateway, not only the game server)
  show the same short text, "Your game version is out of date. Please update your client.", with no Retry. The
  error log line names both builds: `[DOTSNet] SGL version mismatch: client=<id> server=<id>` or
  `[DOTSNet] Engine contract mismatch: client=<MAJOR.MINOR> server=<MAJOR.MINOR> (client SGL id <id>)`; a missing
  value reads `(none)`. New `FindBuildMismatch` and `FormatMismatch`; `FindSglMismatch`, `LogSglMismatch` and
  `FormatSglMismatch` keep their names, and `LogSglMismatch` now also logs the engine contract line. EditMode tests:
  `SessionFailureMapperTests`.
- **`com.cuvara.uitoolkit` v0.10.0 → v0.12.0**. Manifest and lock both move; the lock is what resolves.
  0.11.0 only added samples and docs; 0.12.0 makes MVVM the primary screen pattern
  (`BaseScreenViewModel`, `BaseBindableView`, `ViewBindings`, `UICommand`, `BindableList`) and marks the MVP
  presenter bases obsolete (removal in 0.13).
- **Shop, gameplay panel and HUD moved from MVP to MVVM** (`docs/UI-ARCHITECTURE.md`).
  - Shop: `ShopViewModel : BaseScreenViewModel<string>` replaces `ShopPresenter` and `ShopController`
    (offers and bag as `BindableList<ShopRow>`, `Error`, `Buy` / `Sell` / `Close` commands); `ShopView`
    binds them and `ShopRowView` renders each row. Registered as `RegisterScreen<ShopViewModel, ShopView>`;
    `EconomySceneDriver` opens it with `PushAsync<ShopViewModel, string>`. `IShopView` is gone.
  - Gameplay panel: `GameplayPanelViewModel` absorbs `GameplayPanelPresenter` (rows as
    `BindableList<InventoryRow>`, Equip / Unequip / Use / Pickup / Refresh commands); `GameplayPanelView`
    and the new `InventoryRowView` bind them, and `GameplayPanelDriver` calls `view.Bind(viewModel)`.
    `IGameplayPanelView` is gone.
  - HUD: `HudView` derives `BaseBindableView<HudViewModel>`; the ECS sink is `HudSink` (was
    `HudPresenter`), which writes the ViewModel and no longer touches the view. `IHudView` is gone.
  - Tests follow: `ShopScreenTests` and `InventoryTests` drive the ViewModels, `HudSinkTests` replaces
    `HudPresenterTests`, `ContainerResolutionTests` resolves `ShopViewModel`.

- **`com.rpgmmo.shared-gamelogic` sgl-v0.9.0 → sgl-v0.10.0**. Manifest and lock both move; the lock is what resolves. sgl-v0.10.0 is additive (a new `EngineHooks` namespace only) and changes nothing the client calls.
- **`com.cuvara.netcode` v0.52.0 → v0.53.0**. Manifest and lock both move; the lock is what resolves.
  v0.53.0 puts `sgl_id` in the join handshake (`NetworkSettings.SglId`) and names the server's
  `sgl_version_mismatch` refusal (`NetworkException.IsSglVersionMismatch`, `ClientSglId`,
  `ServerSglId`; never retried). The wire protocol version is unchanged, and an empty `SglId` sends
  the same bytes as v0.52.0. The DOTS Sample copy is re-synced to the new tag.

- **`com.rpgmmo.shared-gamelogic` sgl-v0.8.0 → sgl-v0.9.0**. Manifest and lock both move. sgl-v0.9.0
  adds `SglIdentity` (`Id`, `Version`), the content id of the Shared.GameLogic sources; golden
  vectors are unchanged.

- **`com.cuvara.dots` v0.34.0 → v0.35.0**. Manifest and lock both move; the lock is what resolves.
  v0.35.0 removes the package's managed components and makes the `*Reference` types structs. The
  Cuvara DOTS Phase B Showcase sample is re-imported at 0.35.0, replacing the 0.29.0 import, because
  `GetComponentObject<ViewOverlayBuffer>` no longer finds the buffer there. Client code needs no change:
  it only queries the `*Reference` types.

- **`unity-build-workflows` submodule `734f4fa` → `2e535fa`** (tag v7.1.2 on `main`). The reusable-workflow
  refs in `.github/workflows/` stay on `@v7`, which now points at the same commit.

- Unity 6000.6 client compatibility: reject Android x86_64 ABI requests with guidance to use an arm64 emulator image or an older Editor, and use the unsorted `FindObjectsByType<UIDocument>()` overload.

- **`com.cuvara.netcode` v0.50.0 → v0.52.0:** v0.51.0 adds client diagnostics and fixes metric counter baselines across sessions, while v0.52.0 raises the Unity minimum to 6000.6 and updates dependencies.
- **`com.cuvara.dots` v0.33.0 → v0.34.0:** moves to Unity 6000.6 and the Entities 6.6 package line.
- **`com.cuvara.uitoolkit` v0.9.0 → v0.10.0:** moves to Unity 6000.6 and updates UniTask and VContainer pins.
- `Assets/Samples/Netcode/DOTS Sample` is recopied byte for byte from Netcode v0.52.0's `Samples~/DOTSSample` (`.sample-source` updated). Plan `unity-6000-6`, task `client-pins`.
- **Unity 6000.6.7f1 upgrade: third-party pins and the compile report (plan `unity-6000-6`, in
  progress).** The client moves to the oldest upstream releases that build on 6000.6. These are UniTask
  2.5.11, R3 1.3.1 (now a direct dependency), MessagePipe and MessagePipe.VContainer 1.8.2, and VContainer
  `#1.18.0`. `Packages/manifest.json` and `packages-lock.json` are moved together. The `com.gdk.core`
  submodule points at `1ecd3dcf`, two local fixes on branch `chore/unity-6000.6.7f1`: `ee2d449f` for the
  Odin Inspector and OSA editor APIs that 6000.6 changed, and `1ecd3dcf` for `GetInstanceID` ->
  `GetEntityId` in `SoundManager.cs` and OSA `ScrollbarFixer8.cs`. The owner still needs to push that
  branch to the GameFoundation remote. `com.gdk.3rd` stays at `d00fc97`.
  `docs/plans/unity-6000-6/compile-report.md` records the 6000.6.7f1 batch compile:
  - Run 2 (current): **0 `error CS`**. All 251 assemblies compile (34 compiled, 217 up to date) and none
    is blocked. This covers every third-party assembly, the three Cuvara packages and all 30 of the
    client's own assemblies, so the error list is complete.
  - Run 1 found one error, `CS0619` `GetInstanceID` at `com.gdk.core`
    `Scripts/Utilities/SoundManager/SoundManager.cs:461`. It blocked 32 assemblies, 8 of them the
    client's own. `1ecd3dcf` fixed it.
  - 17 distinct `warning CS` remain, mostly 6000.6 deprecations (`FindObjectOfType`,
    `FindObjectsSortMode`, `AssetDatabase.ImportPackage`, `AndroidArchitecture.X86_64`).

  `ProjectVersion.txt` is moved by a later task of the same plan.

- **Unity editor 6000.3.9f1 → 6000.6.7f1: docs and CI notes (plan `unity-6000-6`, task
  `client-6000-6`).** Every Unity version mention of the client now says 6000.6.7f1: the Project
  Overview, the two `Unity.exe` command lines and the Key Libraries table in `CLAUDE.md`
  (Entities, Entities.Graphics, Unity.Physics and Collections 6.6.0, Burst 2.0.0, Mathematics 1.4.0,
  URP 17.6.0, as `Packages/manifest.json` pins them), README "Unity version",
  `docs/CONTENT-BUILD.md`, `docs/DEVICE-BENCHMARK.md` and the `template-init.yml` checklist. Two
  facts first verified on 6000.3.9f1 were checked again on the installed 6000.6.7f1 binaries, and
  each doc now says what was checked:
  - `docs/DEVICE-BENCHMARK.md`: every profiler counter name is in the development
    `UnityPlayer.dll`, and `GC Collect Count` is still absent. The release player has neither GC
    allocation counter.
  - `docs/UI-ARCHITECTURE.md`: `VisualElement` still does not derive from `UnityEngine.Object`.

  `docs/plans/unity-6000-6/ci-notes.md` lists the owner's CI steps (the `UNITY_VERSION` variable,
  licence rotation, Docker image tags, `game-ci` shared memory, the toolkit submodule) with the
  evidence for each.

  - `AssetCacheTests` (9 EditMode failures in the first full 6000.6 run) now run UniTask's
    Update runners themselves through `PlayerLoop.GetCurrentPlayerLoop()`, so they no longer
    wait on the editor tick. The tests were sound, and so was `AssetCache`. The editor tick is
    UniTask's `EditorApplication.update` hook, and it does nothing while
    `EditorApplication.isCompiling` is true. On 6000.6 the Unity MCP package re-imports the
    `Assets/Plugins/NuGet` DLLs at every editor start, which requests a script compile. When
    `-runTests` locks assembly reloads first, that compile cannot finish, so `isCompiling` stays
    true for the whole run.
  - `Assets/Settings/Mobile_RPAsset.asset` and `PC_RPAsset.asset` are re-serialized by the Editor
    into the 6000.6 URP format (`k_AssetVersion` 13), through the new
    `Cuvara.Maintenance.AssetReserializer.Reserialize` batchmode method
    (`-reserializePaths "a;b"`, `Assets/Editor/Maintenance`).

- **Vendor points come from the game server's `/content` (ADR-34, economy follow-up).**
  `GameContentCatalog` parses the document's `vendor_points` key (`{ map_id, id, vendor_id, position, interaction_radius }`,
  added server-side by gs-followups); a malformed entry is skipped with a warning.
  `ConfiguredVendorPointSource` serves the current map's content points, cached per catalog and map, and
  `VendorProximity` uses each point's `interaction_radius` (`IVendorPointRadiusSource`).
  `-cuvara-vendor-point` stays as a **dev override**: for each map it names, its points replace that map's
  content points. A malformed flag value or a duplicate point is now logged as an error and ignored, and
  the other flags still apply, instead of throwing a `FormatException` that stopped the player.
  Limitation: the `/content` origin is fixed per process, so after a portal transfer to another game
  server the vendor points (and the catalog) still come from the configured origin. Tests:
  `ConfiguredVendorPointSourceTests`, `GameContentDocumentTests`. Docs: `docs/ECONOMY.md` §"Vendor points
  from `/content`".

- **`/content` is downloaded once and shared.** `GameServerCatalogSource` no longer issues its own request:
  it reads the document through `GameContentService.GetDocumentAsync`, the one fetch seam (`IFetcher`), so
  the first load fetches `/content` once for content definitions, the economy catalog and vendor points.
  A refresh with the held hash sends `?hash=` and a 304 changes nothing; a 200 updates all three. A held
  catalog hash no longer suppresses the session (join) refresh, so a catalog published while the client
  was disconnected is picked up. Test: `GameContentDocumentTests`.

- **`com.unity.nuget.newtonsoft-json` is pinned at 3.2.2 as a direct dependency** in `manifest.json`
  and `packages-lock.json` (lock `depth` 1 -> 0). The economy's Nakama sources use Newtonsoft directly
  and it previously arrived only transitively. 3.2.2 is the version the lock already resolved (its
  dependents request 3.2.1), so resolution does not change.

- **`com.rpgmmo.shared-gamelogic` sgl-v0.7.0 -> sgl-v0.8.0** in the manifest and lock, bringing the economy catalog types described in ADR-34 to the client.

- **`com.cuvara.uitoolkit` v0.7.2 → v0.9.0.** Manifest and lock both move; the lock is what resolves
  (`hash` = tag commit `05a3ec3`). 0.8.0 adds the theme service (`RootUIDocument.applyTheme`, on by
  default; the built-in dialog, toast and scrim are styled by `cuvara-*` classes with the old values as
  defaults), Screen Creator "Existing UXML" and the gated Figma assemblies; 0.9.0 adds the
  `Cuvara.UIToolkit.Prototype` runner (`flow.json` v1), the `Cuvara.UIToolkit.Motion` helpers, the opt-in
  sliced-art importer and the UI import checker. No public API was removed (MIGRATION-0.8); no client
  code change was needed.

### Fixed

- **Stale comment in `Assets/BuildScripts/Editor/PlayerBuilder.cs`** said an unset `ANDROID_ABIS` keeps "arm64 only";
  the project now targets ARMv7 + ARM64 (#202). Comment only, no code change.
- **`HudEcsBootstrap.Uninstall` left the destroyed HUD systems in their groups' update lists.** `World.DestroySystem` /
  `DestroySystemManaged` do not remove a system from its parent `ComponentSystemGroup`, so the next `SortSystems` of
  `SimulationSystemGroup` resolved the destroyed `HudStateSystem` handle and threw a `NullReferenceException` in
  `ComponentSystemGroup.GenerateMasterUpdateList` (PR #200 01-ci run 51794128670,
  `HudWorldBridgeBindOnceTests.Install_AfterTeardown_BindsOneFreshView`). The same defect broke a MainScene reload in
  the long-lived default world. `Uninstall` now calls `RemoveSystemFromUpdateList` and `SortSystems` on
  `SimulationSystemGroup` / `PresentationSystemGroup` (skipped when absent) before destroying each system.
- **`CountingInventory` in `GameplayPanelDriverBindOnceTests` now models real event remove semantics.** The fake
  kept a hand counter that went negative when `Dispose` removed a handler that was never added, so
  `Dispose_ReleasesTheBinding_AndAStartAfterItBindsNothing` failed with `Expected: 0 But was: -1` (run 51794128670).
  `Subscribers` is now derived from the delegate (`GetInvocationList().Length`), like a real `event`, where removing an
  absent handler is a no-op (commit f4401d7). Test-only change, no production code.
- **`HudWorldBridge` and `GameplayPanelDriver` can no longer bind a second view.** `HudWorldBridge.Install` is a no-op while a view exists, and `GameplayPanelDriver.Start` runs once (and not after `Dispose`), so a re-entered call cannot leave a second view bound to a second ViewModel or leak the first one's inventory subscription.
- **Party refusals from the server are reported as refusals.** A Nakama `ApiResponseException` with a 4xx
  status (party full, no such party, already in a party) used to reach `PartyService` callers as an
  `InvalidOperationException`, the type that means "the call never got an answer", so a game rule read
  like an outage. `NakamaPartyRpc` now throws `PartyException` (carrying the gRPC status code) for it; a
  network error (status -1) or a 5xx stays `InvalidOperationException`, and so do 401 (expired or
  rejected session), 408 (request timeout) and 429 (rate limit): none of them is a game rule, and all
  three are worth retrying. The party screen shows only the server's own refusal text
  (`PartyException.ServerMessage`, passed on as `PartyClientException.ServerMessage`), never the RPC
  name or status codes, and `The party request was refused.` when the server sent none; the
  diagnostic message goes to the log as a warning.
- **The Shop screen UXML is now addressable.** `Assets/UI/Shop/Shop.uxml` had no Addressables entry (a
  defect already on `develop`), so pushing the Shop screen, from the in-game vendor or from the TestLab
  screen capture, failed with `KeyNotFoundException: Addressables failed for key 'Shop'`. The entry
  (address `Shop`, the `ShopView.AssetKey`) is now in `Default Local Group`.

- **TestLab BinderProbe now resolves `DotsWorldBridge` from its compiled type.** The old
  `NDC.Scripts.DI` assembly-qualified lookup stopped finding the bridge after it moved to
  `NDC.Scripts.Integration.Dots`, so the render tick fell back to the ECS clock. The probe now
  emits one unavailable warning, records `render_clock_unavailable` in `summary.json`, and has an
  EditMode guard for the private `WorldViewBinder` field.

- **A batchmode open no longer leaves Editor-written `.meta` files behind.** The seven
  `Assets/UI/PenpotTest/Art/*.png.meta` files are committed as the Unity 6000.6.7f1 texture importer writes
  them, so opening the project leaves the working tree clean for them and the Unity MCP package's recompile
  no longer races `-runTests`. Two consecutive batchmode opens produced byte-identical files. The
  `Assets/Plugins/NuGet/*.dll.meta` files needed no change: in both opens they already matched what the MCP
  package's `NuGetPluginConfigurator` expects, it reconfigured no DLL, and they did not flip between opens.

- **Economy CI failures found by the first Unity compile.** `using Nakama;` inside
  `Scripts.Nakama.Economy` bound to `Scripts.Nakama` (now `global::Nakama`); the editor tests reference
  `Newtonsoft.Json.dll` and use NUnit 3.5 constraints; `GameContentService` is registered through a factory
  (VContainer picked the test-only `IFetcher` constructor), and concurrent callers share one pending
  `/content` fetch through a `UniTaskCompletionSource` instead of a memoized `UniTask` that allowed one
  pending awaiter.

- **`AssetCache` retries a failed asset later in the session and accepts uppercase hashes.** A `Failed`
  entry is reloaded on the same entry by the next `Get` after a cooldown (5 s, doubling per consecutive
  failure, capped at 5 minutes; reset on success), so subscribers see the image arrive. It previously stayed
  failed until the player restarted. Hashes are trimmed and lowercased; an invalid hash logs one warning and
  returns a `Failed` placeholder entry instead of throwing an `ArgumentException` inside a HUD or shop
  handler. Textures are destroyed with `DestroyImmediate` outside Play Mode, so the decode-failure path no
  longer logs an error in EditMode. Limitation: the retry is lazy and needs a later `Get` (a HUD or shop
  rebuild). Tests: `AssetCacheTests`.

- **A definitive purchase refusal clears the pending bundle.** `fake_purchases_disabled`, `unknown_product`
  and `purchase_owned_by_other_user` now end the transaction, so the next `BuyAsync` starts a new store
  purchase instead of resending a receipt the server will refuse again. `invalid_receipt`,
  `store_unavailable` and other refusals stay pending with the same receipt, because the server contract
  says `invalid_receipt` also covers a store outage. Tests: `PurchaseServiceTests`.

- **`Tools/run-clients.sh --kill` no longer kills every player on the host (Cuvara/rpg-factory#58, #60).**
  It ran `taskkill /F /IM IndieRPGMMOAdventure.exe`, which also stopped players the user or another
  agent had started, and `Tools/verify-multiclient.sh` called it at start and in its exit trap.
  `run-clients.sh` now records each player's Windows PID and exe path in `<log-dir>/clients.pids`;
  `--kill` stops only those PIDs (`taskkill /PID <pid> /T /F`) and only while the live image path still
  equals the recorded one (PID-reuse guard). Without a pid file it lists the running players read-only
  and tells you to stop them by PID. `verify-multiclient.sh` cleans up through the pid-scoped kill with
  its own log dir, only warns about players it did not start, and captures windows from its own PID
  file. `run-clients.sh --self-test` covers the pid file, the image check and the no-pid-file path
  with a harmless child it starts itself. Pass the launch's `--log-dir` to `--kill`. `CLAUDE.md` now says so
  and finds a player's window by its recorded PID instead of by image name.

### Tests

- Cover production clock-steering RTT refreshes and assert per-send egress order across the port,
  predictor and send schedule seams.

### Changed

- **`NDC.Scripts.DI` split by responsibility (UCF F-10, UCF-ADR-12).** Two new assemblies, no
  behaviour change, namespaces unchanged (`Scripts.DI`, `Scripts.DI.Dots`) and every moved file
  keeps its `.meta` GUID (scene references such as `DotsWorldBridge` in `MainScene` still resolve):
  `NDC.Scripts.Integration.Dots` (`Assets/Scripts/DI/Dots/`, everything there except
  `DotsRegistration`) and `NDC.Scripts.Input` (`Assets/Scripts/Input/`: `GameplayInput`,
  `GameplayInputReader`, `GameplayInputRouter`). `DotsRegistration` moved up to `Assets/Scripts/DI/`
  and stays in `NDC.Scripts.DI` with the scopes and installers. Neither new assembly references
  `NDC.Scripts.DI`. `NDC.TestLab`, `NDC.Tests.Editor`, `NDC.Scripts.Benchmark.Workload` and
  `BuildScript.Editor` reference the new assemblies; both carry the `InternalsVisibleTo` for tests
  and the `versionDefines` of `NDC.Scripts.DI`. The new `.meta` files were written by hand with new
  random GUIDs because no Editor was available.
- **`CLAUDE.md` corrected.** Toolkit workflows are `@v7`; the `-bootScene` sample path is
  `Assets/Samples/Netcode/DOTS Sample/...`; the sealed-transport row no longer claims every
  environment pins `GAMESERVER_SEALED=off` (the k8s app fleets use `require`); the duplicated
  "Package pins" section is gone; the assembly list names the new assemblies.
- **Input egress extracted from `DotsWorldBridge` (UCF F-07, part 2).** New plain-C# `InputEgress`
  owns input sampling, edge latching of jump and cast, the `InputSendSchedule` cadence, building
  and sending the `InputMessage`, `predictor.RecordInput`, the clock-steering feed, the render
  time stamp and the cast/aim composition. It reaches the live session through the new
  `IInputEgressPort` (production: `InstallationInputPort`). `DotsWorldBridge` now keeps the
  serialized fields, `Construct` and `Update`, which still runs session gate, input egress, then
  ingress. The 10-unit no-pointer aim distance is the named constant
  `InputEgress.NoPointerAimDistance`. No behaviour change: same cadence, values, order and log
  lines. New `InputEgressTests` assert sent == recorded over several cadence periods, the
  cadence, the cast composition and the order after the session reset. See `docs/DOTS-WIRING.md`.
- **Session ECS installation extracted from `DotsWorldBridge` (UCF F-07, part 1).** New plain-C#
  `EcsSessionInstallation : IDisposable` owns the install of the simulation, catalog, netcode,
  prediction, session modules and elevation, the prewarm (now cancelled on `Dispose`), the
  `SessionResetGate`, the per-frame ingress tick and the exact-reverse teardown. New root-scoped
  `IEcsWorldProvider` (`DefaultEcsWorldProvider`) replaces the bridge's direct read of
  `World.DefaultGameObjectInjectionWorld`; `DotsWorldBridge.Construct` takes it. No behaviour
  change: same install, teardown and reset order, same log lines, same constants. New
  `EcsSessionInstallationTests` run the real install/teardown over a throwaway world. See
  `docs/DOTS-WIRING.md`.
- **Deterministic prewarm shutdown and regression-protected teardown order (PR #169 review).**
  `EcsSessionInstallation` observes every per-key prewarm task: the cancellation `Dispose` causes
  is swallowed, any other fault is logged once, and a key that a token-ignoring provider warms
  after `Dispose` is released again when it settles. An internal `TeardownRecorder` seam lets
  tests assert the complete teardown sequence. No production behaviour change.
- **A late prewarm cleanup no longer releases a newer installation's key (PR #169 review round 2).**
  `LeasedViewAssetProvider` gains a per-key `ClaimEpoch` (new `IViewClaimEpochs`, client-side; the
  package interface is unchanged) and `EcsSessionInstallation` releases a late-settling key only
  while the epoch it recorded is current. A release requested while a shared load is in flight is
  withdrawn when the key is claimed again. The teardown recorder's calls are
  `[Conditional("UNITY_EDITOR")]`, so player builds contain none.
- **A cancelled claimant no longer fails the shared prefab load (PR #169 review round 3).**
  `LeasedViewAssetProvider` starts the underlying load with no caller token and each caller honours
  its own token only at its await, so an old installation's `Dispose` ends its own wait without
  making `AddressableViewPrefabLoader` throw for the installation that claimed the key next. A key
  released while its load is in flight is still released when the load completes.
- **Gameplay input source is injected, not a static (UCF F-06, part 1).** New `GameplayInputRouter`
  (root scope, `IGameplayInputSource`) forwards to the devices and lets the testlab override it.
  `DotsWorldBridge.Construct` and the `GameplayPanelDriver` constructor receive it; `TestLabRunner`
  overrides and clears the router instead of writing `GameplayInput.Source`. The one-release
  `[Obsolete]` forwarder preserves assignments made before the router is constructed. See
  `docs/TESTLAB.md`.

### Removed

- `Scripts.Extensions.DIExtensions` (`GetCurrentContainer`, a static service locator with no
  callers) and the dangling `"Scripts"` reference in `NDC.Scripts.DI.asmdef`.

### Added

- **Harness-marker contract test and unobserved-exception hook (UCF F-09).**
  `HarnessMarkerContractTests` pins every `[DOTSNet]` `MainSessionFlow` marker byte for byte
  (consumers: `verify-multiclient.sh`, `run-clients.sh`, TestLab `analyze.py`; see
  `docs/HARNESS-MARKERS.md`). New root-scoped `UnobservedExceptionReporter` logs unobserved
  UniTask and Task exceptions once as `[Unobserved] ...`. `MainSessionDriver.Dispose` now appends
  the stack trace to its `disposed` line only when `Debug.isDebugBuild`; the development text is
  unchanged and release players log no stack trace. New `.meta` files were created by hand.
- **First-connect retry progress is shown (Part of #151).** `MainSessionDriver` subscribes to
  `NetworkClient.ReconnectProgress`; before the session was ever in the world it sets a new
  `Connecting` status ("Connecting... (attempt n)") instead of a silent wait. A manual Retry after
  `Ended` re-opens this gate, so its first connect shows the counter too (Retry stays unavailable meanwhile). Takes effect with a
  Netcode release that retries the first connect (PR #211); the pin is unchanged. See
  `docs/SESSION-RECOVERY.md`.
- **The player is told when the session ends, and can retry (audit CN-02).** `MainSessionDriver`
  now publishes a session status (`SessionRecovery`) from `ConnectionStateChanged`, `Reconnected`,
  `ReconnectFailed` and a failed `MainSessionFlow`, and `SessionStatusOverlay` shows the cause
  (a disconnect reason or the exception message) with a **Retry** button that runs a fresh
  `MainSessionFlow`. Before this a kick, an exhausted reconnect or a failed login left an empty
  world and a log line. There is no Back-to-login: the client has no login screen. See
  `docs/SESSION-RECOVERY.md`.
- **Tests for the session lifecycle (audit CN-10).** `NakamaAuthProviderTests`,
  `SessionRecoveryTests` and `MainSessionDriverTests` (dispose cancels the flow, disconnects the
  client, detaches handlers first). `NakamaSessionService` gained a constructor taking an
  `IHttpAdapter` so Nakama can be scripted.

### Changed

- **Shared DI installers; the composition test runs the production registrations (UCF F-04).** `GameLifetimeScope.Configure` now resolves its inputs (CLI/env/`backend.env`, PEM pins, `TransportSecurityReport.Warn`) and passes them as `RootInstallerArgs` to the static `ClientRootInstaller.Install`; `MainSceneScope.Configure` calls `MainSceneInstaller.Install`. Registrations, lifetimes, order, entry points and log lines are unchanged. `ContainerResolutionTests` builds a root container with `ClientRootInstaller` (including `RegisterDots`, which the old hand-written SetUp omitted) and a child scope with `MainSceneInstaller`, resolves every service and entry point, and has a guard test that fails by type name when an installer stops registering one. A player boot check (TestLab S01) is still required before release.
- **Pin `com.cuvara.netcode` v0.49.0 → v0.50.0** (`0d4b2e5`). Netcode 0.50.0: a quitting client sends its leave frame synchronously and `NetworkClient.Dispose()` leaves politely (Netcode#182), so the server no longer waits out a dead KCP link; the first gateway connect retries transient failures within the reconnect budget while the client stays Authenticating and emits `ReconnectProgress`, which the `Connecting... (attempt n)` status (#151) now shows; a pinned TLS certificate mismatch raises `TlsPinMismatchException` and is permanent (no retry). `TransportException` is no longer sealed (source and binary compatible; the client only catches it). No wire change (`WireProtocolVersion` 3). The imported DOTS Sample is unchanged between the tags (`.sample-source` updated). Manifest and lock both move.
- **Pin `com.cuvara.netcode` v0.48.0 → v0.49.0** (`2ea6401`) and **`com.cuvara.dots` v0.32.0 → v0.33.0** (`1ac175d`). Netcode 0.49.0 gives snapshot speed explicit presence: an absent speed decodes to `NaN` and a present `0` means immobile, and `LocalMovePredictor.SetServerSpeed` adopts any finite value `>= 0`. It also isolates throwing event subscribers, hardens KCP close and reconnect paths, and retries a missing keyframe. The client has no code that reads snapshot `Speed`, so no client change is needed. The imported DOTS Sample was re-copied from the tag (no file differs from 0.48.0; `.sample-source` updated). The `sgl-v0.7.0` pin stays: server `Shared.GameLogic` changed only a doc comment since that tag. Manifest and lock both move.
- **Pin `com.cuvara.netcode` v0.47.0 → v0.48.0.** The released package improves prediction recovery after client frame stalls; the imported DOTS Sample was recopied from the v0.48.0 tag.
- **Pin `com.cuvara.dots` v0.31.0 → v0.32.0.** The released package identifies the local prediction entity with `LocalNetworkEntity` and resets interpolation state on reconnect.

### Fixed

- **Every new session resets the DOTS bridge, not only a netcode reconnect (UCF F-05).**
  `DotsWorldBridge` ran the view generation, binder, predictor, projectile-predictor, elevation and
  camera-smoothing reset only in `OnReconnected`. A manual Retry, a dungeon join, a map transfer or
  a fresh connect after a failed one got none of it, and only the tick-went-backwards heuristics
  protected them, which miss a new session whose ticks start above the old ones. A new
  `SessionBoundary` tracks the session object; `OnSessionBegan` runs the reset once per object,
  before that frame's binder feed, and `OnReconnected` goes through the same path (idempotent, so
  no double reset). The routing lives in the plain-C# `SessionResetGate`, which the bridge
  delegates to and the tests drive. The `[DotsWorldBridge] Reconnected:` prefix is unchanged; the
  line now says when the per-frame check had already begun the session, and a `Reconnected` with
  no session object logs a warning and leaves the begin to the per-frame check. A new
  `[DotsWorldBridge] Session began:` line is logged for every session. See `docs/DOTS-WIRING.md`.
- **Multi-client tools work from Git Bash and with WSL-native Docker.** Both scripts share a
  `wslpath`/`cygpath` Windows path converter, and `verify-multiclient.sh` automatically uses WSL
  Docker for Redis when Windows Docker is unavailable (or accepts `--redis-wsl DISTRO`). The
  real multi-client capture remains a human-required check.

- **The player failed before joining the world: VContainer could not resolve `Nakama.IHttpAdapter`.** PR #157 added a public `NakamaSessionService(NakamaSettings, IHttpAdapter)` constructor for tests; with no `[Inject]`, VContainer picks the constructor with the most parameters, and no `IHttpAdapter` is registered. The production constructor is now marked `[VContainer.Inject]`. `ContainerResolutionTests` builds the registrations `GameLifetimeScope` and `MainSceneScope` make and resolves every service, so a constructor like this can no longer pass unit tests and break the player.

- **A transient Nakama failure aborted the reconnect after one attempt (audit CN-01).**
  `NakamaAuthProvider` wrapped every `gateway_token` RPC failure in `InvalidOperationException`,
  which netcode's `ReconnectPolicy.IsPermanentFailure` treats as "Nakama refused", so a network
  that had not come back yet (timeout, socket error, HTTP 5xx / 429) ended the session with the
  entity hold still open. The same classification covers the sign-in before the RPC (session
  restore, refresh, device auth): a refused sign-in is permanent, a timeout or 5xx is retried.
  Only a 401 / 403 and an invalid or empty payload stay
  `InvalidOperationException`; everything else is a `GatewayTokenUnavailableException` the loop
  retries, and a timeout's `TaskCanceledException` is no longer passed on as a cancel.
- **TestLab `trace.ndjson` started with a frame marker, not the header.** The runner wrote the
  first frame marker before it had resolved the predictor and written the header, so the replayer
  found the header on line 2 (T59). The runner now resolves (and writes the header) before the first
  marker, and the recorder refuses anything before the header. The header's `tick_rate` is the
  predictor's construction rate (15); the server's 60 is the traced `UseServerTickRate` call.
  Test-only (`CUVARA_TESTLAB`).
- **TestLab players skipped netcode 0.48.0's leave flush and read 0 for its receive counters.**
  The testlab's KCP wrapper (`FrameReadTap`) hid `IFlushableTransport`, so a scripted `quit` closed
  the socket with the disconnect frame still queued, and `GameSessionClient.Transport*` counters
  (`as KcpTransport`) read 0. The wrapper now forwards `FlushAsync`, and `summary.json`
  `kcp` reports the receive counters from the wrapped transport. Needs netcode >= 0.48.0.
  `actions.kcp` reports the receive counters from the wrapped transport. Needs netcode >= 0.48.0.
- **A TestLab output that failed to write was only a warning (review R6-1).** `BackgroundFileWriter`
  kept the first write/flush exception and silently discarded later buffers, and the run could finish
  as successful with truncated files. The writer now exposes `Failure` and `DroppedChars`, closing the
  file can no longer throw out of its thread, and the runner fails the run (once a second while
  running, and after closing the files), with `summary.json` `writers.failed` / `failure` /
  `dropped_chars`. The summary and status are now written after the files close. Test-only
  (`CUVARA_TESTLAB`).
- **TestLab file output stalled the measured frames.** Every `samples.ndjson` line (~16 KB, four
  times `StreamWriter`'s buffer) was a synchronous disk write on the main thread, 20 times a
  second. In soak 20261023T015749Z-S09-4zym, 11 of 18 frames over 100 ms followed a sample frame
  (about 1 expected by chance), including the two single-process stalls (271 ms, 274 ms) that the
  snapshot check classed CLIENT. All streamed outputs now go through `BackgroundFileWriter`: the
  main thread copies into a fixed buffer pool and a per-file thread writes, with contents
  unchanged. `summary.json` `writers.backpressure_ms` reports any wait for a free buffer.
  Test-only (`CUVARA_TESTLAB`).
- **TestLab summary of a client that left had `user_id: ""`.** `TestLabRunner` writes
  `summary.json` / `status.json` after the `quit` action's `Disconnect()`, and
  `NetworkClient.UserId` is empty once the session is released. The runner now latches the id the
  client joined with (`UserIdLatch`) and reports it; the live id still wins while there is one.
  Test-only (`CUVARA_TESTLAB`).
- **TestLab frame statistics stalled the main thread more the longer a run lasted.** `FrameStats`
  kept every frame time and sorted a copy once a second for the overlay: about a 200 ms stall per
  second by the end of a one-hour soak (testlab soak 20261022T112220Z-S09-eeoa), contaminating the
  frame times it reported. It now holds fixed memory: whole-run percentiles from a 0.1 ms histogram
  (each bucket reports its largest sample, so a value is never below exact and at most 0.1 ms
  above; mean, max, count and long frames stay exact; `summary.json` `frames.percentile_bucket_ms`
  states the resolution) and the overlay p95 over the last 600 frames. `RenderJumpDetector` keeps
  two frames of positions instead of every id ever seen. Test-only (`CUVARA_TESTLAB`).
- **TestLab `render.csv` `render_tick` was always empty in the shipping client.** The shipping
  client draws remotes through `WorldViewBinder` and feeds the ECS view untimed states, so the ECS
  interpolation clock never has a sample. `render_tick` now comes from the binder (one frame of
  drain latency accounted for), with a new `clock_source` column (`binder` / `ecs`). Schema
  `rpg.testlab.delivery.v2`. Test-only.
- **Remote players lost interpolation after a reconnect to a server with lower ticks.**
  `DotsWorldBridge.OnReconnected` bumped the view generation and reset the predictor but not the
  `WorldViewBinder`, whose interpolation clock and last world tick belong to the old session.
  After a reconnect to another pod or a restarted server, `world.Tick > lastWorldTick` stayed
  false until the new ticks passed the old ones: no sample was buffered, remotes were drawn at raw
  snapshot positions, and `RenderTick` (sent as the lag-compensation render time) stayed frozen
  in the old tick space. The bridge now calls `binder.Reset()` right after `BeginGeneration()`.
  `ReconnectBinderResetTests` drives the binder through the same sequence, with a control that
  shows the frozen clock without the reset on netcode 0.47.0 (newer netcode restarts the binder's
  tick line itself, `TickLineRestarts`; the test asserts whichever is compiled in, and that the
  explicit reset leaves that fallback unused). Found by the T05 DOTS audit (F2).
- **The local player corrected in whole 15 Hz steps and occasionally jumped up to 1.6 units.**
  The predictor was registered with `GameConstants.DefaultTickRate` (15, the world rate) while the
  server simulates and stamps ticks at 60 Hz, and nothing replaced the rate after the join.
  `DotsWorldBridge` now calls `LocalMovePredictor.UseServerTickRate(client.TickRate)` next to
  `UseServerProtocol` on every join. Needs `com.cuvara.netcode` 0.48.0 (Cuvara/Netcode#183,
  rpg-factory testlab run 20261022T042952Z-S09-h87z).
- **TestLab overlay frame cost grew with run length.** The overlay recomputed the frame p95 by
  sorting every recorded frame on each `OnGUI` call; over a one-hour soak each frame went from 7 ms
  to 41 ms on every test client. It is now recomputed once a second. Test-only (`CUVARA_TESTLAB`).
- **The local player rubber-banded whenever it moved into negative x or y.** The predictor was
  registered with corner-anchored bounds `MapBounds(0, 0, 1000, 1000)` while the server uses
  `MapBounds.FromSize(1000, 1000)` (-500..500). Every predicted step left of or "below" the
  (0, 0) spawn was clamped to 0, the server accepted it, and the player snapped back by the whole
  distance on every snapshot. Found by the rpg-factory testlab: scenario S10, three rendered
  clients walking off the spawn in every quadrant. Before: 3013 major and 1809 minor local render
  jumps in 40 s, and a local divergence p95 of 15.07 units (max 29.25). After: 0 major, 18 minor,
  and a p95 of 0.00 (max 0.54). `DotsRegistration.PredictorBounds` is now `MapBounds.Default`.
  Regression test: `DotsRegistrationTests.Predictor_MovesIntoNegativeCoordinates_LikeTheServer`
  (symmetric walk, plus a control proving the old bounds clamp).
- **A respawned or teleported remote entity was drawn past its destination.** The remote
  interpolation binder sets `InterpolationConfig.MaxExtrapolationSpeed` = 15 u/s (three times the
  fastest legitimate ground speed). **Needs com.cuvara.netcode >= 0.48.0** (Netcode branch
  `fix/interpolation/autonomous-playtest`), which also settles stopped enemies onto their target
  instead of drawing them 0.125 units past it. Merge only together with that pin bump.

### Added

- **TestLab session close diagnostics.** An `events.ndjson` `session_closed` event per gameplay session
  end (cause, reason, exception, and the KCP transport's failure reason, RTO, silence counters and
  pending segments) and `summary.json` `session_closes` / `last_session_close`, so a dead link no
  longer has to be inferred (T57). Read-only; test-only (`CUVARA_TESTLAB`).
- **TestLab predictor call trace (`trace.ndjson`, plan `predictor_trace: true`).** Wires netcode's
  opt-in `PredictorTraceSink` (netcode >= 8986908) into `LocalMovePredictor` and
  `PredictionClockSteering`, with a header of the predictor's `PredictionSettings` and the map id, a
  session line per join (protocol, 3D motor) and a marker per frame (`frame`, `t`, `udt`, `dt`), so a
  live session can be replayed headlessly. Written off the main thread. Off by default; branch
  `fix/interpolation/autonomous-playtest` only (needs netcode >= 8986908). Test-only (`CUVARA_TESTLAB`).
- **TestLab coverage hooks (T14).** `tick_hz` in `samples.ndjson` `pred` and `summary.json`
  `prediction` (C1); plan action `stall` with a `stall` event (C2); `entity_added` /
  `entity_removed` events with the first rendered position (C3); `render_tick` / `render_clock` per
  sample (C4); plan actions `cast_at_point` and `cast_spam` through the real cast path, with
  `cast_read` records (C5); plan actions `quit` (leaves through `NetworkClient.Disconnect`, writes
  the summary) and `reconnect` (drops the gameplay link so netcode's own automatic reconnect runs)
  (C6). All inert unless a plan uses them; no production code changed. `docs/TESTLAB.md` "Coverage
  hooks". Test-only (`CUVARA_TESTLAB`).
- **TestLab delivery instrumentation (contract C2, `rpg.testlab.delivery.v1`).** Two new
  streamed files per client: `delivery.csv` (one row per received snapshot: `world_tick`,
  `recv_us`, `applied_us`, `bytes`) and `render.csv` (one row per rendered frame: `render_tick`
  of the ECS interpolation clock, newest tick received, `snapshot_age_ms`). Microseconds since
  player start on a monotonic `Stopwatch` (`LabClock`). Receive time and byte count come from a
  test-only wrapper around the KCP transport (`FrameReadTap`); bounded for a soak of any length
  (no per-frame retention, no per-frame work over history). Existing outputs are unchanged;
  `summary.json` gains a `delivery` object and `events.ndjson` a `delivery_tap` event. Columns:
  `docs/TESTLAB.md` "Delivery instrumentation". Test-only (`CUVARA_TESTLAB`).
- **Input seam for automated play:** `IGameplayInputSource` / `GameplayInput.Source`
  (`Assets/Scripts/DI/GameplayInput.cs`). `DotsWorldBridge` and `GameplayPanelDriver` read every
  control through it. The default `DeviceGameplayInputSource` keeps today's keyboard, mouse and
  pointer reads, so behaviour is unchanged. See `docs/TESTLAB.md`.
- **`NDC.TestLab`** (`Assets/TestLab/`): scripted input, run recorder, screenshots and overlay
  for the rpg-factory testlab. It compiles into a player only with `CUVARA_TESTLAB` and runs
  only with `-testlab-plan`. Pure parts are covered by `TestLabTests` (EditMode).
- **`Assets/Scenes/Tests/MultiplayerCombatTest.unity`**, generated from MainScene by
  `TestLabSceneBuilder.Build` and checked by `TestLabSceneBuilder.Validate`. It is not in
  `EditorBuildSettings`.
- **`PlayerBuilder -extraDefines A;B`:** scripting defines for one build
  (`BuildPlayerOptions.extraScriptingDefines`); ProjectSettings are untouched. Contract tests
  cover the parsing and the refusal of invalid names.

### Fixed (earlier in this cycle)

- **`cleanup-branches.yml` ("Cleanup — Stale merged branches") failed every run since #136** with
  exit 126 `.github/scripts/cleanup-merged-branches.sh: Permission denied` (e.g. run 38264603517 on
  develop @ 845a237): the script was committed as mode `100644` from Windows. The workflow now runs
  it as `bash <script>` and the file is `100755`. Selection is also tightened: a branch with an open
  PR is kept, only same-repository PRs merged into `main`/`develop`/`staging`/`release-*` count, and
  a failed deletion is reported and fails the run at the end instead of aborting mid-loop.
  `workflow_dispatch` input `dry_run=true` lists the decisions without deleting.

### Changed

- **unity-build-workflows v6 → v7.** Updated every reusable pipeline and platform promotion caller to `@v7` and `toolkit-ref: 'v7'`; the v7 migration notes require no caller input or output changes for these workflows. Pinned the local toolkit submodule to the `v7.0.3` release commit `734f4fa67f84ce6914b44aacb68d58c3bcd3ca0f`, which fixes the test Docker build context for consumers.

- **`com.cuvara.netcode` v0.46.0 → v0.47.0**, DOTS Sample recopied from the tag (`.sample-source`
  version v0.47.0, commit 1971df4). Manifest and lock both move; the lock is what resolves. Realtime
  gameplay is KCP/UDP only (no TCP fallback; any other advertised transport is a permanent named
  failure), plus the `ack_applied_tick` prediction fix that removes the jerky/delayed local movement.
- **`com.cuvara.dots` v0.29.0 → v0.31.0** (lock hash c3be200). `LocalPredictionSystem` reconciles
  at the tick that applied the input and steers the clock; `DotsPredictionBootstrap.NoteInputSent` /
  `TryGetClockSteering`, which `DotsWorldBridge` already calls.

### Added

- **KCP/UDP-only gameplay, client leg** (`feat/wire/kcp-only`; ADR-32, rpg-mmo-server `backend/docs/NETWORKING.md`).
  New flag `-cuvara-transport-key HEX` / env `CUVARA_TRANSPORT_KEY` (64 hex chars, the game
  server's `TRANSPORT_KEY`; empty = plaintext datagrams) in `BackendCommandLine`;
  `GameLifetimeScope` passes it to `DefaultTransportFactory` via
  `RegisterNetworking(transports: ...)` together with the gateway TLS options (API present in
  every pinned netcode, so this compiles before the pin moves). `TransportSecurityReport` logs
  "gameplay hop = KCP/UDP" and whether a key is set (never the key), warns on a key that is not
  64 hex characters, and errors on a WebGL player, which cannot play KCP/UDP gameplay.
  `Tools/run-clients.sh` / `Tools/verify-multiclient.sh` gain `--transport-key` (default
  `$CUVARA_TRANSPORT_KEY`, then `$TRANSPORT_KEY`) and forward it as `-cuvara-transport-key`.
  The strict `"kcp"`-only transport check, the connect-timeout message and the WebGL refusal
  themselves ship in `com.cuvara.netcode` 0.47.0 and arrive with that pin bump (separate,
  human-gated step).

- **Core v3 client leg (wire protocol 3, ADR-28..31)** against `com.cuvara.netcode` 0.46.0 and
  `com.rpgmmo.shared-gamelogic` 0.7.0 (the manifest/lock pin bump is a separate, human-gated
  step). Full description: `docs/CORE-V3-CLIENT.md`.
  - **Characters (ADR-31), headless selection.** `CharacterService` over the Nakama
    `character_list` / `character_create` / `character_delete` RPCs; `CharacterSelection`
    (pure) picks `-cuvara-character` / `CUVARA_CHARACTER` (id or name; a valid unknown name is
    created), else the last character this account played here, else the first slot, and
    creates `Hero_<user>` for an empty roster. The id goes into the `gateway_token` payload
    (`character_id`, via `CharacterSelectionState` / `NakamaAuthProvider`) and
    `NetworkClient.CharacterId`. New session log line `[DOTSNet] character: …`; the harness
    markers are unchanged. A Nakama without the roster RPCs plays the default character with a
    warning unless a character was requested.
  - **Protocol 3 prediction.** After every join/reconnect the predictor gets
    `UseServerProtocol(client.ServerProtocolVersion)` and the map's geometry from the client copy
    `Assets/Resources/Maps/<map>.json` (`MapGeometryJson`, validated with the shared
    `MapGeometryValidation`; flat when absent). `dev_arena.json` is copied from the server.
  - **Input.** Space jumps; Q / right mouse casts the content's projectile ability, aimed by the
    pointer ray onto the player's height (`AimX/Y/Z`), predicted with `ProjectilePredictor`
    from feet + 1.0 and sent with its `SpawnSeq`; every input carries `SetRenderTime`.
  - **Views.** Wire `(x, y, z)` -> Unity `(x, z, y)` (`WireAxes`); `EntityElevationSystem` puts
    height on every DOTS mirror (interpolated at the render tick) and draws projectiles
    velocity-extrapolated; own projectiles are drawn predicted until handover. New view
    archetypes `projectile` and `item` (placeholder prefabs, Addressable, in
    `DotsViewLibrary.asset`).
  - **Gameplay panel + inventory.** `GameplayPanelDriver` downloads `/content`
    (`GameContentService`, origin `-cuvara-content-url` / `CUVARA_CONTENT_URL` or the status
    URL's), shows level and mana resolved by stat KEY plus active statuses, and an inventory
    list (opcode 1 on join, equip/unequip/use opcodes 3-5, E picks up the nearest item with
    opcode 2, push 100 refreshes) in a runtime-hosted UI Toolkit panel (I toggles it).
  - **Editor map exporter** `Cuvara/Maps/Export Open Scene To Map JSON...`: axis-aligned
    BoxColliders (rotated ones skipped with a warning), the terrain as a heightfield,
    `spawn_*` / `portal_*@map/spawn` / `map_bounds` markers; validated, then written to the
    server's `content/maps/` and the client copy.
  - New assembly `NDC.Scripts.Gameplay`; new EditMode tests (`MapGeometryJsonTests`,
    `MapGeometryExporterTests`, `WireAxesTests`, `CharacterSelectionTests`, `InventoryTests`,
    `GameContentAndStatsTests`, plus character/flag cases in `MainSessionFlowTests` and
    `BackendCommandLineTests`).

### Changed

- **Packages: `com.cuvara.netcode` v0.45.0 -> v0.46.0 and `com.rpgmmo.shared-gamelogic`
  sgl-v0.6.0 -> sgl-v0.7.0** (wire protocol 3, Core v3). Manifest and lock pin the release tags
  (lock hashes 93441fe / 86a654f); the imported DOTS Sample is recopied from netcode v0.46.0
  (`DOTSNetworkBridge.cs`, `.sample-source`).

- **`com.cuvara.netcode` v0.44.0 → v0.45.0**, with the imported DOTS Sample recopied from the
  tag (blob-identical, `.sample-source` updated). This is the first bump under the #135
  procedure. v0.45.0 changes the sample only: `[DOTSNet/health]` now prints `skewApplied=` and
  `ageFitted=` beside the raw fitted `skew=`, and `uncorroborated=` / `extraordinary=` beside
  `refusedSkew=`, so a fit the estimator refused no longer reads like a clock running off-rate
  (Cuvara/Netcode#174). Manifest and lock both move; the lock is what resolves.

### Fixed

- **Local movement no longer rubber-bands.** `DotsWorldBridge` sent input from `Update` on every
  frame a key was held (~1000/s on an uncapped desktop loop) and sent nothing on release. The
  server steps once per tick and coalesced almost every input, and a release never arrived, so the
  server kept walking the player for its 250 ms silence timeout and the client was snapped back at
  every stop. Input now goes out on a pinned `InputCadence.RecommendedSendHz` schedule (13 Hz, the
  DOTS Sample's cadence), zero vectors included; jump and cast presses are latched until the next
  send. Each send is reported to the DOTS clock steering (`DotsPredictionBootstrap.NoteInputSent`,
  round trip via `TryGetClockSteering`), which netcode 0.46.1 / com.cuvara.dots 0.31.0 use to
  reconcile against the tick that applied the input.

- **The DOTS Sample the play client builds existed only on one machine (#135).**
  `PlayClientBuilder` built `Assets/Samples/Cuvara Netcode/0.35.0/DOTS Sample`, a folder that
  was **never tracked** -- a fresh clone had no such scene -- and whose name lied besides: it
  held package **v0.43.0** content (md5-identical), then v0.44.0 after a hand re-import. What
  git actually tracked was a different copy, `0.28.1/DOTS Sample`, frozen at v0.28.1, so a
  fresh clone compiled five-month-old sample code and could not build the play client at all.

  The sample now lives at a **version-free, tracked** path, `Assets/Samples/Netcode/DOTS Sample`,
  copied byte for byte from `com.cuvara.netcode` v0.44.0's `Samples~/DOTSSample` (blob-set
  identical to the tag, `.meta` files included, so GUIDs match what the package ships). The
  stale `0.28.1/DOTS Sample` is removed -- it could not coexist, both define an assembly named
  `DOTSSample`. Its source is recorded in `.sample-source`, and a new `02-package-pins.yml` job
  fails when that disagrees with the `com.cuvara.netcode` pin in `packages-lock.json` --
  because bumping the package never updates an imported sample, and a name cannot be checked.

  **On any machine that has the old untracked `0.35.0/DOTS Sample` folder, delete it after
  pulling**: two `DOTSSample` assemblies is a compile error. The other version-named folders
  (`0.33.0` Reconnect Policy Demo, `0.34.0` Clock Sync Probe, `0.36.1` Gateway TLS Probe,
  `0.28.1` Content Pipeline) are different samples frozen at the version they were accepted
  with, so their names are accurate and they are left alone.

### Changed

- **Build toolkit workflows moved to v6 (#138).** Every entry workflow now calls
  `unity-build-workflows` at `@v6` with `toolkit-ref: 'v6'`. v6 is **breaking for
  releases**: artifacts are named `{product}_{version}_{build}_{environment}_{platform}_{type}`
  instead of v5's fixed `release-android-aab`, so the four promote workflows
  (`20-release-android`, `22-release-webgl`, `23-release-windows`, `24-release-linux`) now
  **require** `artifact-name` and carry no default -- a default could only name an artifact
  that no longer exists, and nothing in CI runs a promotion, so it would have failed first at
  release time. The README's promote example now passes it.

  The change is exactly upstream's: the four release workflows were byte-identical to the
  v5 consumer templates and are now byte-identical to the v6 ones (the template delta is 9
  lines; so is ours). Upstream adds no required input or secret to any reusable workflow the
  client calls. The UPM half (`com.company.build-pipeline`) stays at v5.2.0 in manifest and
  lock: v5.2.0 -> v6 changed 14 workflow files and none of the package's 84.

### Fixed

- **The weekly branch-cleanup job failed every Monday since at least 2026-08-24 and never
  deleted a branch.** It selected branches with `git branch -r --merged origin/main`. This
  repository squash-merges into `develop`, so no PR branch is ever an ancestor of `main` and
  the list was always empty -- and the step did not report that, it failed: the pipeline
  ended in `grep -v`, which exits 1 on empty input, inside `$( )` under `bash -e`, killing the
  step before the `exit 0` written for the empty case. The log showed its cutoff date and
  then `exit 1`.

  Replaced by `.github/scripts/cleanup-merged-branches.sh`, which selects by **PR state**: a
  branch is deleted only when a PR from it merged more than 7 days ago **and** its current
  head is exactly that PR's head. A branch that received commits after its PR merged holds
  work `develop` does not have, and is kept and named -- that has happened in this project.
  `main`, `develop`, `staging` and `release-*` are never touched, an empty `ls-remote` fails
  loudly rather than reporting a clean run, and `workflow_dispatch` gains a `dry_run` input.

  Tested against the real pre-cleanup state of this repository (8 PR branches plus the
  three long-lived ones) through a `git` shim, dry-run: with the 7-day cutoff all 8 are kept
  as too recent; with the cutoff at zero all 8 would be deleted, matching an independent
  hand audit exactly; with one branch given a commit after its merge, that one is kept and
  the other 7 would go; with an empty remote it exits 1.

### Changed

- **`com.cuvara.netcode` v0.42.0 → v0.44.0**, in `manifest.json` **and**
  `packages-lock.json` (hash `2ed3df16`). A manifest-only bump is silently ignored, because
  the lock is what resolves. Straight from 0.42.0 — 0.43.0 was never pinned on `develop`, and
  0.44.0 contains it.

  0.44.0 carries the DOTS sample run-cap fix for Cuvara/rpg-mmo-server#412: the cap is
  overridable with `-cuvara-run-seconds` (`0` for none), announces itself at run start, counts
  down as `runEndsIn=` on the `[DOTSNet/health]` line, and names itself when it fires instead
  of leaving the health line to stop silently.

  **This pin does not by itself change what the built player runs.** The sample the PlayClient
  compiles is an imported copy under `Assets/Samples/Cuvara Netcode/`, not the package's
  `Samples~`, and Unity only copies on an explicit Import. There are seven such copies on disk
  (`0.28.1` through `0.40.0`), exactly one of which holds a `DOTSNetworkBridge` — the folder
  named **`0.35.0`**, whose `DOTSNetworkBridge.cs` is **byte-identical to package v0.43.0**
  (md5 `74d51a3a…`). The folder name is eight releases stale while its content is current, so
  the version in the path cannot be used to tell which sample is running. Re-importing the
  sample at 0.44.0 is a separate step from this bump.

### Added

- **`verify-a-result` skill** — the checklist to run before reporting any measurement,
  benchmark, CI verdict, counter reading or "it works now" claim.

  Every expensive defect across both repos had one shape: it produced **a plausible number
  instead of an error**. The skill is the working form; the incident history with costs is
  `rpg-mmo-server/backend/docs/MEASUREMENT.md`, and `backend/TEAM.md` carries the short form
  as a mandatory standard.

  It lives here rather than in the backend repo because `.claude` is gitignored there, and a
  checklist that is not versioned is a checklist nobody else gets.

  Client-specific entries it carries: Unity batch-mode exit codes (0 with failing tests, and
  `result=Failed` still leaves a plausible `.exe` on disk), a running player locking
  `lib_burst_generated.dll` and failing the next build, `tail -f` never firing on `/mnt/e`,
  and the WSL interop failures that make `tasklist`, `taskkill` and `Start-Sleep` no-op
  silently.

### Fixed

- **A documentation-only pull request could never be merged.** `01-ci.yml` carries
  `paths-ignore: ['**.md', 'docs/**', 'LICENSE', '.gitignore']`, and six of its checks are
  **required** by the branch protection on `develop`. A required check that never *runs* is
  not treated as satisfied — it stays pending forever. So a docs PR triggered nothing, the
  six contexts never reported, and the PR sat at "blocked" showing a completely green check
  list and no explanation.

  The only way through was an administrator override, which means every documentation change
  has quietly required a privilege escalation — and the checklist gave no hint why.

  `01-ci-docs.yml` now triggers on exactly the paths `01-ci.yml` ignores and reports the same
  six contexts as successful no-ops. It is **not** a way to skip CI on code: its `paths` list
  is the exact complement of the other's `paths-ignore`, so a PR touching a single source
  file runs the real workflow instead. If the two lists ever drift apart, the failure mode is
  a docs PR that blocks again — visible and harmless — rather than code merging unchecked.

### Changed

- **Documented the package-pin policy in `CLAUDE.md`**, including the `file:` local-development
  exception (Cuvara/rpg-mmo-server#380, item 1).

  `file:` pinning is **sanctioned** — it is how `com.cuvara.netcode` and `com.cuvara.dots` are
  developed against this client — with three rules, each written because it has already been
  broken: never commit one (it resolves on one machine and breaks CI); treat the clone as a
  *second working copy* whose fixes do not reach the branch that ships; and finish by tagging
  and verifying with a build, because the editor log naming the resolved version is the only
  evidence the pin took effect rather than a stale `Library/PackageCache` entry.

  Also records that only the lock resolves, and that a tag is preferable to a raw commit sha
  because a sha bump is unreadable in review.

### Changed

- **`com.cuvara.netcode` pinned to `v0.42.0`**, replacing a **raw commit sha**
  (`8cff4c76…`), in `manifest.json` and `packages-lock.json`.

  A sha pin resolves correctly and carries no version, so a bump to one is unreadable in
  review: the diff shows one opaque hex string replacing another, and nothing says whether
  the package moved forward, backward, or onto an abandoned branch. The new package-pin gate
  now emits a notice for exactly this.

  0.42.0 brings the smoothness work: `InterpolationConfig.DeferUntilBracketed`
  (Cuvara/Netcode#163), which holds a newly seen remote entity out of the view until its
  buffer can bracket the render instant instead of drawing it frozen — measured **53-57% of
  an entity's first-quarter-second frames frozen down to 0.0%** — with the DOTS sample
  defaulting it on (Cuvara/Netcode#164). Also the entity counters (Cuvara/Netcode#161) and
  plugin reference validation (Cuvara/Netcode#124).

  Verified by building against the tag rather than against the local development clone: the
  player built `Succeeded` and the editor log shows
  `com.cuvara.netcode@https://github.com/Cuvara/Netcode.git#v0.42.0`.

### Fixed

- **The enabled build set named a scene that is not on disk, and `PlayerBuilder` would have
  built it anyway** (#124).

  `EditorBuildSettings` enabled
  `Assets/Samples/Cuvara Netcode/0.28.1/DOTS Sample/Scenes/DOTSSample.unity`. The netcode
  sample has since been re-imported at 0.35.0 and the 0.28.1 folder holds only
  `Content Pipeline` — the scene was simply gone. Anything building from the enabled set was
  building a path to nothing.

  **`BuildPipeline` does not object to this.** It builds the scenes it can find and reports
  success, so the failure arrives later as a player that boots into nothing — no error, no
  warning, a green build. `PlayerBuilder` now refuses up front and names every enabled scene
  that is missing.

  The entry is **removed** rather than repointed at 0.35.0, because repointing it would not
  fix the real problem: an imported sample is **untracked**, so it is absent on any other
  machine including CI, whatever version the path names. A builder that wants a sample scene
  should name it — which is what `PlayClientBuilder` does.

  Not touched here: the ~72 pending deletions of the 0.28.1 sample that a re-import left in
  the working tree. They want deciding on their own terms, not as a side effect of a
  one-line settings fix.
### Changed

- **`Shared.GameLogic` pinned to `sgl-v0.6.0`** (was `sgl-v0.4.1`), in `manifest.json` **and**
  `packages-lock.json` — the lock is what resolves, so a manifest-only bump is silently
  ignored.

  The committed pin was **two releases behind**. A bump to `sgl-v0.5.0` existed only in a
  working tree on the dev machine and was never committed, so the version this repo actually
  builds and the version someone had been testing against were different — which is the drift
  Cuvara/rpg-mmo-server#380 describes, in a form that survives the `file:` pin it was filed
  about.

  0.6.0 is a **breaking** release: it removes the ten-argument `EntitySnapshotData`
  constructor that captured `ActionSeq` into `changedFields`. Nothing in `Assets/` constructs
  that type — the only call site is in `com.cuvara.netcode`, and it names its arguments.

  Verified by building, not by reasoning about it: the player built `Succeeded` and the
  editor log shows the package resolving at `sgl-v0.6.0`.
### Added

- **CI gate: `manifest.json` and `packages-lock.json` must pin the same versions, and every
  pinned ref must exist on its remote** (`.github/workflows/02-package-pins.yml`,
  Cuvara/rpg-mmo-server#380).

  A git-URL dependency is pinned in two files and **only the lock resolves**. A bump to the
  manifest alone is silently ignored: the project keeps building the old version while every
  reviewer sees the new number. That happened — the committed manifest sat at `sgl-v0.4.1`
  while a bump to `sgl-v0.5.0` lived only in a working tree, and nothing reported that the
  repo and the dev machine were building different libraries.

  Two details, both learned from the check itself:

  - **A 40-hex ref is a commit, not a tag**, and `git ls-remote` lists refs rather than
    commits — so checking a sha pin the same way reports a valid pin as missing. It is
    verified by fetching it, which is exact. The first version of this gate produced that
    false positive against `com.cuvara.netcode`.
  - **Matching nothing fails.** If the selector stops finding git-URL dependencies, the gate
    errors instead of reporting success over an empty set — a check that silently checks
    nothing is worse than no check, because it is credited.

  A sha pin also emits a notice: it is valid, but it carries no version, so a bump to one is
  unreadable in review.

  Verified both ways before merging: green against the real manifest (6 dependencies), and
  failing against a deliberately mismatched lock.

### Fixed (2026-09-14)
- **The Addressables stage was shipping an artifact with no bundles in it.**
  Toolkit submodule bumped `9dbe0f5` → `d7d1de3` (**v5.7.0**). Discord had been
  reporting `✅ Addressables: success — size unknown · run` on every content
  build, and the message was accurate: the stage really was uploading nothing.

  This project's only group is `Default Local Group`, so Unity writes content to
  `Library/com.unity.addressables/aa`. The toolkit searched and uploaded
  `ServerData` — the **remote** build path, which nothing here ever writes — and
  matched `catalog*.json` when Addressables 2.x emits a binary `catalog.bin`.
  The job passed green every run while the artifact held only
  `Assets/AddressableAssetsData/**`.

  Verified on run `34835048379` after the bump: artifact `16,714` → `950,949`
  bytes, now containing `defaultlocalgroup_assets_all_9bc5….bundle`,
  `catalog.bin` and `catalog.hash`; measured size `0` → `1,029,258` bytes.

  CI already resolves `uses: ...@v5` at run time and picked this up when the tag
  moved. This bump only re-syncs the pinned submodule so a fresh clone gets the
  same toolkit CI runs against.

### Added (2026-09-14)
- **`PlayerBuilder` has tests, because until now nothing had ever run it.**
  `PlayerBuilder.Build` is the `-executeMethod` the toolkit's self-hosted lanes
  call by name, and the Docker lane — the only lane this project has used — never
  reaches the file. It compiles on every CI run and executes on none, so the first
  execution of 337 lines would have been on a real machine with a real build to
  salvage.

  `Assets/Tests/Editor/PlayerBuilderContractTests.cs` pins the parts the toolkit
  depends on and cannot see: which extension each target's artifact gets (stage 04
  validates `release-android-aab` by looking for an `.aab`), how the lane's
  arguments are parsed, and that a `-bootScene` override reorders the scene list
  without dropping or inventing a scene.

  `ReadArg` and `HasArg` gained overloads taking the argument array, so the
  parsing can be exercised without an Editor process owning a command line; the
  originals delegate and behave identically. `ApplyBootSceneOverride` and
  `LocationFor` are `internal` instead of `private`, with `InternalsVisibleTo`
  limited to the test assembly. `NDC.Tests.Editor` now references
  `BuildScript.Editor`, which it has to do explicitly because that assembly sets
  `autoReferenced: false`.

### Changed (2026-09-14)
- **Build toolkit v4.2.0 → v5.2.0.** Submodule, `Packages/manifest.json` and
  `Packages/packages-lock.json` all pin `v5.2.0` (`9dbe0f5`), and the seven entry
  workflows are the v5.2.0 `templates/consumer-*.yml` byte-for-byte.
- **Stage 01 now fails when `BuildConfig` and `ProjectSettings.asset` disagree**
  about `companyName`, `bundleVersion` or the Android application id (toolkit
  5.0.0). Run against this tree before the bump: clean on all three environments.
  It is the gate that would have caught this project shipping under the URP
  template's identifier for months.
- **Each platform routes to a runner its OS can actually use** (toolkit 5.2.0).
  Labels follow the executor rather than the target: under `BUILD_ENGINE=docker`
  everything but iOS still builds in the Linux container, `Windows64` included,
  so the only platform that moves here is **iOS** — off a Linux runner that has
  no Xcode. Android, WebGL and Windows64 stay on `ubuntu-latest`.
- **The run summary now prints a runner plan** (toolkit 5.1.0): one row per
  platform with its `runs-on`, engine, and which tier decided the labels.

### Changed (2026-09-14)
- **Build toolkit v3.2.0 → v4.2.0.** Submodule, `Packages/manifest.json` and
  `Packages/packages-lock.json` all pin `v4.2.0` (`41afe27`), and the seven entry
  workflows are the v4.2.0 `templates/consumer-*.yml` byte-for-byte.
- **Shorter node names in the Actions graph.** Toolkit 4.0.0 dropped the stage number
  from every job name and the development caller shortened to `Dev`:
  `Development / 04 / Android / Validate APK` now reads `Dev / Android / Validate APK`.
  Stage order was never in the names — it is the progress ladder each job draws into
  its summary.
- **The `develop` required status checks were renamed with them**, from
  `CI / 0N / …` to `CI / …`. A renamed required context is never reported again, so
  leaving them would have blocked every pull request with the check stuck in
  `Expected` — which is exactly what the v2 → v3 migration left behind and what this
  repo hit this morning.
- **The Discord build report tells the truth about artifact size.** Toolkit 4.1.0: a
  67 MB APK had been posted as `0 MB (linked)` with no download link, because the
  per-platform row was dropped whenever no `Editor.log` existed — which is every
  build on the Docker lane. The embed now leads with the artifact and its download
  link, and a size nobody measured reads `size unknown` rather than `0 MB`.

### Fixed (2026-09-14)
- **The app's identity was still the URP blank template's.** A Discord build report
  read `Bundle ID: com.UnityTechnologies.com.unity.template.urpblank` and
  `Version: 0.4.2`, and both were honest readings of `ProjectSettings.asset`:

  | | was | now |
  |---|---|---|
  | `companyName` | `DefaultCompany` | `Cuvara` |
  | `bundleVersion` | `0.4.2` | `0.5.0` |
  | `applicationIdentifier` (Android / Standalone / iPhone) | template defaults | `com.cuvara.indierpgmmo` |

  `bundleVersion` had not moved since the v0.4.2 prep commit on 2026-08-21, so every
  build since `0.5.0` was released on 2026-09-05 shipped stamped `0.4.2`.

- **`BuildConfig/` said the right thing in the one file nothing reads.** `base.json`
  declared `Cuvara` and `com.cuvara.indierpgmmo`, and all three environment files
  overrode them back to `DefaultCompany` and the template id — so the good values had
  never taken effect anywhere. Development and staging now carry
  `com.cuvara.indierpgmmo.dev` / `.staging`, which install alongside production rather
  than over it.

- These are complete configs, not deltas: the schema requires `companyName` and
  `bundleVersion` in every one, so the version now lives in five places that must
  agree — `ProjectSettings.asset` plus four `BuildConfig/*.json`. A toolkit-side gate
  to catch them disagreeing is tracked separately.

### Notes (2026-09-14)
- On the Docker / game-ci lane **`BuildConfig/` never reaches PlayerSettings.** The
  toolkit's own builder (`Company.BuildPipeline`) runs only when `build-method` is set,
  which is the self-hosted/local lane; game-ci supplies its own builder and stamps
  whatever `ProjectSettings.asset` holds. `ProjectSettings.asset` is therefore the
  value that ships, and `scripts/common/extract_project_metadata.sh` reads it directly.

### Changed (2026-09-14)
- **Build toolkit `unity-build-workflows` v2.2.0 → v3.2.0.** The submodule sat 197
  commits behind while the callers referenced `@main`, so the repository was already
  running the v3 engine through a v1-shaped caller — a combination nothing tests. The
  submodule, `Packages/manifest.json` and `Packages/packages-lock.json` now all pin the
  same tag, `v3.2.0`; the lock's resolved `hash` was bumped with the pin, because the
  lock is what Unity resolves and a manifest-only bump is silently ignored.
- **`unity-build.yml` replaced by the numbered entry workflows.** v3 splits one caller
  into one workflow per question — `01-ci.yml` ("is this safe to merge?", builds no
  player), `10-build-development.yml` (APK for QA) and `11-build-release.yml` (signed
  AAB, immutable Release Set) — plus promote-only `20-release-android.yml`,
  `22-release-webgl.yml`, `23-release-windows.yml` and `24-release-linux.yml`, which
  publish the exact bytes of a named `Build / Release` run and rebuild nothing. The
  files are the toolkit's `templates/consumer-*.yml` verbatim, byte-identical to the
  ones in the `NDC-Unity-Template` base project.
- **A push no longer builds a player.** Previously a push to `develop`, `staging` or
  `release-*` ran the full platform matrix. It now runs `01-ci.yml`, which passes
  `platform: None` — a merge check no longer pays for six Unity builds. A player is a
  deliberate `workflow_dispatch` from `10-` or `11-`.
- **`build-type` is now an axis of its own**, separate from `environment`, so a
  development APK and a release AAB can no longer share an artifact name:
  `development-android-apk` versus `release-android-aab`.

### Removed (2026-09-14)
- **No iOS entry workflow.** `21-release-ios.yml` exists in the toolkit and in the base
  template, but this project ships no iOS build and `BuildConfig/*.json` carries no
  `iOS` block — installing it would have added a workflow that can only fail.

### Notes (2026-09-14)
- `BuildConfig/{base,development,staging,production}.json` validate unchanged against
  the v3.2.0 schema; the only keys the v3 examples carry that this project does not are
  the iOS block.
- `Assets/BuildScripts/Editor/{PlayerBuilder,AddressableBuilder}.cs` were left as they
  are. The toolkit ships them as reference implementations to adapt, and this project's
  copies have diverged deliberately.
- Do not set `ARTIFACT_RETENTION_DAYS`: v3 tiers retention by purpose (release 90 days,
  staging 14, development 7) and a release artifact that expires can never be promoted.

### Changed (2026-09-14)
- **`com.cuvara.netcode` → v0.39.0.** Two prediction fixes that had sat unmerged since
  2026-09-09 with no pull request ever opened: `AckIntervalSeconds` read the snapshot cadence
  **25% low** and now measures over a ring of gaps, and `PredictionLatencyMeasurement` gates on
  the correction **rate** rather than the max — the max over ~28 corrections is one draw from a
  tail, and it was the statistic being asserted.

  They were found by sweeping every branch unreachable from `main`/`develop` across all three
  repos. Five other branches turned up the same way and **none was merged**: each was verified
  as already-landed content on a stale fork, including one whose closing comment claimed
  supersession — checked against the tree rather than believed.

- **`.gitignore` covers the Addressables per-platform build folder's `.meta`.** Without it every
  `git status` in this repo carried a permanent untracked entry, which is the noise a genuinely
  stray file hides behind. (Branch `chore/client/ignore-addressables-platform-meta`, whose PR
  #97 was closed without merging; the content was never in `develop`.)

### Added (2026-09-13)
- **`com.cuvara.netcode` → v0.38.2: the client verifies the game server's ADR-25 identity.**
  `ServerIdentityVerifier` checks the per-pod Ed25519 signature over the sealed handshake
  transcript, and — the part that matters — reports what verifying it is actually worth.

  **A verified signature is worth exactly as much as the hop the key arrived over.** The
  identity key reaches the client in `enter_world_resp`, on the gateway hop. Over plaintext an
  active attacker substitutes both the key and the signature and the check passes against the
  attacker's own key, so `Verified` is the conjunction of "the signature checked out" **and**
  "the key came over an authenticated hop". `NetworkSettings.RequireServerIdentity` is off by
  default, and turning it on does **not** make a plaintext gateway hop safe — it forces the
  attacker to sign with the key they already substituted. The pair that authenticates a server
  is that flag plus `GatewayUseTls`.

  This is not the ADR-22 binding and does not repair it: that signer is a symmetric HMAC under
  `JOIN_TOKEN_SECRET`, so a client able to verify it could mint join tokens. `BindingVerified`
  stays permanently false.

- **`Assets/BuildScripts/Editor/StrippingProbeBuilder.cs` — build one scene as an IL2CPP player
  at a chosen stripping level, then put the project's settings back.** IL2CPP strips managed
  code the Editor never strips, so a library reached through its own registries can vanish from
  a player while every Editor test stays green — no compile error, no exception, just a feature
  that silently stops working. Answering "does this survive stripping?" means building a player,
  and until now that was done by hand each time.

  **The restore is the part that has gone wrong before.** Scripting backend and stripping level
  are project settings, not build options, so setting them for one build leaves them set for
  every build afterwards — and the restore only reaches disk if the settings are flushed.
  Logging "restored" without `AssetDatabase.SaveAssets` has previously left IL2CPP/High on disk
  while the log claimed otherwise. The restore runs in a `finally`, flushes, and logs **after**
  the flush.

  First use answered ADR-25 decision 8: **Ed25519 survives `High` stripping** in a Windows
  player, all eight probe self-checks passing including the negative case. `Minimal` was not run
  separately and Android is unmeasured; the scope is recorded at ADR-25 decision 8 in the
  backend repo.

- **The client can reach a Nakama that terminates its own TLS with a self-signed certificate
  — by PINNING it, not by skipping validation (ADR-24).** Pointed at `https://`, the player
  used to fail every request with `Curl error 60: Cert verify failed … UnityTls error code:
  7`. That refusal is correct, and it was the second of the two blockers keeping the meta
  hop's TLS off everywhere.

  `-cuvara-nakama-tls-cert <PEM>` / `CUVARA_NAKAMA_TLS_CERT` (and `backend.env` on Android)
  now names a certificate the client compares byte for byte against what Nakama presents.
  **This is stricter than the platform trust store, not looser**: an attacker must hold that
  certificate's private key rather than any certificate a CA will sign. Without the flag,
  Unity's own validation still decides and still refuses a self-signed Nakama — that is the
  default and it did not change.

  **There is no accept-anything mode and one cannot be configured.** `PinnedCertificateHandler`
  throws on an empty pin, `Matches` returns false for an absent one, and nothing exposes a
  "trust all" flag. A `CertificateHandler` returning `true` is `InsecureSkipVerify` with a
  Unity spelling, which ADR-24 decision 4 rules out in every environment including dev.

  **The gateway hop's answer did not transfer, which is why this is new code rather than a
  setting.** That hop is `SslStream` inside `TcpTransport`, where
  `TlsOptions.PinnedCertificate` pins a DER; this one goes through Nakama's SDK on Unity's
  HTTP stack. A Unity `CertificateHandler` is **per-request**, and the SDK's stock
  `UnityWebRequestAdapter` never assigns one and offers no hook — so the client also ships
  `PinnedHttpAdapter`, its own Nakama `IHttpAdapter`, which installs the handler on every
  request. It sets `disposeCertificateHandlerOnDispose = false`, without which the shared
  handler would be disposed after the first request and the pin would work exactly once.

  **Two limits, recorded because they are not obvious.** `CertificateHandler` is **not called
  on WebGL** — the browser performs the handshake — so a WebGL player needs a CA-issued
  certificate and pinning must not be claimed for it. And the pin is the leaf, so rotating
  Nakama's certificate is a client change, exactly as on the gateway hop.

  Pinning with the scheme left at `http` is reported as an error by
  `TransportSecurityReport` and the pin is not loaded: a pin on a plaintext hop reads as
  protection that is not there. The startup line for this hop now says which of the three
  states it is in — plaintext, https with the trust store, or https pinned to a named file.
- **Ten EditMode tests** in `Assets/Tests/Editor/NakamaCertificatePinTests.cs`, weighted
  towards **refusal**, because a pin that accepts is visible in any working deploy and a pin
  that accepts too much is visible in none. The certificate that must be rejected is a real
  second self-signed certificate **with the same subject** as the pinned one; a flipped byte
  and a truncated DER are rejected too, and the constructor is asserted to refuse an empty
  pin. What no EditMode test can cover, and so is not claimed: that Unity itself calls
  `ValidateCertificate` on a real handshake.


### Fixed (2026-09-13)

- **Every pull request was failing CI with `android-export='apk' was given but no Android
  build was selected`.** `unity-build.yml` passed `android-export` with a hard default of
  `apk` on every call, including pushes and pull requests — which select their platforms from
  the `*_BUILD_PLATFORMS` variables, and a PR selects none. The toolkit (referenced at
  `@main`, so it moves under us) began validating that combination and refused it.

  **The refusal is correct**, so this is fixed here rather than worked around there: an
  Android-only output format on a run with no Android build is a request nobody can satisfy.
  The input now passes through only what a manual dispatch actually chose, and passes nothing
  otherwise.

### Added (2026-09-13)

- **Parties and dungeon entry reach the player.** The backend half of ADR-26 shipped and was
  proven with a Go probe, which proves a server and proves nothing about whether the shipped
  client can reach it — and it could not: `party_id` existed nowhere in this client. This is
  the half that was missing.

  `Scripts/Nakama/Social/PartyService.cs` wraps the four Nakama RPCs (`party_create`,
  `party_join`, `party_leave`, `party_get`). A **transport failure and a refusal throw
  different types**: a caller that cannot tell "the party is full" from "Nakama is
  unreachable" will either retry a refusal forever or report an outage as a game rule.

  `MainSessionFlow` gains a party step **before** the world, because a dungeon instance is
  keyed by the party (ADR-26 decision 2) — there is nothing to enter until the party exists.
  A dungeon requested with **no party fails loudly** rather than falling back to the map: a
  client configured for a dungeon and quietly dropped into the open world is a
  misconfiguration that survives the test run that should have caught it.

  Driven by `-cuvara-party create|<id>` and `-cuvara-dungeon <content id>` (or `CUVARA_PARTY`
  / `CUVARA_DUNGEON`), so a **built** player can be put in a party from a script the way
  `Tools/run-clients.sh` drives everything else. Without that, testing a two-player dungeon
  needs two humans and two mice.

### Changed (2026-09-13)

- `com.cuvara.netcode` v0.36.2 → **v0.37.0** (manifest, and the lock's **`version` AND
  `hash`** — see below): `EnterWorldRequest`
  carries `party_id`, `NetworkClient.ConnectToDungeonAsync` exists, and **the party id is
  replayed on reconnect** — a rejoin that forgot it would ask for a map named after the
  dungeon content, so the player silently leaves their party behind. The JSON encoder omits
  the field when empty, so a map entry is byte-identical to what a pre-party client sent.

  **Two fields in the lock, not one.** `packages-lock.json` carries both a `version` (the git
  URL with its ref) and a `hash` (the resolved commit), and **UPM resolves the `hash`**.
  Bumping only the URL is as silently ignored as bumping only the manifest: CI built the old
  package and failed with `NetworkClient does not contain a definition for
  ConnectToDungeonAsync` against a commit that plainly contains it. The known rule was
  "manifest AND lock"; it is really "manifest AND both lock fields".
### Added (2026-09-12)

- **An Android build can now be pointed at a backend at all.** Every override this client has
  is a command-line flag or a `CUVARA_*` environment variable, and an Android app has
  **neither** — no argv, and no settable process environment without a debuggable `wrap.sh`.
  The defaults are a developer loopback (`127.0.0.1:8000`, Nakama's published `defaultkey`),
  so an Android player could only ever reach a backend that happened to match them: it could
  be built and installed, it could not be **aimed**. Measured against the dev cluster, whose
  Nakama server key is 32 characters and not `defaultkey`, so device auth could not succeed.

  `BackendCommandLine` now falls back to a `KEY=VALUE` file at
  `Application.persistentDataPath/backend.env`, using the **same `CUVARA_*` names** rather than
  a second vocabulary. Precedence is unchanged and the file sits at the bottom: command line >
  environment > file > default, so a desktop run is unaffected by a file someone forgot to
  delete. A missing file is the normal case and is silent; an unreadable one warns and is
  ignored, because a player that refuses to start over a config file is worse than one that
  starts on its defaults and says so.

  ```
  adb push backend.env /sdcard/Android/data/<package>/files/backend.env
  ```

- **`ANDROID_ABIS` selects the native architectures an Android build emits** (`arm64`,
  `armv7`, `x86_64`, comma-separated; unset keeps the project's current setting, arm64 only).
  This exists because of the emulator: every Android emulator image that runs at usable speed
  on an x86_64 host is x86_64, and the arm64-only apk this project produced **cannot install
  on one** — so without this the only way to run an Android build of this game was to own the
  phone. `ANDROID_ABIS=arm64,x86_64` installs on both, at the cost of a second IL2CPP pass and
  roughly double the native payload, which is why it is opt-in rather than the shipping
  default. An unrecognised value throws instead of silently building the wrong set: a typo
  otherwise surfaces at `adb install` time with nothing pointing back at this variable.

### Fixed (2026-09-12)

- **`PlayerBuilder` reported the wrong object's size on success.** The line read
  `Build succeeded: {summary.totalSize} bytes -> {path}`, and `summary.totalSize` is the
  build's **uncompressed content**, not the artefact: it announced `2175682249 bytes` for an
  apk that is 70 MB on disk. A consistent number about the wrong object is the hardest kind
  of wrong to notice. Both figures are now printed, each labelled, with the artefact's size
  read from disk — and a build the report calls a success while producing no file now throws,
  which is the Windows IL2CPP failure this project has already hit once (exit 0, plausible
  `.exe`, no `GameAssembly.dll`).

### Changed (2026-09-11)

- `com.cuvara.netcode` v0.36.1 → **v0.36.2** (manifest and lock): a client refused for not
  sealing now retries WITH sealing, so a default player build plays on the sealed dev fleet
  **without any flag**. It escalates and never downgrades — the runtime has exactly one
  assignment to `RequireSealedSession` and it is `= true`, with a test that scans for the
  opposite.

  Measured on k3d-rpg-dev with `GAMESERVER_SEALED=require`, three players, no flags:
  **7 passed, 0 failed**. The client log shows the whole path:

  ```
  will NOT request sealing up front …
  the game server requires a sealed session and refused this one (no_sealed_session);
    reconnecting WITH sealing
  sealed session established; the server's binding was NOT verified …
  ```

- **`TransportSecurityReport` no longer claims the gameplay hop is in the clear.** Its
  startup line said "this matches every deployed environment today (GAMESERVER_SEALED=off)",
  which stopped being true the same day dev and staging were flipped to `require` — a
  sentence that was accurate when written and wrong one deploy later. It now describes what
  the client will *request*, names what a `require` server does about it, and points the
  reader at the `sealed session established` line that settles it.

### Added (2026-09-11)

- **The shipped client can run against a game server that requires a sealed session, and
  speaks Protobuf on the wire by default.** Two flags, in the existing `-cuvara-*` /
  `CUVARA_*` style:

  | Flag | Environment | Values | Default |
  |---|---|---|---|
  | `-cuvara-sealed` | `CUVARA_SEALED` | the usual boolean spellings | **off** |
  | `-cuvara-encoding` | `CUVARA_ENCODING` | `json` \| `proto` | **`proto`** |

  `-cuvara-sealed` sets `NetworkSettings.RequireSealedSession` (ADR-22: ChaCha20-Poly1305
  over authenticated X25519, HKDF-SHA256, sequence doubling as the replay counter).
  `-cuvara-encoding` selects the codec `RegisterNetworking` registers; it has to be an
  argument to that call, because registering a second `IWireCodec` afterwards does not
  override the first — it makes VContainer fail the whole container build with "Conflict
  implementation type".

  **Why this was needed.** `GAMESERVER_SEALED` defaults to `require` on the C# game
  server and every deployed environment pins it to `off`. Turning it on for the live
  `k3d-rpg-dev` fleet on 2026-09-11 passed the Go smoketest with `-sealed -encoding proto`
  and correctly refused the JSON smoketest — and killed the real Unity client outright:
  `[DOTSNet] FATAL: Cuvara.Netcode.Client.NetworkException: gateway closed the connection
  during the handshake`, then twelve refused reconnects, 4 of 8 acceptance rows failing.
  `GameLifetimeScope` called `RegisterNetworking` with no `encoding` argument, so it took
  the package default of `WireEncoding.Json`, and `RequireSealedSession` was never set at
  all. **A JSON client can never seal** — the sealed handshake messages are absent from
  the JSON message set on purpose, so key material cannot be rendered into a
  human-readable payload — so a `require` server refuses it at the join with
  `encoding_cannot_seal`, which arrives at the client as a bare closed connection.

  **Why these defaults.** Sealing is **off** unless asked for: there is no negotiation and
  no fallback, so a client that seals against a server with sealing off waits for a hello
  that never comes and the join times out. Defaulting it on would break every dev run to
  make one environment work. Encoding defaults to **`proto`**, which does change what a
  plain run does, because (a) leaving it at JSON would make `-cuvara-sealed` a flag that
  cannot work unless a second flag is remembered alongside it, (b) Protobuf is what the
  backend defaults to and what the package's golden vectors cover, ~81% smaller on the
  wire once id interning is counted, and (c) it costs no server change — both servers
  sniff the first body byte (`0x08` Protobuf, `0x7B` JSON) and answer in kind. That last
  claim is what the unsealed acceptance run below exists to check rather than assert.
  `-cuvara-encoding json` puts the old behaviour back for a readable capture.

  The one combination that cannot work — sealing over JSON — is reported as an **error**
  at startup naming both flags, rather than silently corrected: forcing Protobuf there
  would be guessing which of the two the operator meant.

- **`TransportSecurityReport` now reports the gameplay hop too — as a request, not an
  outcome.** It previously said nothing about it, deliberately, because whether the
  session is sealed is decided at the join. That is still true and the new lines still say
  so; what changed is that the client now *asks* for something, and the request is a real
  knowable fact at startup. It logs `will REQUEST a sealed session (ADR-22) over
  protobuf` / `will NOT request sealing — gameplay frames cross this hop in the clear`,
  names the address as *assigned at join* rather than pretending to know it, and leaves
  the line that says the session **is** sealed to the netcode client, which carries the
  caveat this one cannot: the server's binding is not verified, so the session is
  confidential against a passive eavesdropper and offers nothing against an active one
  until ADR-22's pinned identity key lands.

- **`Tools/verify-multiclient.sh` takes a `--` passthrough**, the same one
  `run-clients.sh` already had, so the harness can exercise the sealed hop:
  `… -- -cuvara-sealed 1`. Without it there was no way to reach the new flags through the
  verification script at all.

  **Acceptance, run here against the live `k3d-rpg-dev` fleet — not unit tests.** A fresh
  Windows player (Mono2x, `-executeMethod PlayerBuilder.Build`, no `-bootScene`, so the
  real MainScene path) reported `[PlayerBuilder] Build succeeded: 131072079 bytes`, which
  is the line `PlayerBuilder` only prints when `BuildReport.summary.result` is
  `Succeeded`. `Tools/verify-multiclient.sh --count 3` was then run three ways:

  | Run | Fleet | Client | Result |
  |---|---|---|---|
  | (a) regression | `GAMESERVER_SEALED=off` | protobuf, unsealed | **7 passed, 0 failed, 1 not checked** |
  | (b) sealed | `GAMESERVER_SEALED=require` | protobuf, `-cuvara-sealed 1` | **7 passed, 0 failed, 1 not checked** |
  | control | `GAMESERVER_SEALED=require` | protobuf, **no** `-cuvara-sealed` | join/kick loop |

  The seven asserted rows in (a) and (b) are identical: all 3 clients reached IN WORLD, 3
  distinct Nakama user ids, all assigned the same game server, no FATAL in any log,
  `players_online=3`, 3 Redis session keys, `servers:map:map_01` holding exactly one
  member. The eighth row — mutual visibility — is the one only a human can settle and is
  reported NOT CHECKED, never folded into the pass.

  Run (a) is what makes the encoding default defensible: it is the same harness that
  passed before this change, now passing with the client speaking protobuf against an
  unchanged `off` server.

  Run (b)'s client log carries the two lines that say what actually happened, rather than
  leaving it to the exit code:

  ```
  [transport-security] game server (address assigned at join): will REQUEST a sealed session (ADR-22) over protobuf. …
  [Net] sealed session established; the server's binding was NOT verified, so this session is
        confidential against a passive eavesdropper and offers no man-in-the-middle protection
  ```

  The control exists because (b) passing does not by itself prove the flag did anything.
  It shows the flag is load-bearing, and it also **corrects the failure shape recorded
  above**: a protobuf client that does not seal is not refused *at* the join by a
  `require` server — it reaches `InWorld` and is then closed (`PeerClosed`) and
  reconnects, 21 such lines in 45 seconds, where the sealed run logged **zero**. Only the
  *JSON* client is refused outright. So the original `gateway closed the connection during
  the handshake` was the encoding, and `-cuvara-sealed` is what buys a session that
  survives.

  Fleet handling: `GAMESERVER_SEALED` is env index 5 and was patched by replacing the
  **whole** env entry object, never `/value` — index 6 is `GAMESERVER_ADVERTISE_HOST`, a
  `configMapKeyRef`, and a `/value` patch on an entry with `valueFrom` corrupts it. The
  fleet was returned to `off` and recycled afterwards; index 6 was verified intact both
  times.

### Added (2026-09-11)

- **Gateway TLS is wired to the command line, and every hop says what protects it at
  startup.** `-cuvara-gateway-tls` / `CUVARA_GATEWAY_TLS` turns on ADR-23's TLS for the
  gateway connection, and `-cuvara-gateway-tls-cert` / `CUVARA_GATEWAY_TLS_CERT` pins a PEM
  certificate for a gateway holding a self-signed one. Off by default, matching the
  gateway's own default. `-cuvara-nakama-scheme https` already existed and is unchanged.

  `TransportSecurityReport` logs one line per hop when the container is built. The client
  talks to three things — Nakama, the gateway, the game server — and each is protected by a
  different mechanism configured independently, so "the connection is encrypted" is a
  sentence that is true of one hop and believed about all three. A plaintext hop to
  loopback logs at Info and says nothing more; a plaintext hop to a **remote** host logs an
  **error** naming what crosses in the clear and the flag that fixes it, because that is a
  build shipping credentials readable by anyone on the path. A host it does not recognise
  counts as remote, so the failure direction is one warning too many rather than a silent
  plaintext link to a real server.

  It lives in `NDC.Scripts.DI` rather than beside `BackendCommandLine`: `NDC.Scripts.Session`
  references no assemblies at all, so a `using Cuvara.Netcode.Transport` there compiles in a
  hand-written csproj and fails in Unity.

### Changed (2026-09-11)

- `com.cuvara.netcode` v0.35.0 → **v0.36.1** (manifest and lock): TLS on the gateway hop
  with certificate validation that cannot be turned off, plus the fix for a pending socket
  read that ignored cancellation — which is why `NetworkSettings.ConnectTimeout` now
  actually bounds the gateway handshake instead of hanging indefinitely when the gateway
  never answers.

  Acceptance, run here rather than taken from package CI: the full EditMode suite is
  **1223/1223** against v0.36.1, and the sample's five cases were run in **play mode**
  against a real `SslStream` listener — pinned connects over Tls12 and carries a frame, an
  unpinned connection to a self-signed certificate is refused by the platform, a TLS client
  does not downgrade to a plaintext gateway, a plaintext client against a TLS gateway
  stalls rather than being refused, and the factory throws when asked for TLS with no
  options. The first is a positive control, so "everything is refused now" cannot pass for
  success.

  The `Gateway TLS Probe` sample is imported at `Assets/Samples/Cuvara Netcode/0.36.1/`.

### Changed (2026-09-08)

- `com.cuvara.netcode` v0.34.0 → **v0.35.0** (manifest and lock): the client's input send
  cadence is no longer anchored to `GameConstants.DefaultTickRate`. That constant is the
  server's SNAPSHOT rate, not its simulation rate, so the client was sending at exactly the
  snapshot cadence — the one rate at which the acknowledgement floor cannot be measured,
  because the wait term never sweeps. The cadence is now derived from the snapshot rate
  (13 Hz against 15) and the send schedule is pinned, without which the choice is unreachable
  on a frame grid. Cost: ~13% fewer uplink packets, and a direction change waits up to 76.9 ms
  instead of 66.7 ms to reach the server.
- The release also lands the floor-statistic correction, the sweep guard's sample floor, two
  reconcile counter fixes, the ack-floor rate conversion, and assembly definitions for five
  package samples. Full detail in the package CHANGELOG under 0.35.0.

- `com.cuvara.netcode` v0.33.0 → **v0.34.0** (manifest and lock): nine guards against an
  untrustworthy timebase. The staleness estimator fits a rate through two best-case anchors, a
  construction valid only if the minimum achievable delay is the same at both ends; nothing
  checked that before the result reached `SetClockRateScale`, so a displaced fit ran the client's
  base-tick clock 8.3% slow. A fitted rate must now reproduce over a doubled baseline before it
  steers the clock, the age is refused when its slope is, and a provisional age that saturates its
  clamp contributes zero instead of delivering the warm-up fallback.
- `Assets/Samples/Cuvara Netcode/0.28.1/Clock Sync Probe` removed and re-imported at 0.34.0. The
  committed 0.28.1 copy had no assembly definition, so importing the sample a second time was a
  hard compile error (CS0101) that only appears **after** a version bump - it lands on the first
  person to update, never on the person who imported. The 0.34.0 copy ships `ClockSyncProbe.asmdef`.
- `SampleImporter` takes `-samplePackage` instead of `-importPackage`. The latter is a built-in
  Unity batch-mode flag expecting a `.unitypackage` path: Unity acted on it too, failed to
  decompress the package *name* as an archive, and exited 1 **after** the sample had imported
  successfully - an exit code reporting failure for a run that worked.

- `com.cuvara.netcode` v0.32.0 → **v0.33.0** (manifest and lock): client prediction now steers on the
  measured snapshot age instead of a whole snapshot interval during the estimator's ~8 s warm-up, and
  runs its base-tick clock on the server's timebase using the already-fitted skew. Live against the dev
  stack this took the target lead from 4 base ticks to 0 and the standing clock error from 3 ticks to −1,
  halving the correction the local avatar took on every input. Sample folder re-imported at the new
  version.
- `.gitignore`: the Addressables platform folder and its `.meta` (an untracked entry in every status).

### Changed (2026-09-07)

- `com.cuvara.dots` v0.28.0 → **v0.29.0** and `com.cuvara.netcode` v0.31.1 → **v0.32.0** (manifest and
  lock together). Netcode v0.32.0 makes `RegisterNetworking()` take its dependencies, fixing a v0.31.1
  regression that made the container unbuildable for any consumer wanting its own `ITransportFactory`.
  DOTS v0.29.0 adds the Phase B Showcase sample.
- Both packages' sample scenes are imported into `Assets/Samples/` and committed, so the folder version
  records which release was exercised: `Cuvara DOTS/0.29.0/Phase B Showcase` (four offline scenes, each
  self-testing under `-showcaseAutorun`) and `Cuvara Netcode/0.32.0/Reconnect Policy Demo`.

### Added (2026-09-07)

- `Assets/BuildScripts/Editor/SampleImporter.cs` — headless UPM sample import
  (`-executeMethod SampleImporter.Import -importPackage <id> -importSample <name> [-addToBuild 1]`),
  so a package feature's sample scene can be built and run from batch mode. Documented in CLAUDE.md.

### Changed (2026-09-07)

- `com.cuvara.netcode` v0.31.0 → v0.31.1 (manifest + lock): `RegisterNetworking()` now resolves
  `NetworkClient` from a scope (VContainer ignored `DefaultTransportFactory`'s default `string`
  parameter). Required for `MainSessionDriver` / `DotsWorldBridge` injection in MainScene.
### Added (2026-09-07) — MainScene session driver

- **`MainSessionDriver`** (`Assets/Scripts/DI/`, VContainer entry point registered by
  `MainSceneScope`): on scene start authenticates the device with Nakama
  (`NakamaSessionService.AuthenticateDeviceAsync`), connects through the gateway
  (`NetworkClient.ConnectAsync(map)` via the registered `NakamaAuthProvider`), and logs the
  markers `Tools/verify-multiclient.sh` asserts on — `[DOTSNet] Auth OK, user_id=<id>` and
  `[DOTSNet] IN WORLD as <id>` — byte-identical to the netcode DOTS sample. Disposing the scope
  cancels the sequence and disconnects. MainScene therefore authenticates and joins on its own;
  `-bootScene` is no longer required for a real-path multi-client run.
- **`Scripts.Session`** assembly (`Assets/Scripts/Session/`): `BackendCommandLine` (the sample's
  flag/`CUVARA_*` resolution, now with an injectable overload) and `MainSessionFlow` (the pure
  sequence with an endpoint seam). `GameLifetimeScope` resolves the backend once and registers
  `NetworkSettings`/`NakamaSettings` from it plus a `BackendSettings` instance.
- **Per-process identity**: `NakamaSettings.DeviceId` (from `-cuvara-device`, else a per-process
  id when `-cuvara-instance` is given, else null = machine id). `NakamaSessionService` uses it as
  the default device id and `NakamaAuthProvider` skips the PlayerPrefs session restore when it is
  set — three clients on one machine share PlayerPrefs and `SystemInfo.deviceUniqueIdentifier`,
  which made their logins evict each other.
- `NakamaSessionService` constructs its `Client` with `UnityWebRequestAdapter.Instance` (the Unity
  package's documented adapter) instead of the .NET SDK's default `HttpClient` adapter, which in a
  Mono player surfaces fast connection failures as `TaskCanceledException`.
- `MainSessionFlow` reports "Cancelled" only when the session's own token is cancelled; any other
  `OperationCanceledException` (a superseded login generation, a foreign timeout token) is
  `FATAL` with its message. `MainSessionDriver` logs a probe line at start (instance, disposed,
  token cancelled, client state) and at dispose (phase + stack trace), kept for player-log
  diagnosis.
- Tests: `MainSessionFlowTests` (10, fake endpoint: phases, marker lines, auth/connect failure,
  cancel vs. foreign cancellation), `BackendCommandLineTests` (6: precedence, the exact harness
  flag set, bad port, device-id resolution).
- `com.cuvara.netcode` v0.31.1 (RegisterNetworking resolves `NetworkClient`) is required for the
  container to build; the tag did not exist at commit time, so the manifest stays at v0.31.0.

### Changed (2026-09-07)

- `com.cuvara.dots` v0.27.1 → v0.28.0 (manifest + lock): the DOTS improvement plan phases A–E
  (pool ownership, chunk epochs, module install/uninstall, config validation, lifecycle events,
  physics collector, minimap/overlay, camera policies, ingestion generations). Required by the
  production view provider and `DotsWorldBridge` on this branch.
### Added (2026-09-07) — DOTS host provider adoption (plan D12)

Requires `com.cuvara.dots` at the release cut from `integration/dots-phase-b` (>= 63bfa52:
`PooledViewAssetProvider` ownership contract + `IsRegistered`, `DotsModules`,
`ViewConfigCatalog.TryBuild`/`ViewConfigValidator`, `DotsEntityView.BeginGeneration`,
`CameraFollowBootstrap.ResetSmoothing`, `MinimapBootstrap`) and `com.cuvara.netcode` >= 0.31.0
(`NetworkClient.Reconnected`). The manifest/lock bump to that tag is a separate change; until it
lands this code does not compile against the pinned v0.27.1 and the `CUVARA_DOTS` assemblies
will report the missing members.

- **Production view provider**: `LeasedViewAssetProvider` (`Assets/Scripts/DI/Dots/`) — the
  package's `PooledViewAssetProvider` for pooling, an `IViewPrefabLoader` for prefabs, and a
  lease per key between them: loaded once on first prewarm (concurrent callers share the load),
  the Addressables handle held while any instance exists, `Release(key)` dropping pooled
  instances now and the handle only after the last acquired instance returns, `Dispose` destroying
  instances before releasing handles. `Acquire` never loads synchronously (returns `null`,
  `UnloadedAcquires`). `AddressableViewPrefabLoader` resolves view keys through the library
  asset's `AssetReferenceGameObject`s — one handle per key, released once.
- **`DotsViewLibraryAsset`** (`Assets > Create > Cuvara > DOTS View Library`, expected at
  `Assets/Resources/DotsViews/DotsViewLibrary.asset`): one entry per archetype with view key,
  Addressable prefab, pool size, scale and offsets; `BuildLibrary` generates the package's
  `ViewArchetypeLibrary`/`ViewConfig`s at session start. `DotsViewLibraryValidation` runs the
  package validator plus this game's rules (every `DotsViewArchetypes.All` archetype present,
  every server kind mapped, every entry referencing a prefab).
- **Build gate**: `Assets/BuildScripts/Editor/DotsViewLibraryBuildCheck` — `IPreprocessBuildWithReport`
  and an explicit call at the top of `PlayerBuilder.Build` — fails the build with the offending
  entries named when the library has a missing/mismatched key or a reference that does not
  resolve to a prefab. No asset at all is a warning (primitive fallback), so sample/benchmark
  players still build.
- `RegisterDots(viewRoot, world, mode, library, loader, maxActivePerKey)`:
  `DotsViewProviderMode.Production` (default) leases Addressables prefabs from the library into
  the pooled provider; `Primitive` keeps the capsule/sphere placeholder for the sample and
  benchmark scenes. A missing library asset in Production logs an error and falls back to
  primitive rather than failing every scene's container. `DotsViewLibraryReference` is
  registered so the bridge can read the chosen mode/asset.
- **Authoring tool** `Assets/BuildScripts/Editor/DotsViewLibraryAuthoring.cs`: menu
  `Cuvara > DOTS > Create Placeholder View Library`, or headless
  `-executeMethod DotsViewLibraryAuthoring.CreatePlaceholderLibrary`. Creates
  `Assets/DotsViews/Prefabs/{PlayerLocal,PlayerRemote,Mob}.prefab` (blue/green capsules, red
  sphere, own materials, no colliders), marks them Addressable in the default group as
  `dots/view/<archetype>`, writes `Assets/Resources/DotsViews/DotsViewLibrary.asset` with pool
  sizes 4/32/64 and half-height lifts, validates and logs. Idempotent; throws on validation
  errors so a batchmode run fails loudly.
- Tests (`Assets/Tests/Editor`): `LeasedViewAssetProviderTests` (10, fake loader — lease
  refcount contract), `DotsViewLibraryValidationTests` (8), `DotsRegistrationTests` gains the
  production-mode wiring test.

### Changed (2026-09-07)

- **`DotsWorldBridge`** now builds its catalog from the `DotsViewLibraryAsset` through
  `ViewConfigCatalog.TryBuild` with the provider's own `prefabExists` (`LeasedViewAssetProvider.CanProvide`
  or the primitive provider's shape table) plus `ValidateMappings` against
  `DotsViewArchetypes.ServerKindMappings`; an invalid library logs every issue and disables the
  component. Prewarm is asynchronous and the binder starts ticking only when every key is warm.
  Session modules install with `DotsModuleScope.Session`: CameraFollow (targets the local
  player's mirror via `NetworkEntitySpawned`) and, opt-in, Minimap (with a category resolver on
  the `DotsEntityView`). Teardown: prediction → `DotsNetcodeBootstrap.Uninstall(destroyMirrors: true)`
  → `DotsModules.UninstallScope(Session)` → catalog → `Release(key)` for every catalog key
  (handles drop once the view layer recycled the last instance). On `NetworkClient.Reconnected`:
  `view.BeginGeneration()`, `predictor.Reset()`, `CameraFollowBootstrap.ResetSmoothing`.
- `DotsViewArchetypes` gains `All` and `ServerKindMappings`, the single table the resolver, the
  validator and the build gate all read.
- asmdefs: `NDC.Scripts.DI` and `NDC.Tests.Editor` reference `Unity.Addressables` +
  `Unity.ResourceManager`; `BuildScript.Editor` references `NDC.Scripts.DI` + `Cuvara.DOTS.Runtime`
  under a `CUVARA_DOTS` version define.

### Changed (2026-09-07)

- `com.cuvara.netcode` v0.30.0 → v0.31.0 (manifest + lock, hash `40b3e4f`): reconnect policy by
  disconnect cause (60 s budget anchored to the server's clock, verified live with a 45 s game-server
  freeze), operation-generation guard, monotonic heartbeat clock; ability-protocol types held back
  until wired. EditMode 722/722 on this project with that package.
### Fixed

- **Login cancellation and stale completions** (`NakamaSessionService`, `NakamaAuthProvider`,
  workspace audit F09). Every Nakama SDK call now receives the caller's `CancellationToken`
  (`canceller:`), and every login re-checks it *after* the HTTP call returns, before
  `ApplySession`: a round trip that completes in the same frame as the cancel no longer
  installs a session the player backed out of. Logins run under a new
  `Scripts.Nakama.Auth.OperationGeneration`: the newest login wins, an older one that
  completes later is discarded with `OperationCanceledException`, and `SignOut()`
  invalidates anything in flight. `RestoreSessionAsync` only clears persisted tokens when it
  still owns the outcome. `NakamaAuthProvider` mints the gateway token for the session it
  captured and discards the token if the session or login generation changed underneath the
  RPC; a cancelled RPC surfaces as a cancel, not as "Nakama RPC failed".
  `Assets/Tests/Editor/OperationGenerationTests.cs` pins the guard (7 EditMode tests, pure
  C#, no delays). The netcode half of F09 — one operation guard and try/finally ownership of
  both connections in `NetworkClient` — lives in the `com.cuvara.netcode` package
  (0.31.0) and reaches this repo with the next manifest + lock bump.
### Documentation

- Add a Cuvara DOTS improvement plan covering verified pooling ownership risks,
  incomplete modules, integration boundaries, profiling, acceptance tests and
  conditional gameplay-driven extensions. Planning only; no runtime changes.
### Fixed (2026-09-07)

- `Packages/packages-lock.json` recorded the three Cuvara packages as `embedded`
  (`file:com.cuvara.*`) while `Packages/com.cuvara.*/` is gitignored, so every fresh clone
  resolved them from the manifest's git URLs at first open and rewrote the lock. The lock now
  pins the resolved commits (`dots` v0.27.1 `dfcfddc`, `netcode` v0.30.0 `051f787`,
  `uitoolkit` v0.7.2 `3c6fde9`) — the lock is what resolves, a manifest-only pin is not
  enough.
- Addressables `Default Local Group` dropped eight entries (`InventoryPopup`, `SettingsPopup`,
  `ConfirmPopup`, `MainScreen`, `InfoPopup`, `InventoryItem`, `LoadingScreen`, `SecondScreen`)
  whose GUIDs no longer exist anywhere in the project; the Addressables build had been
  cleaning them on every player build. HUD `Hud.uss.meta` / `HudView.uxml.meta` importer
  fileIDs filled in by the Unity 6 importer.
### Added (2026-09-07)

- `tools/verify-multiclient.sh --redis-container NAME`: the two Redis rows (N session keys,
  exactly one `servers:map:<id>` member — ADR-2) now run against the docker compose stack via
  `docker exec`, not only against a k3d cluster via `--kube-context`. Against `stack.sh up` they
  were printed NOT CHECKED on every run and walked by hand. The two flags are mutually exclusive;
  the SKIP message names both. CLAUDE.md gains the compose-stack invocation.

### Added (2026-09-05 to 2026-09-06)

- Cuvara packages switched to git URL dependencies with gitignored local clones
- com.cuvara.dots v0.27.1: pooling, archetype presets, camera follow, lifecycle events, minimap, physics, overlay anchors, editor window, 42 new tests
- com.cuvara.netcode v0.30.0: connection state events, diagnostics, reconnection progress, server time, content ready, ability protocol, status effects, 15 new tests
- com.cuvara.uitoolkit v0.7.2: loading progress, confirm dialog, toast service, screen transitions, settings model, 26 new tests
- rpg-mmo-server: golden vectors, pgstore cleanup, drawio labels, TEAM.md, tagged v0.9.0
- Go 1.27, .NET SDK 10.0, GitHub CLI installed
- Workspace hygiene: BuildConfig, modules, stale samples, CI fixes

### Fixed

- All CI pipelines green across 5 repos
- ADR-3 sid check and ADR-7 entity leak confirmed resolved

## [0.5.0] - 2026-09-05

### Added

- **DOTS stress benchmark** (`Assets/Scripts/Benchmark/Dots/`, CLI flags
  `-stress-pure` / `-stress-hybrid`) — measures cuvara.dots simulation + Unity.Physics
  throughput at entity tiers 100 → 100M. Pure DOTS mode (no GameObjects) hits 1,246 FPS
  at 1K entities and 81 FPS at 1M with 300K physics bodies. Hybrid mode caps views at
  50K GameObjects and runs simulation-only beyond. Memory guard auto-skips tiers that
  would exceed 60% system RAM. Batch entity creation in 64K chunks avoids single large
  allocations. Reusable `StressBenchmark` sample added to `com.cuvara.dots` v0.25.0.
- **`WireConformance` tool fixed** — source paths updated from `Scripts.Net.*` to
  `Cuvara.Netcode.*` (code moved to package), Google.Protobuf NuGet reference added.
  All 49 wire format conformance tests pass.
- **`com.cuvara.dots` bumped to v0.25.0** — `StressBenchmark` sample entry added to
  `package.json` (pure DOTS + hybrid modes, documented in `Samples~/StressBenchmark/README.md`).

### Fixed

- **Unity batch test runner** — `-quit` flag before `-runTests` caused Unity to exit
  before the test runner started. Removing `-quit` allows all 540 EditMode tests to
  execute (539 pass, 1 false failure from MCP socket noise in `NetworkEntityViewTests`).
- **Device benchmark harness** (`Assets/Scripts/Benchmark/`, `Assets/Scenes/DeviceBenchmark.unity`,
  runbook in `docs/DEVICE-BENCHMARK.md`) — the project's first instrument for client
  performance on real hardware. `BenchmarkRecorder` (new `NDC.Scripts.Benchmark` assembly;
  no netcode reference, works in any scene) samples per-frame main-thread CPU time, GC
  bytes/allocations per frame, GC collections, and per-second memory + DOTS entity count via
  `ProfilerRecorder` counters verified against this editor version's player binary, into
  preallocated struct buffers (zero steady-state managed allocation — it measures GC, it
  must not feed it). It aggregates mean/median/p95/p99 frame ms, steady-state allocs/frame,
  and GC spike counts — warm-up window and per-phase settle windows excluded — then writes
  one JSON to `persistentDataPath`, logs it on a single `[BENCH-RESULT]` line for
  `adb logcat -s Unity`, and quits. Configurable via a `BenchmarkConfig` asset (the only
  surface that reaches an Android device) with `-bench*` command-line overrides on desktop.
  The benchmark scene ramps 250 → 500 → 1000 moving view-backed entities through the game's
  own `RegisterDots()` container (new `NDC.Scripts.Benchmark.Workload` assembly; HybridViews
  sample spawning pattern over the package's Burst simulation systems, half mob / half
  player-remote, deterministic seed) and drives the real `HudView` binding path with a
  synthetic once-per-second `HudViewModel` feed. EditMode tests cover the aggregation math
  and argument parsing; a PlayMode test covers the recorder over a live player loop.
  `MaxExpectedFps` defaults to 1000 (was 240): the first live run on desktop hit 595 fps
  uncapped and truncated the buffer at 24k samples, silently losing the 1000-entity phase —
  the sizing bound must cover an uncapped desktop run, not a device target.
- **`-bench` any-scene activation** (`BenchmarkBootstrap`) — launching any player with
  `-bench` spawns a `DontDestroyOnLoad` recorder into whatever scene boots (the netcode
  DOTS sample included) with `-bench-duration`/`-bench-warmup`/`-bench-label` control.
  Default mode is rolling windows: a labeled, window-indexed JSON is written and logged at
  every window boundary while the player keeps running (a connected netcode client must
  stay up); `-bench-quit` opts into single-window-then-quit. The recorder still reads only
  engine/profiler counters — no netcode reference.
- **`PlayerBuilder -development` flag** — adds `BuildOptions.Development` for builds that
  need profiler counters in the player (the device benchmark is the consumer). Absent, the
  build is unchanged.

### Changed

- **`Tools/run-clients.sh` gained `-- ARGS...` passthrough** — everything after `--` is
  handed to every player instance verbatim, so the multi-client harness can launch with
  the `-bench` flags (or any future per-instance player flag) without editing the script.
- **`PlayerBuilder -bootScene` accepts scenes outside Build Settings** — a boot scene that
  is not in the enabled set but exists on disk is now prepended for that build only, so
  harness-only scenes (`DeviceBenchmark.unity`) can boot without ever being enabled or
  shipped. A path matching neither remains a hard error.
- **DOTS → UI Toolkit HUD bridge** (`Assets/Scripts/UI/Hud/`, docs in `docs/HUD-BRIDGE.md`) —
  ECS world data now reaches a UI Toolkit HUD through the packages' existing seams, with the
  packages staying mutually unaware. A game-side `HudStateSystem` (`SimulationSystemGroup`)
  aggregates the netcode mirrors (`NetworkEntity` + `NetworkEntityState` + `LocalTransform`)
  into a `HudState` singleton — local player hp/max-hp, 0.1-quantized position, player and
  entity counts — writing only on change so the uitoolkit bridge's chunk change filter stays
  exact. `HudBridgeSystem` (an `EcsViewModelBridge<HudState, HudSnapshot>` in
  `PresentationSystemGroup`) converts to a boundary snapshot; `HudPresenter` (the
  `IViewModelSink`) writes a `HudViewModel : BindableViewModel`; `HudView` binds the enrolled
  `HudView.uxml` via `SetBinding` + `nameof` + `Require<T>` (committed
  `Generated/HudView.uxml.g.cs`, hybrid data-binding convention). `HudWorldBridge` hosts the
  `UIDocument` and joins the lifetimes (`EcsSinkRegistration`; teardown sink → systems → view)
  — a lightweight host because no uitoolkit screen flow exists yet. New gated assembly
  `NDC.Scripts.UI.Hud.Ecs` (`CUVARA_DOTS` + `CUVARA_NETCODE` + `CUVARA_UITOOLKIT_ENTITIES`);
  the ViewModel/View halves compile with no ECS installed. Tests: EditMode
  (`HudViewModelTests`, `HudSnapshotTests`, `HudPresenterTests`, `HudEcsLifecycleTests`
  against a throwaway world) and the project's first PlayMode assembly
  (`Assets/Tests/Runtime`, `HudViewBindingTests` on a live `UIDocument`).
- **`com.cuvara.dots` wired into the client** — the package was installed but orphaned
  (in `manifest.json` and `testables`, referenced by nothing). `GameLifetimeScope` now calls
  a new `RegisterDots()` (`Assets/Scripts/DI/Dots/`): MessagePipe brokers for the package's
  five messages **before** `RegisterDotsViews` (its adapters resolve `IPublisher<T>` at
  container build), a `PrimitiveViewAssetProvider` fallback as `IViewAssetProvider` (the
  container registers no GameFoundation `IAssetsManager`/`IObjectPoolManager`, so
  `RegisterGameFoundationViewProvisioning()` cannot be used yet), `RegisterSimulationModel()`
  (binds `SharedGameLogicSimulation`, authoritative), and the session's single
  `LocalMovePredictor` built from `GameConstants`. `MainSceneScope` injects a new
  `DotsWorldBridge` scene component that hangs the netcode adapter (`DotsEntityView` +
  `DotsNetcodeBootstrap`) and prediction driver (`DotsPredictionBootstrap`) off the same
  container-owned `NetworkClient`, ticks `WorldViewBinder` per frame (no-predictor overload —
  required with the DOTS adapter), and tears down in the documented order. `NDC.Scripts.DI`
  gains the package/MessagePipe/Entities references and its own `versionDefines`
  (`CUVARA_DOTS`, `CUVARA_DOTS_VCONTAINER`, `CUVARA_DOTS_MESSAGEPIPE`, `CUVARA_NETCODE`,
  `CUVARA_SHARED_GAMELOGIC`) — defines do not flow from package asmdefs. See
  `docs/DOTS-WIRING.md` for the shape, the provider decision, and the traps respected.

- **First Assets-side test assembly** — `Assets/Tests/Editor` (`NDC.Tests.Editor`, EditMode):
  `DotsRegistrationTests` proves the container builds through `RegisterDots` and resolves the
  view layer, MessagePipe-backed publishers, the authoritative simulation model and a single
  predictor instance; `DotsBootstrapLifecycleTests` proves the bridge's install/uninstall
  sequence creates the expected group tree and singletons, is idempotent, and leaks neither
  singletons nor the catalog blob.

- **`com.cuvara.uitoolkit` bumped to 0.4.0 — hybrid data-binding convention.** Unity 6
  runtime data binding is now allowed inside the package's MVP screens, strictly as a
  View-internal detail behind the existing `IView` interfaces: a new `BindableViewModel`
  base (notify-on-real-change is mandatory — a non-notifying source is version-polled
  every UI update), the EcsHud sample retrofitted as the reference hybrid screen
  (`Root.dataSource` + `SetBinding`, `nameof` paths, `BindingMode.ToTarget`, UXML enrolled
  in the codegen), and `Documentation~/HYBRID-DATA-BINDING.md` with the per-screen
  decision table. Commands and navigation stay on `ScreenSubscriptions`; see the package
  changelog for detail.

- **Content pipeline** — item definitions now come from the game server at runtime instead
  of being something the client would ship in its build (ADR-19). The client half lives in
  `com.cuvara.netcode` as `Cuvara.Netcode.Content`, with a `Content Pipeline` sample scene
  built in UXML; see `docs/CONTENT-PIPELINE.md` and the package changelog for detail.
  - `com.cuvara.netcode` bumped to **0.17.0** for the new public namespace and sample.

### Changed

- **`com.rpgmmo.shared-gamelogic` bumped to `sgl-v0.3.1`** in both `manifest.json` and
  `packages-lock.json` (both files, because the lock is what resolves). 0.3.1 names the
  out-of-range attack rejection as the interned constant `CombatLogic.OutOfRangeRejection`
  (rpg-mmo-server#249 follow-up); the message text is unchanged (`target out of range`),
  and the client's golden vectors assert only that prefix, so no client fixture changed.

- **`com.rpgmmo.shared-gamelogic` bumped to `sgl-v0.2.1`** in both `manifest.json` and
  `packages-lock.json`, for the new `Shared.GameLogic.Content` namespace. Both files, because
  the lock is what resolves — a manifest-only bump silently keeps the old commit.
  `0.2.0` shipped that namespace without `.meta` files, so Unity never imported it and the
  client could not see `Shared.GameLogic.Content` at all; `0.2.1` is the tag that works.

- **Account recovery** (`NakamaSessionService`, `docs/ACCOUNT-RECOVERY.md`). Until now a
  character was bound to `SystemInfo.deviceUniqueIdentifier` and nothing else: reinstalling,
  wiping or replacing the phone lost it permanently, with no second credential pointing at
  the account and no support path to restore one. `NakamaAuthProvider` restored a session or
  fell back to device auth, and nothing ever attached anything durable.
  - `LinkEmailAsync` attaches a recovery credential to the *current* account, additively —
    the device id keeps working and the player is not signed out.
  - `RecoverWithEmailAsync` signs in to that account from another device.
  - `GetRecoveryEmailAsync` / `IsRecoverableAsync` report whether an account has been linked
    yet, for a settings screen to branch on.
  - `UnlinkEmailAsync` detaches it, and logs a warning: afterwards the account is device-only
    and unrecoverable again.

### Changed

- **`AuthenticateEmailAsync`'s `create` parameter lost its default**, which was `true`. That
  default is the wrong value for recovery and wrong in a way that is silent: an email Nakama
  does not recognise produces a brand-new empty account and a login that looks entirely
  successful. A player mistyping their address during recovery would land in a fresh
  character with no items and no progress, with no error raised anywhere — the client
  authenticated, the gateway resolved an identity, the session was valid, it was just the
  wrong account. Callers must now state which they mean. The method had no callers, so
  nothing broke.
  - Use `RecoverWithEmailAsync` for recovery; it pins `create: false` so an unknown email
    fails loudly instead of silently succeeding into the wrong place.

- **`unity-build-workflows` bumped `f5616af` → `c4ceb8e`** ("gate Final Report on every result,
  and fail on cancelled"). Provisional: that commit sits on the submodule repo's
  `fix/final-report-gate` branch and is not merged there yet, so the pin should be re-pointed
  once it lands.

### Fixed

- **`Assets/Scripts/UI.meta` is now tracked.** The folder it describes has been in the repo all
  along, and every sibling folder meta (`DI.meta`, `Extensions.meta`, `Nakama.meta`) was
  committed — this one never was, so Unity regenerated it with a fresh guid on every machine
  that opened the project and it kept surfacing as an untracked file.
- **Removed a duplicate `Screen Flow` sample import** at `Assets/Samples/Cuvara UIToolkit/`.
  All 11 files were byte-identical to the tracked copy under
  `Assets/Samples/Cuvara UI Toolkit/0.1.0/Screen Flow (scene)/`, but the duplicate carried no
  `.asmdef`, so its `ScreenFlowSample.cs` and `ScreenFlowSampleScope.cs` compiled into
  `Assembly-CSharp` alongside the same types in `Cuvara.UIToolkit.Samples.ScreenFlow` — the
  ghost-duplicate condition the package's own `1d28bc8` was written to break.

### Added

- **`com.cuvara.uitoolkit` vendored at v0.2.0** — screen flow system, Loading Flow sample with
  full feature coverage (push/pop/replace/popToRoot, modal overlays, model parameters, lifecycle
  hooks, back navigation, list adapter, per-scene scoping). All samples now ship assembly
  definitions so they compile on import.

## [v0.4.2] — 2026-08-21

### Fixed
- **`MainScene` was missing from every build, and the player booted the netcode sample.**
  `EditorBuildSettings` had been reduced to a single enabled scene — the vendored DOTS
  sample — when `MainScene` was dropped in f57117e alongside an unrelated sample reimport.
  Index 0 decides what the player boots, so every artifact built since then started in the
  netcode sample, and `MainScene` was not merely misordered but absent from the build
  entirely. Both scenes are enabled again, with `MainScene` at index 0.

- **Three test-harness display settings were shipping in `ProjectSettings`.** f57117e set
  them for tiling three player windows on one desktop and they were never reverted:
  `defaultScreenWidth`/`defaultScreenHeight` 800x600 -> 1024x768, `defaultIsNativeResolution`
  0 -> 1, `fullscreenMode` 3 (windowed) -> 1 (fullscreen window), `runInBackground` 1 -> 0.
  Every value is restored to what it was immediately before that commit. The web defaults
  (`defaultScreenWidthWeb`/`Height` 960x600) were not touched by f57117e and are unchanged.

- **`bundleVersion` was still `0.1.0` after two tagged releases.** It had never tracked the
  `v0.4.x` tags. Set to `0.4.2`, matching this release.

### Added
- **`PlayerBuilder` accepts `-bootScene <path>`**, which moves the named enabled scene to
  index 0 for that build only. Restoring `MainScene` to index 0 was correct for the release
  but would have broken the three-client multiplayer harness in `CLAUDE.md`, which needs a
  player that boots the DOTS sample. The flag resolves that without either scene leaving the
  build and without a committed `EditorBuildSettings` edit per harness run. An unmatched path
  fails the build rather than silently falling back to index 0. The documented harness
  command now passes it.

- **The vendor drift check now covers `com.cuvara.dots` as well as `com.cuvara.netcode`.** Both jobs
  became a two-leg matrix and the workflow was renamed `netcode-vendor-drift.yml` ->
  `vendor-drift.yml`, since it is no longer about one package. `fail-fast` is off: one package
  drifting says nothing about the other, and cancelling the second leg would hide an independent
  divergence behind the first one found.

  `com.cuvara.dots` is vendored on exactly the same terms as netcode — copied content, no shared git
  history, no submodule — and it had been uncovered for as long as it existed. Two consequences were
  already sitting in the tree when the check was extended, and neither was visible from inside the
  client:

  1. the vendored copy declared **0.21.0** while upstream had reached **0.23.0**; and
  2. at its *own* declared version it did not match upstream `v0.21.0` either — two folder `.meta`
     files had been repaired here and the repair never went back, so the copy silently differed from
     the tag it claimed to be.

  The second is the failure the check exists to catch, and it was found by hand. A check covering one
  of two vendored packages reads, to anyone glancing at a green run, as if it covers vendoring.

### Changed
- **`unity-build-workflows` submodule bumped `43229d2` -> `f5616af`** (9 commits).

  **This is hygiene, not delivery.** The three toolkit workflows this repo calls are referenced
  `@main` — `unity-pipeline.yml@main`, `unity-generate-license.yml@main`,
  `unity-license-check.yml@main` — so toolkit changes reach CI the moment they merge, with or
  without this pointer. The submodule is a local reference; `update-submodule.yml` is supposed to
  keep it current and has been failing since 2026-08-10 (the bot App has no `contents` permission,
  so it cannot push the branch its PR needs).

  Of the 9 commits, only one touches a workflow this repo runs: the `Library` cache gaining a bare
  `Library-` restore-key fallback. The rest are docs and `com.company.build-pipeline` sources —
  and that package reaches the client through a **UPM git tag** (`#v1.1.3`), not through this
  pointer, so the bump does not move it.

- **`com.cuvara.netcode` re-vendored 0.16.1 -> 0.16.3**, byte-identical to upstream `v0.16.3`.

  Test-only upstream: `0.16.2` fixed `PredictionSurfaceContractTests` resolving the prediction
  surface by name, which threw the moment a second overload existed; `0.16.3` taught
  `PredictionLatencyMeasurement` to measure the **unseeded** base tick, which it could not do
  before — it drives the predictor through `WorldViewBinder`, and the binder seeds on every
  snapshot, so every run it had ever produced was already the "after".

  That measurement is why this is worth vendoring rather than skipping. Against staging, medians
  of 3 interleaved runs, 20/20 usable samples, 60 Hz advertised and 60.0 Hz measured off the wire:
  **max correction 0.0833 world units unseeded, 0.0000 seeded**. `0.0833` is speed 5 ÷ 60 Hz —
  *exactly one base tick of movement*, which is what a one-tick phase misalignment produces, so
  the number and the documented mechanism corroborate each other. The reconcile count (140 vs 162)
  is inside the unseeded arm's own spread and is **not** a result.

  No runtime assembly changed between 0.16.1 and 0.16.3, so nothing about transport, codec,
  handshake, snapshots or prediction moves for the player.

  `Assets/Samples/Cuvara Netcode/0.16.1` was renamed to `0.16.3` and `EditorBuildSettings`
  repointed. `Samples~` is byte-identical across the two releases, so this is a rename rather than
  a re-import — but the directory name still had to move, because the imported-sample check
  compares it against the package version and a stale name is exactly the lag that once shipped a
  player ignoring every backend flag.

  `packages-lock.json` needs no edit: the package is `embedded` (`file:`), so the lock carries no
  version, only the dependency set, which is unchanged (verified).

- **`--nakama-key` is now required when running clients by hand.** The Nakama server keys were
  rotated on 2026-08-20 and each backend cluster has its own, so the flag's `defaultkey` default
  no longer authenticates anywhere.

  Documented rather than defaulted differently, because there is no value that would be right for
  every backend.

  **Correction to the first version of this entry.** It claimed omitting the flag "shows up as a
  client that never reaches `IN WORLD` rather than as anything naming the key". Measured against
  staging afterwards, that is wrong in the half that matters: the player does launch and never
  reaches `IN WORLD`, but the log names the cause outright —
  `[DOTSNet] FATAL: UnityWebRequestException: HTTP/1.1 401 Unauthorized`. The diagnosis is one
  line away, not hidden. Overstating how opaque a failure is sends the next person looking in the
  wrong place, which is the same cost as understating it.

  `Tools/run-clients.sh` already accepted `--nakama-key`; only the documented invocation needed
  it. The server-side verification harness reads the key from the cluster and exports
  `CUVARA_NAKAMA_SERVER_KEY` itself, so this applies to manual runs only.

- **`Packages/com.cuvara.dots` re-vendored 0.21.0 -> 0.23.1**, byte-identical to upstream `v0.23.1`.

  The substantive change is upstream `0.23.0`: `LocalPredictionSystem` never called
  `SeedBaseTick`, so netcode's #13 fix had no effect on the DOTS path — the only path the DOTS
  sample actually runs. netcode v0.16.0 added that call and wired its own `WorldViewBinder`; its
  CHANGELOG states that a consumer binding views itself must call it "or the feature is inert and you
  keep the defect". This system was that consumer.

  Upstream `0.23.1` is the `.meta` repair described above, which is what makes the vendored copy
  byte-identical rather than merely current.

  `packages-lock.json` needs no edit: both packages are `embedded` (`file:`), so the lock carries no
  version to bump — only the dependency set, which is unchanged. The `versionDefines` expression
  gating `CUVARA_NETCODE` moved `0.8.0` -> `0.15.0` with upstream; the vendored netcode is `0.16.1`,
  so the define still fires.

  **Not measured.** The prediction improvement is a mechanism documented by netcode plus a missing
  call that is a matter of fact, not a before/after run against a live backend.

### Added
- **`netcode-vendor-drift` gains a second job: the imported samples must match the package.** The
  existing job compares `Packages/` against the upstream *release*; this one compares
  `Assets/Samples/` against `Packages/`. Both were green while a built player ignored every
  `-cuvara-*` flag, because the fault sat between them and neither was looking there.
  It fails on any of: an imported version that is not the package's, two imported versions
  coexisting, an import whose content differs from its `Samples~` source, an import of a sample the
  package no longer declares, or an `EditorBuildSettings` scene under a stale import — that last
  being the one that actually shipped. Samples are read from `package.json`'s `samples[]` rather
  than hardcoded, so a new sample is covered the day it is declared.
  Verified by reconstructing the exact defect in a scratch tree: it reports all three faces of it
  and exits 1, and reports clean on the fixed project.

### Fixed
- **The Addressables watchdog now leaves with code 0 instead of killing the process.** The previous
  revision turned a 120-minute hang into an 8.5-minute *failure*; a build that succeeded must not
  report failure.

  **The experiment it was built for returned a result.** Measured 2026-08-21, job
  `03:03:57 → 03:12:26`:

  ```
  [AddressableBuilder] Addressables build succeeded   ← the build finished
  WATCHDOG FIRED                                      ← EditorApplication.Exit(0) then stalled
  ```

  So the deadlock **is** in managed shutdown — that was the open question, and it is now answered
  rather than assumed. `Process.Kill()` on yourself yields 137, which GameCI reads as a failed
  step, hence the wrong colour on a good build.

  `Environment.Exit` is not the fix either: it runs finalizers and AppDomain unload, which is
  precisely the machinery that is stuck. libc `_exit` returns to the kernel without touching any of
  it. The lane builds `StandaloneLinux64` inside the GameCI container, so libc is there; the
  `Process.Kill()` fallback covers anything else and is no worse than what shipped before.

  The warning is logged, then the thread sleeps two seconds before exiting: `_exit` flushes
  nothing, and without that pause the one piece of evidence that this path was taken can be lost
  with the buffer.

- **The Addressables CI job hung for the full 120-minute timeout after a build that took eight
  minutes.** Bounded to 30 seconds by a watchdog, and instrumented so the next run says which half
  of the problem it is.

  Measured from the cancelled 2026-08-20 staging run:

  | | |
  |---|---|
  | `11:28:21` | `[AddressableBuilder] Addressables build succeeded` |
  | `11:28:25` | `Cleanup mono` — teardown ran, and ran far |
  | `11:28:58` | `[AI] BufferedFileLogStorage Flush called but already disposed` |
  | `13:20:04` | cancelled by the timeout |

  **111 minutes of total silence.** The build was not slow — the process would not terminate.
  Raising `BUILD_TIMEOUT_MINUTES` would only have bought a longer wait for a dead process, and the
  job takes every platform build down with it when it is cancelled.

  `EditorApplication.Exit(0)`, added on 2026-08-12 for this exact symptom, **did help and did not
  fix it**: the 08-12 hang stopped at "Batchmode quit successfully invoked", this one reached
  "Cleanup mono", which is very late in Unity's teardown.

  **The obvious suspect does not survive contact with the evidence.** `com.ivanmurzak.unity.mcp`
  is the last thing to speak, but the Android build on the same day logs the *identical* warning
  one second after its own `Cleanup mono` and exits cleanly. Both paths run
  `-batchmode -quit -executeMethod` with the same flags. Why this one stalls is **not established**,
  and is not claimed here.

  The watchdog is a background thread, so it costs nothing when the exit works — it dies with the
  process. It is also the experiment: if a future log carries its warning line, the graceful
  shutdown stalled and the deadlock is in managed teardown; if it never appears,
  `EditorApplication.Exit` was fine and the stall is somewhere that line cannot see.

- **The built player ignored every `-cuvara-*` backend flag, because the imported sample lagged the
  package.** `Samples~` carries a `~`, so Unity never imports it; the copy Unity actually compiles
  lives in `Assets/Samples/`, is made once at import time, and **does not update when the package
  is vendored**. The project held two stale imports: `0.15.5` (complete except `BackendCommandLine`)
  and `0.15.0` (two hand-dropped files with their own GUIDs, no asmdef, landing in
  `Assembly-CSharp`). `EditorBuildSettings` pointed scene 0 at the `0.15.5` copy, so a built player
  fell back to Nakama's default `7350` and could never be pointed at a backend.
  Replaced both with a single `0.16.1` import taken from the package. GUIDs are identical between
  package and import (verified per file), so scene references survive the swap untouched — and the
  scene itself was byte-identical to the package's, so no project-local customisation was lost.
  **This is the vendoring problem one level deeper**, and the netcode drift check cannot see it:
  that check compares `Packages/` against the upstream release and says nothing about whether
  `Assets/Samples/` matches `Packages/`.
  Verified end to end against a live backend: three players, three distinct Nakama users, full
  ADR-3 flow — device auth, gateway auth, `map_01` assigned to the Agones-assigned port, direct
  dial, `IN WORLD`, prediction on — and zero references to the default port in any client log.

### Changed
- **Vendored `com.cuvara.netcode` bumped to upstream `v0.16.1`; the drift check now reports zero.**
  `BackendCommandLine` and the DOTS sample's use of it were the last client-only difference. They
  are upstream now, so the vendored copy is **byte-for-byte its upstream release** — 13 differing
  paths at the start of the day, 1 after v0.16.0, **0** now.
  `.vendor-client-only` is kept but empty, with a comment saying why: an empty allowlist is a
  statement, and the drift check reads the file. Anything added back to it needs a reason written
  next to it.
  Upstreaming rather than exempting was the right call because the allowlist deliberately cannot
  exempt a file that *differs* — only one that is *absent* — so the alternative was a check that
  reported the same known difference every week, which is how a check gets ignored.
  EditMode: **391/391**, unchanged from v0.16.0.
- **`netcode-vendor-drift` died on an allowlist containing only comments.** Emptying
  `.vendor-client-only` after upstreaming the last exemption turned a clean run into a bare
  `exit 1` with no summary and no error line. `grep` exits 1 when it matches nothing, and under
  `set -o pipefail` plus the `-e` GitHub adds to `shell: bash` that killed the job before it
  compared anything. An all-comments allowlist is a **valid** state — it means nothing is exempt —
  so the grep is now guarded. Reproduced under `bash -e` with `pipefail` before and after.
- **Vendored `com.cuvara.netcode` bumped to upstream `v0.16.0`, with no local renumbering.** The
  drift the `netcode-vendor-drift` check found is now reconciled: **13 differing paths down to 1**.
  Root cause of the original divergence was commit `31f7beb`, which vendored upstream **0.15.4** and
  **relabelled it 0.15.5** locally; upstream then released its own, different 0.15.5. The two never
  held the same content from the moment both existed, and 16 commits of client-side prediction work
  accumulated on top with no route back. **Never renumber a vendored copy** — the version field is
  the only handle the drift check has, and a local relabel makes it lie.
  The prediction work (`heldFrom` idle guard, `SeedBaseTick`, the estimator's two-observation rule)
  is now upstream in `Cuvara/Netcode` v0.16.0 rather than living only here, so a fresh install of
  the package no longer silently desyncs against the current server.
  EditMode suite before the bump: **388/388**. After: **391/391** — the three added tests are the
  public-surface contract tests that came with v0.16.0.
- **`Samples~/DOTSSample/DOTSNetworkBridge.cs` remains a declared client-only difference.** It wires
  `BackendCommandLine` into the sample, and that file is client-only harness, so the bridge cannot
  go upstream without it. The drift check reports it and will keep reporting it: `.vendor-client-only`
  exempts files that are *absent* upstream, never files that *differ*, because an exemption covering
  modifications would let real drift hide behind it.

### Added
- **`sgl-pin-check` CI: the Shared.GameLogic pin in `manifest.json` and `packages-lock.json` must
  agree.** UPM resolves the **lock**, so a manifest-only bump is silently ignored: the diff looks
  like the upgrade happened, the build stays green, and the client keeps running the old
  simulation. It also blinds the golden-vector tests, which replay fixtures read from the *pinned*
  package — bump the server's fixtures, forget the lock, and the one cross-language check that
  exists keeps passing against the stale ones. The job also verifies the pinned tag exists
  upstream and that its own `package.json` version matches the tag name (nothing on the server
  side re-verifies a tag after creation). Being *behind* the newest release is reported as
  informational, never a failure — sitting on an older release is a valid choice.
  Runs on PRs touching either file, weekly, and on `workflow_dispatch` so `rpg-mmo-server` can
  fire it when a new `sgl-v*` tag is published.
- **`netcode-vendor-drift` CI: fail when the vendored `com.cuvara.netcode` differs from its
  upstream release.** The package is vendored, not a submodule and not a subtree — it shares no
  git history with `Cuvara/Netcode`, so nothing about git can tell you the copies have diverged.
  The job reads the version from the vendored `package.json` and compares against **that tag**,
  not `main`: comparing to `main` flags every legitimate lag and stays silent on the failure that
  matters, which is two copies claiming the same version and holding different code.
  Measured on introduction: **11 files differ at `0.15.5`**, including `LocalMovePredictor.cs`,
  `TickRateEstimator.cs` and `WorldViewBinder.cs` — the prediction path that has to agree with the
  server — plus a `package.json` pinning a different `Shared.GameLogic` (`sgl-v0.1.8` upstream vs
  `sgl-v0.1.9` here). The job deliberately does **not** open a sync PR: the client copy is the one
  that is ahead, so an automated sync from upstream would delete real work. Client-only additions
  are declared in `Packages/com.cuvara.netcode/.vendor-client-only`; a declared file may be absent
  upstream but may not differ, so an exemption cannot hide a real drift.
- **`.gitignore`: ignore `/.verify/`.** The post-deploy verify suite
  (`rpg-mmo-server/backend/deploy/k8s/verify`) writes Unity test logs and NUnit XML there
  when it is pointed at this project. `*.log` already caught the logs, so only the XML
  surfaced — 5.5 MB across 16 files showing as untracked, which is noise in every
  `git status` and a standing invitation to commit run output by accident.
- **Run several built clients at once against a chosen backend.** A built player had
  no way to be told where the backend is: the DOTS sample scene carries only
  `DOTSSceneSetup`, which adds `DOTSNetworkBridge` at runtime, so the component could
  never hold anything but its own field initializers — gateway `127.0.0.1:8000`,
  Nakama `127.0.0.1:7350`, and a `SampleNakamaAuth` constructed with no arguments at
  all. Pointing a player anywhere else meant editing source and rebuilding, which is
  untenable now that the game server is an Agones pod whose port is assigned at
  scheduling time.
  - `BackendCommandLine` (DOTS sample, mirrored in the package's `Samples~` copy)
    resolves gateway host/port, Nakama scheme/host/port/server key, map id, the
    `/status` URL and the device id from the player's command line, falling back to the
    `CUVARA_*` environment variables the Editor live-backend tests already use, then to
    the previous defaults. Read once in `Start`, before anything connects; nothing runs
    per frame and no netcode behaviour changes.
  - Passing `-cuvara-map` also collapses the offered map set to that one map. With the
    scene's two maps the bridge draws a selector and waits for a click, which an
    unattended launcher cannot supply.
  - The device id is now per-process (`-cuvara-device`, else tag+pid+clock). Two
    instances sharing one Nakama identity is the failure that reads as success: the
    second login evicts the first and the survivor sits alone in a world of one.
  - `Tools/run-clients.sh` starts N players, each with its own log file, device
    identity and window, all pointed at a backend given as parameters. `--kill` stops
    them, which is required before a rebuild — a running player holds
    `lib_burst_generated.dll` open.
- `PlayerBuilder` accepts `-buildOutput <path>` in addition to `BUILD_OUTPUT_DIR`.
  Exporting the variable in a WSL shell does not put it in the environment of a Windows
  `Unity.exe`, so the build silently landed in the default `build/`; a command-line flag
  crosses that boundary.

### Fixed
- **Client and server base ticks free-run at arbitrary phase (#13).** The predictor's
  `_baseTick` started at 1 and free-ran via wall-clock accumulation, while the server's
  `current_tick` was in the hundreds of thousands. The absolute values did not matter —
  `StepDeltaTime` and `ApplyHeld` use differences — but the phase did: the hold window
  is `HoldTicks` base ticks, and where each clock's tick boundary fell relative to an
  input changed how many held steps got applied between inputs. On localhost with
  matched rates and no loss, 17 of 20 samples needed a correction of exactly 2 steps.
  Fixed by seeding `_baseTick` from the server's world tick (`WorldState.Tick`, already
  on the wire) on the first snapshot, via a new `SeedBaseTick(long)` method called from
  `WorldViewBinder` before `Reconcile`. The accumulator-driven clock in `Advance` owns
  the counter after seeding; re-seeding on every snapshot would fight it.
- `packages-lock.json` still resolved `shared-gamelogic` to `sgl-v0.1.8`. The v0.4.1
  bump changed only `manifest.json`, so the two disagreed about which version the
  project uses and the lock decides. Now pinned to `sgl-v0.1.9`
  (`514d454192355943a24b822c1441ab25b5e770e1`, the tag's actual commit).

### Removed
- `Assets/AddressableAssetsData/link.xml` is no longer tracked, and is now ignored.
  Addressables regenerates it on build and deletes it in between, so every unrelated
  commit had the chance to carry its churn — which is how it was committed in the
  first place.

## [v0.4.1] — 2026-08-15

### Changed
- Bump `shared-gamelogic` to `sgl-v0.1.9` — single-rate deadzone fix from server v1.4.1

## [v0.4.0] — 2026-08-15

### Changed
- Netcode updated v0.11.0 → v0.15.5 (tick rate from wire, held movement predictor,
  elapsed-time step, per-frame prediction fix)
- DOTS updated to v0.21.0 (per-system parallel thresholds)
- `shared-gamelogic` updated to `sgl-v0.1.8`

### Fixed

- **Local player stutter.** The netcode package advanced prediction twice per frame, so
  the predictor's clock ran at ~2x real time and the server's hold window expired in
  half the real time it should — the controlled avatar moved for part of each send
  period and stood still for the rest, at every frame rate, while remote entities stayed
  smooth. Fixed in `com.cuvara.netcode` 0.15.3; see that package's CHANGELOG for the
  measurements.
### Changed

- **Input send cadence in the DOTS sample** now runs off an `Update` accumulator instead
  of a timer loop (`UniTask.Delay`), so the delivered rate is the configured
  `inputRateHz` by construction rather than by a timer's accuracy. The send rate is a
  contract with the server, not a preference: it must be at least the server's hold
  window or the avatar stalls between sends however well prediction behaves. Verified
  afterwards at exactly **15 sends per `real=1.000s`** against an independent
  `Stopwatch`.

  **This was not the stutter, and an earlier note here claiming the timer delivered
  ~7.5 Hz was wrong.** That figure came from `ObservedInputInterval` reading 0.138 s —
  measured in the predictor's own clock, which was the thing running at 2x. In real time
  that is ~0.069 s, i.e. the timer was delivering close to the configured 15 Hz all
  along. The only independently-clocked measurement of the send rate was taken *after*
  this change, so it cannot attribute anything to it. The change stands on determinism,
  not on a repair it did not perform.

### Added

- `FrameRateCap` — optional `-targetFps N` launch override for the render frame rate.
  Uncapped by default: a 60 fps cap was tried against this stutter and measurably did
  not help, which is what ruled the frame rate out as the cause. The mechanism stays for
  pinning the rate during a measurement, and for battery and thermals.


## [0.4.0] - 2026-09-03

### Fixed

- **`NakamaAuthProvider` returned the wrong token, and failed silently**
  (`Assets/Scripts/Nakama/Auth/NakamaAuthProvider.cs`). `GetJwtAsync` returned
  `NakamaSessionService.Session.AuthToken` — the Nakama *session* token — where the
  gateway expects a *gateway* token minted by the `gateway_token` RPC. The two are
  not interchangeable, and substituting one is not a clean failure: verified against
  a live stack, the gateway **accepts** the session token (the deploy can share a
  single HS256 secret) but the user claim it reads is absent, so the session is
  established with an **empty `user_id`** and the player is nobody. Any feature
  keyed on identity — ownership, persistence, duplicate-login eviction — would have
  silently misbehaved.
  `GetJwtAsync` now exchanges the session for a gateway token via
  `Client.RpcAsync(session, "gateway_token", "{}")` and throws with a message naming
  the RPC if it fails or yields no token, rather than returning a credential that
  half-works. No signing secret is held client-side on this path.
  The payload is parsed **once**: the Unity SDK's `IApiRpc.Payload` already yields
  the inner JSON, unlike Nakama's raw HTTP API where the RPC result is a
  JSON-encoded string nested in an envelope and must be unwrapped twice. Noted in a
  comment so the next reader does not double-parse.
- **`GameLifetimeScope` registered the services but not the component, so the auth
  provider was never actually reached** (`Assets/Scripts/DI/GameLifetimeScope.cs`).
  VContainer only injects components it has been told about, so a `LifetimeScope` in the
  scene was not sufficient: `NetworkBootstrap`'s `[Inject]` never ran, it reported "no
  container found", built its own `NetworkClient`, and fell back to minting a
  development JWT — silently bypassing the `NakamaAuthProvider` registered immediately
  above it. Added `RegisterComponentInHierarchy<NetworkBootstrap>()`. Without this the
  `IAuthProvider` wiring was inert in any real scene.

- **`NakamaSessionService` documentation asserted the two tokens were the same**
  (`Assets/Scripts/Nakama/NakamaSessionService.cs`). That claim is what licensed the
  bug above. Rewritten to state what each credential is for and to spell out the
  empty-`user_id` failure mode.

### Added

- **`IAuthProvider` interface** (`Cuvara.Netcode.Auth`) — contract for JWT
  provisioning, defined in the netcode package. `NetworkClient` accepts an
  optional `IAuthProvider` via DI and exposes a new
  `ConnectAsync(mapId, ct)` overload that resolves the JWT internally.
  `DevAuthProvider` wraps `DevJwt` for local development.

- **Nakama Unity SDK integration** (`com.heroiclabs.nakama-unity` v3.9.0) —
  new `Scripts.Nakama` module (`Assets/Scripts/Nakama/`, assembly
  `NDC.Scripts.Nakama`) with VContainer DI registration.
  - `NakamaSessionService` — wrapper around the Nakama SDK `IClient`,
    registered as a singleton. Provides device auth (primary, auto-creates
    account), email auth (secondary), session token persistence in PlayerPrefs,
    and transparent token refresh via the SDK's refresh token flow.
  - `NakamaAuthProvider` — implements `IAuthProvider`, restores persisted
    session or authenticates via device ID, then returns the JWT. Registered
    as the `IAuthProvider` singleton so `NetworkClient.ConnectAsync(mapId, ct)`
    works out of the box when Nakama is wired up.
  - `NakamaSettings` — connection configuration (scheme, host, port, server
    key), defaulting to the local Nakama dev server (`http://127.0.0.1:7350`,
    `defaultkey`).
  - `NakamaRegistration.RegisterNakama()` — VContainer extension method, called
    from `GameLifetimeScope` alongside `RegisterNetworking()`.

### Changed

- **Netcode module extracted to standalone UPM package** `com.cuvara.netcode` —
  `Assets/Scripts/Net/` → `Packages/com.cuvara.netcode/Runtime/`, with its own
  `package.json`, `CHANGELOG.md`, `README.md`, tests, and documentation.
  Namespace renamed from `Scripts.Net` → `Cuvara.Netcode`. Assembly renamed from
  `NDC.Scripts.Net` → `Cuvara.Netcode.Runtime`. Demo scene and config moved to
  `Samples~/DemoBootstrap/` (import via Package Manager). Tests moved to
  `Cuvara.Netcode.Tests.Editor`. The package is embedded and auto-resolved by
  Unity; no `manifest.json` entry needed.

### Added

- **`Shared.GameLogic` is now a project dependency** —
  `com.rpgmmo.shared-gamelogic` at `sgl-v0.1.0`, resolved from the backend repo
  as a UPM git dependency with a `?path=` subfolder reference. This is the
  deterministic simulation the server runs; the client compiles the same
  **source**, which is what lets prediction and the authoritative simulation
  agree (backend ADR-10).

  Pinned to a **tag, never a branch**. A branch reference would change what the
  client predicts whenever someone pushes to the server repo, with nothing in
  this repo to attribute the change to.

  Now at **`sgl-v0.1.4`**, and verified in the Editor: `Shared.GameLogic.dll`
  appears in `Library/ScriptAssemblies`, and `Packages/packages-lock.json` is
  updated.

  `sgl-v0.1.0` resolved but produced **no assembly**. Unity treats a git package
  as immutable and will not generate `.meta` files inside one, so an asmdef
  shipped without its own `.meta` is never registered and the package's sources
  are silently ignored — no error and no assembly. `sgl-v0.1.1` ships the 19
  `.meta` files. Check for the DLL when bumping this package, not for a green
  compile: `NDC.Scripts.Net` compiled green throughout the period the package was
  producing nothing, because it did not reference it yet.

  The package's asmdef sets `noEngineReferences`, so the shared assembly cannot
  reference `UnityEngine` at all. Netcode references it, never the reverse.

- **`fma_multiply_add_discriminator` passes under Unity, and the multiply-add fix
  is confirmed load-bearing.** Running the pre-`sgl-v0.1.2` expression shape
  (`_posX + _dirX * step`) directly under the Editor's Mono JIT yields
  `0x401B473F` where the split-multiply form yields the correct `0x401B4740`, so
  without the fix Unity would compute a different position from the server on
  these inputs.

  The mechanism, however, is **not FMA contraction** — it is the same
  double-precision widening behind the original `SqrMagnitude` divergence. Both
  hypotheses predict identical bits on this vector, so it cannot separate them;
  `sqrt_negative_components` can, and there FMA predicts `0x4203EB84` while
  double intermediates predict `0x4203EB85`, which is what Unity produced. FMA
  contraction is still unobserved in Mono. The fix denies both, so nothing needs
  changing — but the vector's name oversells what it detects.

  Also worth knowing: adding a fixture case does **not** show up until the domain
  reloads. The first run after the bump reported 111 passing with the new case
  never collected, because NUnit builds `TestCaseSource` at collection time and
  the Test Runner reused the cached list. A green run whose test *count* did not
  move is not evidence.

- **The full core flow now runs end to end against the local stack**, observed in
  the Editor: gateway auth → `enter_world` → direct dial of the assigned game
  server → join → input up → keyframes and deltas down, with `ack_tick` tracking
  the sent input tick exactly (`sent 154 ack 154`) and rtt 8 ms. Documented with
  the verbatim console output in `docs/NETCODE.md`.

  Two client bugs were found by running it, both fixed here:

  - **`NetworkEndpoint.Parse` rejected a host-less `server_addr`.** The stack
    advertises `GAMESERVER_PUBLIC_ADDR=":9200"` and the gateway returns it
    verbatim, which stopped the bootstrap one step after `enter_world` with
    `server address ':9200' is not host:port`. `backend/deploy/docker-compose.yml`
    documents that the **client** normalises a bare `":9200"` to
    `127.0.0.1:9200`, and Go's `net.Dial` does it natively — which is why no
    Go-side test covered it. Now normalised to loopback, with 16 new tests.
    Loopback rather than the gateway's host on purpose: a host-less address
    reaching a real device is a server misconfiguration, and connecting to
    something merely plausible would hide it.

  - **Input and heartbeat stalled after one frame while the app was unfocused.**
    `Application.runInBackground` is off project-wide, so the player loop stops
    ticking when unfocused — `frameCount` stayed at 1 across six seconds while
    `Time.realtimeSinceStartup` advanced. Snapshots kept arriving on the socket
    threads, so the session looked healthy while nothing was being sent and the
    server would have dropped it at the 30 s pong timeout. The bootstrap now sets
    `Application.runInBackground = true`; whether the shipping player should is
    left to whoever owns the player settings.

  The snapshot log now prints `sent N ack M` side by side, because a line showing
  only the server's ack cannot distinguish "our input is not landing" from "we are
  not sending" — which is exactly what made the second bug look like the first.

- **`NDC.Scripts.Net` now references `Shared.GameLogic`, and merges snapshots with
  it.** `World/WorldState` rebuilds authoritative world state by delegating to
  `Shared.GameLogic.Systems.SnapshotMerger` — the same type the server was diffed
  against — rather than reimplementing "keyframe replaces, delta upserts and
  removes" client-side. `WorldState` is only the adapter between the wire-facing
  `ResolvedSnapshot` and the simulation type `SnapshotData`; interning is resolved
  upstream, because the shared merger keys by real entity id and knows nothing
  about handles.

  `NetworkClient.World` is merged before `SnapshotReceived` fires, and
  `NetworkClient.StateChanged` was added so a caller can narrate the two-hop
  handshake without reaching into either hop.

- **EditMode golden-vector conformance tests** (`Assets/Tests/EditMode/`,
  assembly `NDC.Tests.EditMode`). Replays the `GoldenVectors/*.json` fixtures that
  ship inside the package through `Shared.GameLogic` and compares every float
  **bit-for-bit**; the server's xUnit suite replays the same files. Read with the
  built-in `JsonUtility`, so the gate needs no extra package.

  **95 of 95 tests pass at `sgl-v0.1.2`.** (The Test Runner reports
  `TotalTests: 96`; the extra entry is a container node, not a test.)

  On its first real run, against `sgl-v0.1.1`, the gate found a genuine
  divergence and failed three vectors — `sqrt_irrational_small.sqrMagnitude`,
  `sqrt_negative_components.sqrMagnitude` and `clamped_asymmetric.x`. All three
  traced to one expression, `x * x + y * y`, in `Vec2.SqrMagnitude` and in
  `MovementSystem.ResolveDirection`'s `magSq`: C# permits a float expression to be
  evaluated at higher precision (ECMA-334 §11.3.7), .NET 10's RyuJIT evaluates
  strictly in float32, Unity's Editor Mono JIT keeps double-precision
  intermediates, and the two answers were one ULP apart. Fixed in
  `Shared.GameLogic` at `sgl-v0.1.2` with explicit per-operation `(float)` casts,
  plus the same treatment for FMA contraction in `MovementSystem.Integrate`.
  Server results were unchanged, so Unity moved onto the server's numbers — the
  right direction, the server being authoritative.

  The tests were left red until the library was fixed rather than reconciled with
  a tolerance, which would have passed and deleted the finding.

- **`Assets/Scenes/NetcodeBootstrap.unity`** — press Play and the whole core flow
  runs against a local backend, logging each step: mint a dev JWT, gateway auth,
  `enter_world`, dial the assigned game server, join, then input up and snapshots
  down. Configured by `Assets/Settings/NetworkBootstrapConfig.asset` (gateway host
  and port, user id, HS256 secret, map id, input rate), defaulting to the
  backend's own defaults — `127.0.0.1:8000`, `dev-secret-change-me`, `map_01`,
  15 Hz. The game server address is deliberately not configurable: the gateway
  hands it back from `enter_world`, and hardcoding it would bypass the assignment
  step (ADR-3).

  `Bootstrap/DevJwt` mints the token client-side, which is a **development
  shortcut, not the architecture** — Nakama issues it in the shipped design and
  the client never holds a signing secret.

  Run against a gateway already listening on `127.0.0.1:8000`, the connect,
  framing, JSON encoding and auth round-trip all worked; it stopped at
  `invalid token`, that gateway running with a different `JWT_SECRET` than
  `backend/deploy/.env` documents. The minted token was verified correct
  out-of-band. `enter_world` onward is therefore still unobserved.

- **Client networking layer** — new `NDC.Scripts.Net` assembly
  (`Assets/Scripts/Net/`), the client's first gameplay-adjacent code. Covers the
  two-hop connection (gateway for auth and map assignment, then the game server
  directly — the gateway is never in the gameplay data path, ADR-3), the
  `[4-byte big-endian length][body]` framing, per-frame encoding detection, the
  10 s / 30 s heartbeat shared by both hops, and entity-handle resolution for
  delta snapshots. Documented in `docs/NETCODE.md`.
  - Outbound encoding is latched per connection because both servers latch their
    reply encoding from the first frame they receive; inbound frames are sniffed
    per frame, because gateway eviction frames arrive as JSON whatever the
    connection latched.
  - A `kick` and the `disconnect` that follows it are reported as **one**
    eviction, not two, and `Closed` is raised exactly once per connection.
  - A join token is single-use with a 30 s TTL and is pinned to one server, so a
    join retry re-runs `enter_world` for a fresh one instead of replaying it.
  - An unresolvable entity handle rejects the whole snapshot and requests a
    keyframe. Nothing is guessed: wrong state attributed to the wrong entity is
    far harder to detect than absent state.
  - No game rules are implemented, by design. Movement, combat and validation are
    server-authoritative and belong to `Shared.GameLogic` (ADR-10); the merge of
    snapshots into world state is left to it as well.
- **`Tools/WireConformance`** — a `dotnet run` harness that compiles the
  engine-independent half of the assembly (protocol, JSON, codec, snapshot
  resolution, framing) outside Unity and asserts the wire format against bytes
  taken from the server sources. It includes those files rather than copying
  them, so it cannot drift from what ships.

### Verification

The Unity Editor has **not** compiled this code. `Tools/WireConformance` passes,
and the whole assembly compiles clean with `dotnet` against the Unity 6000.3.9f1
engine DLLs plus UniTask and VContainer sources at C# 9 / netstandard2.1 —
neither of which validates asmdef resolution, IL2CPP or platform defines.

### Documented

- The normative `Shared.GameLogic` UPM line (pinned tag, `git?path=#ref` form) is
  recorded in `docs/NETCODE.md` together with its pre-flight results. It is
  **deliberately not in `Packages/manifest.json`**: the tag does not exist yet, and
  an unresolvable git dependency fails the whole package resolve rather than just
  that entry.

### Known limitations

- Protobuf is not implemented: the codec is behind an interface and only the
  legacy JSON path exists. Both servers still accept JSON. `docs/NETCODE.md` lists
  what adding Protobuf requires.
- KCP is not implemented. A server that advertises `kcp` fails the dial with an
  explicit error rather than silently falling back to TCP, which it is not
  listening on.
- WebGL is unsupported by the TCP transport (`System.Net.Sockets` is unavailable
  there).
- Map transfer, reconnect/resume, prediction and reconciliation are out of scope
  for this change.
