# Build ledger

One row per recorded CI build. Append a row for every build whose result is relied on; never edit an old row except
to fill in a result that was pending. This file holds no host, IP, key or secret; the address of a backend is
never recorded here.

Related: [BACKEND-PROFILE.md](BACKEND-PROFILE.md) (how a backend profile is baked), [CI.md](CI.md) (which
workflow owns which gate).

## Runs

| Date | Workflow | Inputs | Run id | Head sha | Result | Artifact | Size |
|------|----------|--------|--------|----------|--------|----------|------|
| 2026-12-25 | `10-build-development.yml` | `environment=cloud-test`, `platform=Windows`, run-tests on, test-mode `All` | 51690604219 | `d6783fc` (`d6783fc9c2c5c902a4da56bf8dda4567a341539c`) | success | `IndieRPGMMOAdventure_0.5.0_4_development_windows` | 53131242 bytes (zip) |
| 2026-12-25 | `11-build-release.yml` | `platform=Windows` | 51690609495 | `d6783fc` (`d6783fc9c2c5c902a4da56bf8dda4567a341539c`) | failure (DEFERRED, HUMAN_REQUIRED) | none | n/a |
| 2026-12-25 | `10-build-development.yml` | `environment=development`, `platform=Android` | 51697055678 | `ae2850d` (`ae2850d64a7600583b02d4b807cbb08f0cd8a6d3`) | failure (environment protection) | none | n/a |
| 2026-12-25 | `10-build-development.yml` | `environment=cloud-test`, `platform=Android`, run-tests on, test-mode `All` | 51697275609 | `ae2850d` (`ae2850d64a7600583b02d4b807cbb08f0cd8a6d3`) | success | `IndieRPGMMOAdventure_0.5.0_6_development_android_apk` | 63644324 bytes (zip) |
| not dispatched | `11-build-release.yml` | `platform=Android` | none | n/a | DEFERRED, HUMAN_REQUIRED | none | n/a |

Both Windows runs: branch `feat/client/s14-client-mvp`, version 0.5.0, build number 4, Unity 6000.6.7f1.
The Android runs: same branch, Unity 6000.6.7f1; the successful one is version 0.5.0, build number 6.

### Run 51690604219 (development build, `cloud-test`)

- Jobs green: Unity Tests / All, Quality Gate, Windows / Standalone, Windows / Validate EXE. Addressables skipped.
- Artifacts (name, size of the GitHub zip in bytes):

  | Artifact | Bytes |
  |----------|-------|
  | `IndieRPGMMOAdventure_0.5.0_4_development_windows` | 53131242 |
  | `IndieRPGMMOAdventure_0.5.0_4_development_windows-logs` | 103649 |
  | `IndieRPGMMOAdventure_0.5.0_4_development_windows-manifest` | 1023 |
  | `IndieRPGMMOAdventure_0.5.0_4_development_windows-validation-report` | 458 |
  | `IndieRPGMMOAdventure_0.5.0_4_development_windows-log-summary` | 375 |
  | `unity-tests-All` | 502621 |
  | `pipeline-result-build-Windows64` | 538 |
  | `pipeline-result-validate-Windows64` | 216 |

- Unpacked player: `StandaloneWindows64/StandaloneWindows64.exe`, 131 MB on disk. The manifest records
  `artifactSha256` (of the exe) `9806abde4a406ed68647e9505852c49f6aa72a372f4f084e2aa2821affea57a2` and
  environment `Cloud-test`.
- The artifact name says `development` although the environment is `cloud-test`: toolkit v7 names artifacts by
  build type, not by environment.

### Run 51690609495 (release build)

- Failed at `Release / Resolve Build Config`, before any Unity step. Annotation: `Branch
  "feat/client/s14-client-mvp" is not allowed to deploy to production due to environment protection rules.`
- Cause: the GitHub Environment `production` has a custom branch policy that allows only `main` and `release-*`.
- Status: **DEFERRED / HUMAN_REQUIRED.** Re-dispatch from `main` or a `release-*` branch after the merge, or after
  the owner widens the policy. No `release-*` branch was created for this run.

### Run 51697055678 (Android development build, `development`)

- Date 2026-12-25, head `ae2850d64a7600583b02d4b807cbb08f0cd8a6d3`.
- Failed at `Dev / Resolve Build Config`, before any Unity step. Annotation: `Branch
  "feat/client/s14-client-mvp" is not allowed to deploy to development due to environment protection rules.`
- Cause: environment branch policies are `development` = `develop` only, `staging` = `staging` only,
  `production` = `main` and `release-*` only. `cloud-test` has no branch policy, which is why the next run uses it.
- No artifact.

### Run 51697275609 (Android development build, `cloud-test`)

- Date 2026-12-25, 00:52Z-01:40Z, head `ae2850d64a7600583b02d4b807cbb08f0cd8a6d3`, run-tests on. Result: **success.**
- Jobs green: Resolve Build Config, Validate Unity Project, Validate Unity License, Unity Tests / All, Quality Gate,
  Android / APK, Android / Validate APK, Final Report. Addressables and Release Manifest skipped.
- Unity tests: EditMode 3505 total, 3504 passed, 0 failed, 1 skipped. PlayMode 526 total, 520 passed, 0 failed,
  6 inconclusive.
- Version 0.5.0, build number 6, Unity 6000.6.7f1, builder `game-ci/unity-builder@v5`, image
  `unityci/editor:ubuntu-6000.6.7f1-android-3`.
- Artifacts (name, size of the GitHub zip in bytes):

  | Artifact | Bytes |
  |----------|-------|
  | `IndieRPGMMOAdventure_0.5.0_6_development_android_apk` | 63644324 |
  | `IndieRPGMMOAdventure_0.5.0_6_development_android_apk-logs` | 103258 |
  | `IndieRPGMMOAdventure_0.5.0_6_development_android_apk-manifest` | 1015 |
  | `IndieRPGMMOAdventure_0.5.0_6_development_android_apk-validation-report` | 550 |
  | `IndieRPGMMOAdventure_0.5.0_6_development_android_apk-log-summary` | 461 |
  | `unity-tests-All` | 504956 |
  | `pipeline-result-build-Android` | 538 |
  | `pipeline-result-validate-Android` | 213 |

- Validation report: status success, all 9 checks pass:

  | Check | Result |
  |-------|--------|
  | artifact-present | `build-artifact/Android/Android.apk` |
  | artifact-type | APK |
  | artifact-size | 63.07 MB (66128639 bytes) |
  | archive-readable | 452 entries |
  | archive-structure | `AndroidManifest.xml` present |
  | signing | signed (v2+) |
  | identity-package | `com.cuvara.indierpgmmo` |
  | identity-versionName | 0.5.0 |
  | identity-versionCode | 6 |

- The signing check reports only `signed (v2+)`. The key is the debug keystore, inferred because `ProjectSettings`
  has no custom keystore (`androidUseCustomKeystore` 0, empty keystore name).
- The manifest records `artifactSha256` `9919352dc4cbd4a898f32123ee8ec72d379bc4e492bbe5ee7235c43646116bcc` and
  environment `Cloud-test`.
- The artifact name says `development` although the environment is `cloud-test`, same as the Windows run.
- The APK was not installed on a device.

#### Scripting backend: this APK is IL2CPP, not Mono

`BuildConfig/development.json` and `BuildConfig/cloud-test.json` say `scriptingBackend` `Mono`. The CI build job does
not read that value. It runs the `game-ci/unity-builder` default `-executeMethod
UnityBuilderAction.Builder.BuildProject`, which uses `ProjectSettings`: Android `scriptingBackend` 1 = IL2CPP. The
job log shows UnityLinker (with `link.xml` inputs from `Assets/AddressableAssetsData`,
`Assets/packages-merged-link`, InputSystem and the Android player) and `il2cpp --convert-to-cpp`, output
`arm64-v8a`. So this APK **is** an IL2CPP ARM64 build with managed stripping (the stripping level is unset in
`ProjectSettings`, so the IL2CPP default Minimal applies), and the run is green: no IL2CPP or stripping failure was found.

Side effect of the same fact: the `BuildConfig` Android overlay values are not applied in this lane. The APK
package is `com.cuvara.indierpgmmo`, not `cloud-test.json`'s `com.cuvara.indierpgmmo.cloudtest`, and
`scriptingBackend` `Mono` is ignored. This is recorded as a follow-up, not fixed here.

### Android release build (`11-build-release.yml`, signed AAB)

- Status: **DEFERRED / HUMAN_REQUIRED.** Not dispatched, by run-lead decision: `production` allows only `main` and
  `release-*`, so the dispatch would fail at `Release / Resolve Build Config` exactly as the Windows release run
  51690609495 did.
- Signing, release-time items (names only): `base.json` and `production.json` set `keystoreMode` `custom` and
  `buildAppBundle` `true`, but `ProjectSettings` has `androidUseCustomKeystore` 0 and no keystore name, and the
  repository has no Android secrets (repository secrets are only `DISCORD_WEBHOOK_URL` and `UNITY_LICENSE`).
  Toolkit v7 `unity-pipeline.yml` reads `ANDROID_KEYSTORE_PASS` and `ANDROID_KEY_PASS` (`ANDROID_KEY_PASS`
  defaults to `ANDROID_KEYSTORE_PASS`); a custom keystore must also be configured.
- Lane requirement: the two secrets alone do not sign a release. Toolkit v7 passes them to Unity only on the native
  `build-engine=local` lanes and the Windows-runner docker lane (`unity-pipeline.yml`: "Native (build-engine=local)
  lanes only"; `reusable-build-platform.yml` passes them on the Windows docker and local Windows paths). The Linux
  GameCI step passes no keystore input. This repository currently resolves to that Linux lane: the Resolve Build
  Config log of run 51697275609 says `RUNNER_LABELS is empty, so no runner is named: falling back to github-hosted +
  docker`, although the repository variables are `BUILD_ENGINE=local` and `RUNNER_TYPE=self-hosted`. A release
  dispatched as is would be unsignable or still debug-signed.
- Owner action, in order: (1) name a self-hosted runner through `RUNNER_LABELS` (or the `runner-labels` input) with
  `build-engine=local`, or use the Windows docker lane; (2) configure a custom keystore in `ProjectSettings`
  (`androidUseCustomKeystore` 1, keystore name and alias) with the keystore file present on that runner, never
  committed; (3) provide `ANDROID_KEYSTORE_PASS` and `ANDROID_KEY_PASS`; (4) dispatch `11-build-release.yml`
  `platform=Android` from `main` or a `release-*` branch after the PR merges.

## Android Play Asset Delivery startup probe

The project does not use Play Asset Delivery for content. Unity's Android player still probes
the Play Asset Delivery API at startup; without it, Android launch logs an
`AssetPackManager` `ClassNotFoundException`. The native call chain was read on **6000.3.9f1**;
the symptom was observed on a **6000.6.7f1 device build** (attempt 2, development run `52020626189`).
`UnityInitApplication` calls `AndroidAssetPacks::InitManager`, then `AssetPackManager::Init`,
then `PlayAssetDeliveryUnityWrapper.init`; the wrapper constructs an asset-pack manager through
`AssetPackManagerFactory.getInstance`. No supported probe-disable switch was found.

`Assets/BuildScripts/Editor/AndroidAssetDeliveryBuildHook.cs` implements
`IPostGenerateGradleAndroidProject` for direct Android builds and exported Gradle projects. It adds
**`com.google.android.play:asset-delivery:2.3.0`** to generated `unityLibrary/build.gradle` and
applies manifest merger rules to generated `unityLibrary/src/main/AndroidManifest.xml`. The pure
transforms are in `AndroidAssetDeliveryGradle.cs` and `AndroidAssetDeliveryManifest.cs`; their
EditMode regressions are available even in editors without the Android module.

The dependency is not free of manifest effects. Its
[Google Maven POM](https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/2.3.0/asset-delivery-2.3.0.pom)
pulls `androidx.work:work-runtime:2.9.1`, `play-services-basement:18.4.0`,
`play-services-tasks:18.2.0` and `core-common:2.0.4`. The component names and permissions below
were read from `AndroidManifest.xml` inside the exact
[asset-delivery 2.3.0 AAR](https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/2.3.0/asset-delivery-2.3.0.aar)
and [work-runtime 2.9.1 AAR](https://dl.google.com/dl/android/maven2/androidx/work/work-runtime/2.9.1/work-runtime-2.9.1.aar).

For this PAD-unused client, the hook applies these rules:

- Remove `android.permission.FOREGROUND_SERVICE` and `android.permission.FOREGROUND_SERVICE_DATA_SYNC`.
- Keep `com.google.android.play.core.assetpacks.AssetPackExtractionService` and
  `com.google.android.play.core.assetpacks.ExtractionForegroundService`, both with `android:exported="false"`.
  Remove `android:foregroundServiceType` (`dataSync`) from `ExtractionForegroundService`.
- Remove `com.google.android.play.core.assetpacks.SessionStateBroadcastReceiver`.
- Remove only the `androidx.work.WorkManagerInitializer` metadata from
  `androidx.startup.InitializationProvider`; keep the provider and every other initializer.
- Remove WorkManager's `RECEIVE_BOOT_COMPLETED` and `WAKE_LOCK` additions using
  `tools:selector="androidx.work"`. Contributions required by other libraries are outside that selector.

The extraction services must remain: 2.3.0 bytecode follows
`AssetPackManagerFactory.getInstance -> d.a -> cl.a -> s.a -> internal.af.a`, which enables both
services through `PackageManager.setComponentEnabledSetting` without checking their exported status.
Removing the declarations makes Android throw for an unknown component; see the component validation in
[Android 11 PackageManagerService](https://android.googlesource.com/platform/frameworks/base/+/refs/tags/android-11.0.0_r1/services/core/java/com/android/server/pm/PackageManagerService.java).
Changing them to non-exported preserves the factory's own-process access.
`registerListener` uses `internal.n`'s dynamically registered `internal.l` receiver, so the manifest
session receiver is not required. The AAR's only `WorkManager.getInstance` call is in `y.a`, a lazy
provider wired to `cw/cv` for extraction, separate from `cl.a`'s manager construction and Unity's wrapper
initialization. Startup therefore does not require the WorkManager initializer.

The API classes and transitive libraries still ship, as do WorkManager's other services/receivers and its
`ACCESS_NETWORK_STATE` permission. The extraction services can become enabled during factory initialization
but are non-exported and are never started by this client, which never requests asset packs.
Calling foreground extraction would fail without the stripped foreground-service permission.
**No Play Console foreground-service declaration is needed for this PAD-unused build after the manifest
checks below pass.** If PAD or WorkManager use is introduced later, remove/revisit these stripping rules,
restore the required permissions, startup metadata, receiver and service type, review exported components,
and supply the Play Console foreground-service declaration before release. Re-check the bytecode and merged
manifest whenever the PAD dependency version changes, including a version supplied by another plugin.

The Android build and device rerun must prove the merged result; source-level XML tests cannot do that.
With Android SDK Build Tools on `PATH`, run these exact commands against the built APK (substitute its path):

```sh
aapt dump permissions path/to/client.apk
aapt dump xmltree path/to/client.apk AndroidManifest.xml
```

Expected: no `android.permission.FOREGROUND_SERVICE`, `android.permission.FOREGROUND_SERVICE_DATA_SYNC`,
or WorkManager-only `android.permission.RECEIVE_BOOT_COMPLETED` / `android.permission.WAKE_LOCK` in the permissions
dump; no `SessionStateBroadcastReceiver` or `androidx.work.WorkManagerInitializer` in the XML tree. Both extraction
services must be present with `android:exported` false and no `foregroundServiceType`; the startup provider and
unrelated initializers must remain. Investigate any retained boot/wake permission through the manifest merger
report to identify another owning library. A clean device launch must have neither the original
`AssetPackManager` `ClassNotFoundException` nor a replacement component/WorkManager initialization exception.
These merged-manifest and device checks remain pending until a new Android build is available.

## Follow-ups

- WebGL and Linux builds are out of this plan. WebGL cannot play realtime gameplay (browsers have no UDP).
- Android release AAB: see "Android release build" above. It needs a self-hosted `build-engine=local` runner named
  through `RUNNER_LABELS` (or the Windows docker lane), a custom keystore on that runner, and `ANDROID_KEYSTORE_PASS` /
  `ANDROID_KEY_PASS`; then dispatch from `main` or a `release-*` branch.
- `BuildConfig` overlay Android values (`scriptingBackend`, `applicationId`) are not applied by the game-ci
  builder; align `BuildConfig` with the builder or the builder with `BuildConfig`.
- Device install and boot of the Android APK has not been done.

## Baked backend profile

Since toolkit `v7.5.0`, a CI `cloud-test` build bakes the backend profile. `10-build-development.yml` passes
`BUILD_BACKEND_PROFILE=cloud-test`, `CUVARA_GATEWAY_HOST` and `CUVARA_NAKAMA_HOST` through the `build-env` input
of `unity-pipeline.yml@v7.5.0`, and `BackendProfileBaker` bakes them. The two hosts come from the **repository**
variables `CLOUD_TEST_GATEWAY_HOST` and `CLOUD_TEST_NAKAMA_HOST`. Without them the baker refuses the placeholder
host and the build fails.

The builds recorded above (runs `51690604219` and earlier) were made with toolkit v7.1.2 and are **unbaked**:
they reach a stack only through the `BackendCommandLine` runtime flags (`-cuvara-gateway-host`,
`-cuvara-gateway-port`, `-cuvara-nakama-*`, or the `CUVARA_*` fallbacks). A baked CI build has not been run yet.
See [BACKEND-PROFILE.md](BACKEND-PROFILE.md) and [CI.md](CI.md).

## Toolkit pin guard

Three things name the `unity-build-workflows` toolkit version, and they must name the same one:

- the `uses: Cuvara/unity-build-workflows/...@vX.Y.Z` line of every caller workflow,
- the `toolkit-ref` input of every caller,
- the `unity-build-workflows` submodule gitlink.

`.github/workflows/update-submodule.yml` (the file name is kept; it is no longer an updater) is a read-only guard.
It runs on `pull_request` and `push` when `unity-build-workflows`, `.gitmodules` or `.github/workflows/**` change,
and on `workflow_dispatch`. It:

1. reads the tag from every `Cuvara/unity-build-workflows` caller `uses:` line in `.github/workflows/*.yml` and
   `*.yaml`. The `@main` licence callers
   (`generate-license.yml`, `license-check.yml`) are excluded. The guard fails when the callers pin more than one
   ref or the ref is not a `vX.Y.Z` tag;
2. requires every `toolkit-ref` value to equal that tag;
3. resolves the commit of the tag with `git ls-remote` (the peeled commit of an annotated tag) and fails when the
   gitlink recorded in `HEAD` is a different commit.

So the gitlink cannot move off the pinned tag without a red check. The guard writes nothing: no push, no pull
request, no bot token. It blocks a merge only when the check `unity-build-workflows gitlink matches the pinned tag`
is a required status check on `develop`, `staging` and `release-*`; on `push` it reports after the fact. Making it
required is a repository admin action.

The previous version of this workflow was an auto-updater (weekly schedule and `repository_dispatch`). It checked
out `origin/main` of the toolkit and opened a pull request, which moved the gitlink off the pinned tag, and it
failed on a bot 403 (issue #40). The schedule, the dispatch trigger, the pull request step and the Discord
failure report are removed.

To move the toolkit to a new tag, change all three in **one commit** (the `rpg-factory` pin-bump process):

```bash
# every caller: uses: ...@vX.Y.Z and toolkit-ref: vX.Y.Z
cd unity-build-workflows && git fetch --tags && git checkout vX.Y.Z && cd ..
git add unity-build-workflows .github/workflows
```

Do not bump the submodule alone, and do not use the moving `@v7` ref.

## Boot against the cloud test stack

Result for run 51690604219 (`d6783fc`), 2026-12-25, 00:38Z-00:43Z: **PASS.** The unbaked CI artifact reached
`InWorld` using runtime flags only.

Setup:

- Player: the unpacked artifact `StandaloneWindows64/StandaloneWindows64.exe`, started directly (not through
  `Tools/run-clients.sh`).
- Stack: a scratch stack on the cloud test VM (compose project `rpgs-*`). Nakama and gateway plaintext, game
  server unsealed, no transport key. Gateway and Nakama were reached through an SSH local forward; the game
  server was reached over KCP/UDP directly.
- The stack was brought up by a one-client TestLab S01 copy (run `20261225T003948Z-S01-jyqd`, PASS) with
  `--keep-stack`; the CI player was then booted against it. The stack was torn down afterwards.

Command shape used (every value is a placeholder; take real values from your private environment, never from git):

```bash
StandaloneWindows64.exe \
  -cuvara-gateway-host <gateway-host> -cuvara-gateway-port <gateway-port> \
  -cuvara-nakama-host <nakama-host> -cuvara-nakama-port <nakama-port> \
  -cuvara-nakama-key <nakama-server-key> \
  -cuvara-map map_01 -cuvara-device <device-id> -logFile <path>
```

Alternative, several clients at once:

```bash
Tools/run-clients.sh --exe <unpacked-artifact>/StandaloneWindows64/StandaloneWindows64.exe \
  --count 1 --gateway-host <gateway-host> --gateway-port <gateway-port> \
  --nakama-host <nakama-host> --nakama-port <nakama-port> --nakama-key <nakama-server-key> \
  --map map_01
```

Player log (excerpt; the four State lines condensed into one, `[Net]` lines dropped):

```
[DOTSNet] Auth OK, user_id=56a66615-bbaf-4c70-a67c-6c8a8e0e610a
[DOTSNet] character: Hero_56a66615bba (id=59a1fff1-8284-4433-b89d-741bc73ad030, created)
[DOTSNet] State -> Authenticating / Assigning / Joining / InWorld
[DOTSNet] IN WORLD as 56a66615-bbaf-4c70-a67c-6c8a8e0e610a
```

- Game server `/status` during the boot: `players_online` 1, connections 1.
- One `InWorld` transition in about 15 s, no reconnect.
- Transport-security lines: all hops plaintext, gameplay hop KCP/UDP, transport key not set, sealing not
  requested. That is expected for this scratch stack; a sealed fleet needs `-cuvara-sealed 1`.

Limitation: this proves the unbaked CI artifact with runtime flags against a scratch stack. It does not prove
the shared long-lived cloud test stack, and it does not exercise TLS or sealing. The content and economy catalog
fetch failed during the boot (`[Economy] initial catalog load failed`, connection refused on the game server
status/content port), because only the gateway and Nakama ports were forwarded to the player; the gameplay join is
unaffected.
