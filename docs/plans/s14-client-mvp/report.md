# Run report - s14-client-mvp / client (integration)

Integration HEAD: `d1078119440494bb030b721353073c1d69aaf5f5` on `feat/client/s14-client-mvp`
Base: `origin/develop` at `27ef0bb` (fetched 2026-12-25; no commit on develop beyond the merge base, so no merge was needed)
Integrator: claude (manual start, see "Pipeline defect and manual integrator start")
Implementers and reviewers: claude for every task (Codex was down for the whole plan; reviews ran same-model)

## Goal

Close the IndieRPGMMOAdventure gap rows of the S12 owner-demo inventory: client-penpot-bridge, client-login-screen,
client-account-recovery, client-character-choice, client-inventory-screen, client-party, client-cloud-test-build and
client-platform-release-builds. Every new screen must boot in a player and appear in a screenshot. The plan also
picked up three parent requests during the run: make the client CI really run Unity tests, keep the cloud-test host
out of git, and move to com.cuvara.netcode v0.57.0 / com.cuvara.dots v0.35.1.

The branch is 31 commits over `27ef0bb` (224 files, +14656 / -119), including two develop merges made during the run
(`b0c047a` sgl-v0.14.0, `bc83ef2` s9-social-client).

## Tasks

All twelve tasks ran one after another in the same checkout, each with implement, review and QA. Verdict SHA is the
SHA the review and QA verdicts were recorded at. The first six tasks were reviewed again (delta review) at the
integration HEAD because later tasks changed shared files (`CHANGELOG.md`, `MainSceneInstaller.cs`,
`Default Local Group.asset`); their QA is the combined full EditMode run at `d107811`.

| # | Task | Commits | Review | QA | Verdict SHA |
|---|---|---|---|---|---|
| 1 | client-penpot-bridge | `ba88b87` | PASS | PASS | `d107811` |
| 2 | client-testlab-screen-capture | `3ea4f2c`, `adbf7ea`, `16d29fa`, `c066e54` | PASS | PASS | `d107811` |
| 3 | client-login-screen | `4f0e4b8`, `4b6d717`, `5d32a4b` | PASS | PASS | `d107811` |
| 4 | client-account-recovery | `0d89170`, `f30b24a`, `4a47a9a` | PASS | PASS | `d107811` |
| 5 | client-character-choice | `055a3e9`, `cec4d46` | PASS | PASS | `d107811` |
| 6 | client-inventory-screen | `7767ddc`, `a73304e` | PASS | PASS | `d107811` |
| 7 | client-party | `aab919d`, `251f890`, `949e3e4`, `a273ff8` | PASS | PASS | `a273ff8` |
| 8 | client-ci-unity-tests | `dafabe6`, `03da43b`, `0213743` | PASS | PASS | `0213743` |
| 9 | client-cloud-test-config | `ad9305d`, `d6783fc` | PASS | PASS | `d6783fc` |
| 10 | client-cloud-test-build | `94f585e`, `ae2850d` | PASS | PASS | `ae2850d` |
| 11 | client-platform-release-builds | `76396ff`, `f620ba0` | PASS | PASS | `f620ba0` |
| 12 | client-pin-netcode-dots | `d107811` | PASS | PASS | `d107811` |
| - | integration:client | - | - | PASS | `d107811` |

What each task delivered:

1. **client-penpot-bridge** - EditMode fixture `PenpotBridgeUxmlTests` loads every `Assets/UI/PenpotTest` screen,
   clones it and checks the named elements and the referenced USS and sprites. The Penpot assets are unchanged.
2. **client-testlab-screen-capture** - opt-in TestLab action that opens a registered screen by key (before auth or in
   world), captures it through the TestLab screenshot path and closes it. Compiled only under the TestLab define;
   S01 and the `[DOTSNet]` log lines are unchanged. The Shop UXML became addressable so the action can open it.
3. **client-login-screen** - MVVM Login screen (Play as guest, Sign in with email, recover entry point).
   `MainSessionDriver` waits for the choice before the gateway hop. The automatic device login is kept for TestLab
   builds and an explicit command-line choice (`LoginPolicy`), so S01 and `verify-multiclient.sh` still work.
4. **client-account-recovery** - in-world "Secure your account" popup (link email and password) reachable from the
   HUD, and a Recover account screen behind the Login screen's recover link. Inputs are validated, the password is
   masked and no credential is logged.
5. **client-character-choice** - MVVM character picker after login and before the gateway token: list, create with
   name validation, select into `CharacterSelectionState`, optional delete with a confirm dialog. The
   command-line and TestLab paths skip it.
6. **client-inventory-screen** - MVVM inventory screen over the server inventory view, opened from the gameplay
   panel's inventory toggle. Use goes through the gameplay command channel with a confirmation; there is no drop
   because the server has no drop opcode. No game rule was added on the client (ADR-10).
7. **client-party** - `PartyService` gained an RPC seam and current-party tracking with unit tests, an MVVM party
   screen (create, join by id, members, leave) opened with the P key, and an opt-in `CloudTest` integration test that
   is skipped unless the `CUVARA_CLOUDTEST_NAKAMA_*` variables are set.
8. **client-ci-unity-tests** - found why `Unity Tests / All` finished in about 2 s on docs-only changes (the
   `01-ci-docs.yml` shim) and documented the real Unity test gate in `docs/CI.md`. A temporary `workflow_dispatch`
   trigger was added and removed again because the toolkit rejects platform `None`.
9. **client-cloud-test-config** - `BuildConfig/cloud-test.json` holds a placeholder host that the build refuses to
   bake; a local untracked overlay or the `CUVARA_*` environment overrides supply the address. A `cloud-test`
   GitHub environment is offered to the build workflows.
10. **client-cloud-test-build** - dispatched the Windows cloud-test development build and the Windows release build
    and recorded both in `docs/BUILDS.md`, including a boot of the CI artifact against a scratch stack.
11. **client-platform-release-builds** - dispatched the Android development builds and recorded them in
    `docs/BUILDS.md`; the signed Android release AAB is deferred (owner gate, see below).
12. **client-pin-netcode-dots** - moved `com.cuvara.netcode` to v0.57.0 and `com.cuvara.dots` to v0.35.1 in both
    `Packages/manifest.json` and `Packages/packages-lock.json`, and resynced the DOTS Sample copy. The editor log
    resolves netcode v0.57.0 (`804ae2f1`) and dots v0.35.1 (`1f87b692`). `com.cuvara.uitoolkit` and SGL were not moved.

## Checks

| Check | State | Evidence |
|---|---|---|
| Full EditMode suite at `d107811` | PASS | Unity 6000.6.7f1 batchmode, `-runTests -testPlatform EditMode`, CI=true, UNITY_MCP_KEEP_CONNECTED=false, unity-test lock held: 3549 total, 3548 passed, 0 failed, 1 skipped, 55.7 s, exit 0 |
| Skipped case | expected | `PartyServiceCloudTests.TwoPlayers_CreateJoinGetLeave` needs the `CUVARA_CLOUDTEST_NAKAMA_*` variables and a live Nakama |
| Per-area counts at `d107811` | PASS | PenpotBridge 6; TestLab 21; Login 44 plus SessionRecovery 15; Account 91; Characters 68; Inventory 30; Party and ContainerResolution 137 passed, 1 skipped |
| Party CloudTest, run once with the variables set | PASS | `TwoPlayers_CreateJoinGetLeave` 1/1 against a scratch Nakama (client-party QA) |
| testlab S01, plan level | PASS | Run `20261224T234500Z-S01-khvv`: 13 pass, 0 fail, 0 inconclusive, 2 info; 3 clients in world in 7.0 s; 3 Redis session keys, 1 map member; provenance PASS. Scratch stack at server develop with SGL 0.14.0, matching the client pin |
| testlab S01, one-client copy for the cloud-test boot | PASS | Run `20261225T003948Z-S01-jyqd`; it brought up the scratch stack the CI artifact was booted against |
| Windows cloud-test development build | PASS | `10-build-development.yml`, run 51690604219 at `d6783fc`, artifact `IndieRPGMMOAdventure_0.5.0_4_development_windows`. The unbaked artifact reached `InWorld` with runtime flags only |
| Windows release build | DEFERRED | `11-build-release.yml`, run 51690609495 at `d6783fc`, failed at `Release / Resolve Build Config`: the `production` environment allows only `main` and `release-*` (owner gate) |
| Android development build, `development` environment | FAIL (environment protection) | `10-build-development.yml`, run 51697055678 at `ae2850d`: the `development` environment does not allow this branch |
| Android development build, `cloud-test` environment | PASS | `10-build-development.yml`, run 51697275609 at `ae2850d`, artifact `IndieRPGMMOAdventure_0.5.0_6_development_android_apk`, APK validation passed. Device install not done |
| PR CI (`01-ci.yml`, package pins, UXML drift) | see the PR | Runs on the pull request into `develop` |

The full EditMode run was not repeated for integration: `origin/develop` had not moved, so the integration HEAD is the
same commit the combined QA ran at.

## Screenshots

Captured with the TestLab screen-capture action from a player built at `0213743` (CI/docs-only over `a273ff8`;
no screen code in this repository changed after it), 1280x720, against the scratch stack.

| Screen | Phase | File | Note |
|---|---|---|---|
| Login | before auth | [shots/login.png](shots/login.png) | Play as guest, email sign-in, recover link |
| Recover account | before auth | [shots/recover-account.png](shots/recover-account.png) | Email, password, Recover account, Back |
| Secure your account | in world | [shots/secure-account.png](shots/secure-account.png) | Link email popup over the world |
| Character picker | in world | [shots/character-picker.png](shots/character-picker.png) | Caught in its loading state (`Please wait...`), no roster rendered |
| Inventory | in world | [shots/inventory.png](shots/inventory.png) | Empty bag, detail pane, Refresh and Close |
| Party | in world | [shots/party.png](shots/party.png) | Not in a party, Create party, Join by party ID |

## Pipeline defect and manual integrator start

`factory-pipeline.py dispatch --phase integrate` refused to start the integrator ("6 task(s) of client not
integrated"). The cause is in `own_start()` (`factory-pipeline.py:6054-6068`): in a repository without per-task
worktrees, a task's own commits are taken to start at its predecessor's QA SHA. When the first six tasks' QA verdicts
were moved to the integration HEAD after their delta reviews, each successor appeared to own no commits, and
testlab-screen-capture, login, account-recovery, character-choice, inventory and party read as "pending" although
their review and QA verdicts were PASS. The delta-review instructions of the pipeline lead to this state, so no
verdict could make the chain read as integrated.

With the parent run's approval (option A), the run lead started this integrator session by hand with the same brief
as `dispatch --phase integrate`. The fix to `own_start()` belongs to the rpg-factory repository and is owned by the
parent run; this plan did not touch it.

## Owner gates

- **GitHub Environment `cloud-test` variables.** `CLOUD_TEST_GATEWAY_HOST` and `CLOUD_TEST_NAKAMA_HOST` need values
  set by the owner on the environment. Even when set, they do not reach the build yet (next item).
- **Toolkit v7 limits (upstream `unity-build-workflows`).** The toolkit cannot pass build environment variables or
  `-backendProfile` into the Unity build step, so a CI cloud-test build bakes no backend profile and reaches a stack
  through runtime flags only. A `workflow_dispatch` of `01-ci.yml` fails with "Unknown platform 'None'".
- **Release builds.** The Windows release build and the signed Android IL2CPP AAB run only after merge, from
  `staging`/`main`, and the AAB also needs a signing runner lane. The `production` and `development` environment
  branch policies were not changed by this plan, and no `release-*` branch was created.

## Follow-ups

- `MainSceneInstaller.cs` has nested adapters; `ContainerResolutionTests` does not cover the new registrations.
- Place the HUD account entry ("Secure account") after the MVVM rollout.
- The gameplay panel's inline inventory list stays visible beside the inventory screen; a second inventory screen
  can be pushed when Shop covers Inventory.
- Recover-then-picker ordering (`RecoverAccountViewModel.cs:182-183` completes the login gate, then pops its screens;
  `MainSessionDriver` pushes the picker; `ScreenNavigator.AcquireGateAsync` is not FIFO). Safe by code reading on the
  real path, because `AuthenticateDeviceAsync` is a network call that lets the pops take the gate first. **NOT
  CHECKED at runtime**, and no test covers an endpoint that completes synchronously.
- `docs/CI.md` review nits; the `01-ci-docs.yml` shim job name collides with the real `CI / Unity Tests / All` check.
- Stale text: `docs/SESSION-RECOVERY.md:71` and `Assets/Scripts/DI/SessionStatusOverlay.cs:16` still say the client
  has no login screen.
- Android: the `BuildConfig` overlay values (`scriptingBackend`, `applicationId`) are not applied by the CI build
  lane; the APK was not installed on a device. WebGL and Linux builds were out of scope.
- rpg-factory `factory-pipeline.py` `own_start()` defect (above); the parent run owns the fix.
