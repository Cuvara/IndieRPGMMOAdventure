# Unity 6000.6.7f1 compile report (client-thirdparty)

The full compile of the client on Unity 6000.6.7f1, after the third-party pins and the `com.gdk.core`
submodule fixes. Plan `unity-6000-6`, task `client-thirdparty`. This page describes **run 2**, the
current result. Run 1, which found one third-party error, is summarised in [Run 1](#run-1).

## How it was produced

- Editor: Unity 6000.6.7f1 (`b22767f04f04`), one batch run, 2026-11-30 16:05-16:11:
  `Unity.exe -batchmode -quit -projectPath C:/Workspaces/UnityIndie/IndieRPGMMOAdventure -logFile C:/Workspaces/UnityIndie/IndieRPGMMOAdventure/Builds/compile-6000.6.7f1.log`
- Branch `chore/unity-6000.6.7f1` at `9bd0eff`, with `com.gdk.core` at `1ecd3dcf` and `com.gdk.3rd` at
  `d00fc97`.
- Log: `Builds/compile-6000.6.7f1.log` (gitignored, 16647 lines). Run 1's log is kept as
  `Builds/compile-6000.6.7f1.run1.log`.
- The compile finished (`AssetDatabase: script compilation time: 31.9s`, log line 1930), and the log reached
  `Batchmode quit successfully invoked` and `Cleanup mono`. The editor then hung on shutdown and was stopped
  by PID, so the process exit code is a forced one and says nothing about the compile. The compile result
  comes from the log and from Bee.
- Package Manager resolved the pinned set directly this time (log lines 164-273), with no stale
  resolution from `Library/` first: UniTask 2.5.11, R3 1.3.1, MessagePipe 1.8.2, MessagePipe.VContainer
  1.8.2, VContainer `#1.18.0`.
- Per-assembly status comes from Bee's build graph (`Library/Bee/1900b0aE.dag.json`) and node results
  (`Library/Bee/tundra.log.json`). Each assembly is in one of four states:
  - **compiled**: compiled in this run without errors.
  - **up-to-date**: not rebuilt because its inputs are unchanged since an earlier successful 6000.6.7f1
    compile in the same `Library/` (run 1, or the 11:09-11:11 upgrade compile). Its output DLL is
    present. This counts as compiling clean.
  - **FAILED**: compiled and produced `error CS`.
  - **BLOCKED**: never compiled, because an assembly it references failed.

## Result

**Zero compile errors. Every one of the 251 assemblies compiles on 6000.6.7f1, and none is BLOCKED.** The
log has 0 `error CS` lines. The 32 assemblies that run 1 blocked compiled for the first time on 6000.6.7f1
in this run, so this is the complete error set, not only the first one.

| State | Run 2 | Run 1 |
|---|---|---|
| compiled | 34 | 55 |
| up-to-date | 217 | 163 |
| FAILED | 0 | 1 (`GameFoundation.Utilities`) |
| BLOCKED | 0 | 32 |
| total | 251 | 251 |

The 34 assemblies compiled in this run are the 32 that run 1 blocked, plus `GameFoundation.Utilities` and
`OSA.Core`, whose sources changed in `com.gdk.core` `1ecd3dcf`.

`error CS` count by assembly (deduplicated):

| Group | Assembly | Errors | State |
|---|---|---|---|
| third-party `com.cysharp.*` | UniTask, UniTask.Addressables, UniTask.DOTween, UniTask.Editor, UniTask.Linq, UniTask.TextMeshPro, R3.Unity, R3.Unity.Editor, R3.Unity.TextMeshPro, R3.Unity.XRInteractionToolkit, MessagePipe, MessagePipe.Editor, MessagePipe.VContainer | 0 | up-to-date |
| third-party `jp.hadashikick.vcontainer` | VContainer, VContainer.Editor | 0 | up-to-date |
| third-party `com.gdk.core` | GameFoundation.Utilities, OSA.Core | 0 | compiled (sources changed) |
| third-party `com.gdk.core` | GameFoundation.Script, GameFoundation.Editor, GameFoundation.BlueprintFlow, GameFoundation.BlueprintFlow.Editor, GameFoundation.UIModule, GameFoundation.UIModule.UITK, GameFoundation.UIModule.UITK.Tests, GameFoundation.UIModule.UITK.Editor.Tests | 0 | compiled (was BLOCKED) |
| third-party `com.gdk.core` | GameFoundation.DI, GameFoundation.Models, GameFoundation.Signals, GameFoundation.UserData, OSA.Utilities, OSA.Utilities.Editor, OSA.Core.Editor, GameFoundation.Packages.DefaultPlayables, Sirenix.OdinInspector.CompatibilityLayer, Sirenix.OdinInspector.CompatibilityLayer.Editor, Sirenix.OdinInspector.Modules.Unity.Addressables | 0 | up-to-date |
| third-party `com.gdk.3rd` | 3rd.Configs, 3rd.Editor, 3rd.IAP, 3rd.RemoteConfig, 3rd.RemoteConfig.ByteBrew, 3rd.RemoteConfig.DI, 3rd.RemoteConfig.FireBase, 3rd.ServiceImplementation.Adjust, 3rd.ServiceImplementation.Ads, 3rd.ServiceImplementation.Appsflyer, 3rdCore.Ads, 3rdCore.Analytic, 3rdCore.Analytic.Editor, ByteBrewTracker, FacebookSDK, FirebaseTracker | 0 | compiled (was BLOCKED) |
| third-party `com.gdk.3rd` | 3rd.Configs.Editor | 0 | up-to-date |
| third-party `com.frostbun.unit.*` | UniT.Data, .Data.DI, .Extensions, .Extensions.Addressables, .Logging, .Logging.DI, .Pooling, .Pooling.DI, .ResourceManagement, .ResourceManagement.DI | 0 | up-to-date |
| `Cuvara.DOTS*` | all 15 (Cuvara.DOTS.Runtime, .DI, .Editor, .GameFoundation, .GameLogic, .Netcode, .Netcode.Prediction, .Physics, .Tests.*) | 0 | up-to-date |
| `Cuvara.Netcode*` | Cuvara.Netcode.Runtime, .Bootstrap, .DI, .Tests.Editor, .Tests.PlayMode | 0 | up-to-date |
| `Cuvara.UIToolkit*` | all 13 (Cuvara.UIToolkit, .Ecs, .Editor, .Motion, .Prototype, .VContainer, .TestSupport, and their tests) | 0 | up-to-date |
| other dependency | Shared.GameLogic (`sgl-v0.8.0`), NakamaRuntime, NakamaEditor | 0 | up-to-date |
| client (`Assets/`) | NDC.Scripts.DI, NDC.Scripts.Nakama.Economy, NDC.Scripts.Benchmark.Workload, NDC.TestLab, NDC.Tests.Editor, BuildScript.Editor, Assembly-CSharp, Assembly-CSharp-Editor | 0 | compiled (was BLOCKED) |
| client (`Assets/`) | the other 22 (NDC.Scripts, .Gameplay, .Input, .Integration.Dots, .Nakama, .Session, .UI, .UI.Hud.Ecs, .Benchmark, .Benchmark.Dots, NDC.Tests.Runtime, NDC.TestLab.Editor, BuildScript.Runtime, Cuvara.ContentBuild.Editor, Cuvara.ContentBuild.Tests.Editor, DOTSSample, GatewayTlsProbe, ReconnectPolicyDemo, ClockSyncProbe, Cuvara.DOTS.Samples.PhaseBShowcase (+ .Netcode, .Physics)) | 0 | up-to-date |

The rest are 113 Unity assemblies (`Unity.*`, `UnityEngine.*`, `UnityEditor.*`), DOTween (3),
`Company.BuildPipeline.Editor`, `Extensions.Unity.PlayerPrefsEx` and `com.IvanMurzak.Unity.MCP.*` (4).
All of them are up-to-date with 0 errors.

## Every remaining error

**None.** No assembly in any group has an `error CS`, and no assembly is BLOCKED:

- Third-party (`com.cysharp.*`, `jp.hadashikick.vcontainer`, `com.gdk.core`, `com.gdk.3rd`): none.
  `com.gdk.3rd` is now verified: all 17 of its assemblies compile.
- `Cuvara.DOTS*` (`com.cuvara.dots` v0.33.0), `Cuvara.Netcode*` (`com.cuvara.netcode` v0.50.0),
  `Cuvara.UIToolkit*` (`com.cuvara.uitoolkit` v0.9.0): none.
- The client's own assemblies: none, in all 30.

## Warnings and other observations (not errors)

- 17 distinct `warning CS` (34 log lines; each is printed twice). None blocks the compile. The 6000.6
  deprecations among them are the follow-up work for a clean upgrade:

  | Location | Code | Cause |
  |---|---|---|
  | `Assets/BuildScripts/Editor/PlayerBuilder.cs:352` | CS0618 | `AndroidArchitecture.X86_64` is obsolete ("no longer supported") |
  | `Assets/Scripts/DI/EconomyUiHost.cs:61` (2) | CS0618 | `FindObjectsByType<T>(FindObjectsSortMode)` and `FindObjectsSortMode` are deprecated |
  | `Assets/Tests/Editor/Economy/ShopScreen/ShopScreenTests.cs:54,61,75,76` (6) | CS0067 | test doubles declare events that are never raised (not a 6000.6 issue) |
  | `Packages/com.gdk.3rd/Core/AdsServices/Native/NativeAdsView.cs:17` | CS0414 | `refreshSeconds` assigned but never read (not a 6000.6 issue) |
  | `Packages/com.gdk.3rd/ServiceImplementation/Configs/Ads/AppLovinSettings.cs:34`, `.../Configs/Common/UnityPackageHelper.cs:63` | CS0618 | `AssetDatabase.ImportPackage(string, bool)` is obsolete; use `AssetPackage.Package.Import` |
  | `Packages/com.gdk.core/.../OSA/Core/Scripts/Core/OSA.cs:669`, `Scripts/UIModule/ScreenFlow/Managers/ScreenManager.cs:193`, `Scripts/UIModule/Utilities/UIStuff/RotateUIFollowOrientation.cs:18`, `Scripts/UIModuleUITK/Managers/UIToolkitScreenViewBackend.cs:63` | CS0618 | `Object.FindObjectOfType<T>()` is deprecated; use `FindAnyObjectByType` |
  | `Packages/com.gdk.core/Scripts/UIModule/Utilities/CameraStacker.cs:58` | CS0618 | `Object.FindObjectsOfType<T>()` is deprecated; use `FindObjectsByType` |

  The Unity analyzers add UAC1002 (18 lines), UAC0009 (4), UAC0005 (2), UAC1001 (2) and UAC1015 (2).
- The same 18 `com.gdk.core` plugin `.meta` files as in run 1 (7 under `Plugins/Demigiant`, 11 under
  `Plugins/Sirenix`) carry `PluginImporter` version 1, below the 6000.6 minimum (2). Unity asks for them to
  be re-saved, and did not rewrite them.
- **Files the batch run rewrote** (left untouched, unstaged and unreverted; for the run lead to decide):
  - `ProjectSettings/ProjectVersion.txt`: 6000.3.9f1 -> 6000.6.7f1. It belongs to task client-6000-6, so
    this hunk must be reverted before committing here.
  - `ProjectSettings/EditorBuildSettings.asset`: removes `m_UseUCBPForAssetBundles: 0`.
  - `ProjectSettings/ProjectAuditorSettings.asset`: new, untracked.
  - `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` (84 lines changed).
  - 7 `Assets/UI/PenpotTest/Art/*.png.meta` files: the texture importer's sprite tables gain an
    `internalIDToNameTable` entry.
  - Inside the `com.gdk.core` submodule (its working tree, not its commit): 10 texture `.meta` files under
    `Editor/Tools/ViewCreatorWizard`, `Plugins/Com.TheFallenGames/OSA` and `Plugins/Demigiant/DOTweenPro
    Examples`, upgraded from the old `fileIDToRecycleName` format. The client therefore shows
    `m Packages/com.gdk.core`; the gitlink itself is unchanged at `1ecd3dcf`.
  - The owner's 4 pre-existing edits (`GameplayPanelView.uxml.g.cs`, `HudView.uxml.g.cs`, the two
    `SourceSansPro-* SDF.asset` files) are still there.

## Run 1

The first batch open (11:30-11:33, `com.gdk.core` at `ee2d449f`; log now `Builds/compile-6000.6.7f1.run1.log`)
compiled 55 assemblies, found 163 up to date, and failed in one place:

| Assembly | Location | Code | Cause |
|---|---|---|---|
| GameFoundation.Utilities | `Packages/com.gdk.core/Scripts/Utilities/SoundManager/SoundManager.cs:461:174` | CS0619 | `Object.GetInstanceID()` is obsolete-as-error on 6000.6 ("Use GetEntityId instead") |

That one error blocked 32 assemblies: 8 more in `com.gdk.core`, 16 in `com.gdk.3rd` and 8 of the client's
own (NDC.Scripts.DI, NDC.Scripts.Nakama.Economy, NDC.Scripts.Benchmark.Workload, NDC.TestLab,
NDC.Tests.Editor, BuildScript.Editor, Assembly-CSharp, Assembly-CSharp-Editor). The Cuvara packages had no
errors and nothing in them was blocked.

**What fixed it:** `com.gdk.core` commit `1ecd3dcf` ("fix: use entity IDs for Unity 6000.6", branch
`chore/unity-6000.6.7f1`) switches `SoundManager.cs:461` and two `DEBUG_EVENTS` log calls in OSA
`ScrollbarFixer8.cs` to `GetEntityId()` on 6000.6, and the client's gitlink moved to it in `9bd0eff`.
Run 2 then compiled all 32 previously blocked assemblies with no new error.

## Chosen third-party versions

`manifest.json` and `packages-lock.json` agree on every pin below, and run 2's Package Manager resolved
exactly these versions (log lines 173-176, 273). The details are in `client-thirdparty-pins-note.md` in the
pipeline state directory.

| Package | Was | Now | Lock | Why this version |
|---|---|---|---|---|
| `com.cysharp.unitask` | 2.5.10 | **2.5.11** | 2.5.11 (OpenUPM; tag commit `2e993ff1`) | The next tag after 2.5.10. `UniTaskTrackerTreeView.cs:13-16` aliases the TreeView types to their generic `int` variants under `UNITY_6000_2_OR_NEWER`, which fixes the CS0619 TreeView errors. |
| `com.cysharp.r3` | 1.3.0 (transitive) | **1.3.1** (direct) | 1.3.1 (tag commit `f6eed2dd`) | The next tag after 1.3.0. `ObservableTrackerTreeView.cs:11-14` has the same TreeView alias for 6000.2+. It is pinned directly because the transitive 1.3.0 did not compile. |
| `com.cysharp.messagepipe` | 1.8.1 | **1.8.2** | 1.8.2 (tag commit `58516c36`) | The next tag after 1.8.1. `MessagePipeDiagnosticsInfoTreeView.cs:13-16` has the TreeView alias for 6000.2+. |
| `com.cysharp.messagepipe.vcontainer` | 1.8.1 | **1.8.2** | 1.8.2 (same tag) | Kept in step with MessagePipe. It has no TreeView of its own. |
| `jp.hadashikick.vcontainer` | git `#1.16.9` | **git `#1.18.0`** | hash `6e6972730ce316fab2408f20e7a160aec070e48b` | The oldest fixed tag. `LifetimeScope.cs:139-143` uses `GetEntityId` under `UNITY_6000_4_OR_NEWER`, and 1.17.0 still calls `GetInstanceID`. It is older than the plan's candidate 1.19.0. |
| `Packages/com.gdk.core` (submodule) | upstream `develop` (`eb4ff58e`) | **`1ecd3dcf`** on local branch `chore/unity-6000.6.7f1` | embedded | No upstream commit supported 6000.6. Two local commits on top of `eb4ff58e`: `ee2d449f` (Odin `FixBrokenUnityObjectWrapperDrawer.cs`, Odin `AddressablesInspectors.cs`, OSA `PackedGridLayoutGroup.cs`, behind `UNITY_6000_6_OR_NEWER`) and `1ecd3dcf` (`GetEntityId` in `SoundManager.cs` and `ScrollbarFixer8.cs`). **Neither commit is on any remote** (`git branch -r --contains` is empty). Owner step: push the branch and open a PR on NightHowlGames/GameFoundation. |
| `Packages/com.gdk.3rd` (submodule) | `d00fc97` | **`d00fc97`** (unchanged; reachable on `origin/develop`) | embedded | No change needed: all 17 of its assemblies compile on 6000.6.7f1 in run 2. |

**For the package tasks:** align `package.json` dependencies with **UniTask `2.5.11`** and **VContainer
`1.18.0`**. The other pins are MessagePipe `1.8.2` and R3 `1.3.1`.
