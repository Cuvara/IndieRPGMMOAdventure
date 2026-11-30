# Unity 6000.6.7f1 compile report (client-thirdparty)

The first full compile of the client on Unity 6000.6.7f1, after the third-party pins and the
`com.gdk.core` submodule fix. Plan `unity-6000-6`, task `client-thirdparty`.

## How it was produced

- Editor: `C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe`, one batch run, 2026-11-30:
  `Unity.exe -batchmode -quit -projectPath C:\Workspaces\UnityIndie\IndieRPGMMOAdventure -logFile Builds\compile-6000.6.7f1.log`
- Branch `chore/unity-6000.6.7f1` at `c9660e8`, with `com.gdk.core` at `ee2d449f` and `com.gdk.3rd` at `d00fc97`.
- Log: `Builds/compile-6000.6.7f1.log` (gitignored, 3028 lines). Unity exited with code 1:
  `Scripts have compiler errors.`
- Package Manager first restored the stale resolution cached in `Library/` (UniTask 2.5.10, VContainer
  1.16.9, log lines 164-264), then re-resolved from `packages-lock.json` (log lines 266-372). The compile
  ran against the second, correct set: see [Chosen third-party versions](#chosen-third-party-versions).
- Per-assembly status comes from Bee's build graph (`Library/Bee/1900b0aE.dag.json`) and node results
  (`Library/Bee/tundra.log.json`). Bee compiles every assembly whose dependencies succeed, so an assembly
  is in one of four states:
  - **compiled**: compiled in this run without errors.
  - **up-to-date**: not rebuilt because its inputs are unchanged since an earlier successful 6000.6.7f1
    compile in the same `Library/` (11:09-11:11 that day; `Library/Bee/bee_backend.info` names 6000.6.7f1).
    Its output DLL is present. This counts as compiling clean.
  - **FAILED**: compiled and produced `error CS`.
  - **BLOCKED**: never compiled, because an assembly it references failed.

## Result

**One compile error in total, and it is in third-party code: `com.gdk.core`.** It blocks 32 assemblies, 8
of them the client's own. No Cuvara package assembly failed or was blocked.

| State | Assemblies |
|---|---|
| compiled | 55 |
| up-to-date | 163 |
| FAILED | 1 (`GameFoundation.Utilities`) |
| BLOCKED | 32 |
| total | 251 |

`error CS` count by assembly (deduplicated; the log prints the same error 3 times):

| Group | Assembly | Errors | State |
|---|---|---|---|
| third-party `com.cysharp.*` | UniTask, UniTask.Addressables, UniTask.DOTween, UniTask.Editor, UniTask.Linq, UniTask.TextMeshPro, R3.Unity, R3.Unity.Editor, R3.Unity.TextMeshPro, R3.Unity.XRInteractionToolkit, MessagePipe, MessagePipe.Editor, MessagePipe.VContainer | 0 | compiled |
| third-party `jp.hadashikick.vcontainer` | VContainer, VContainer.Editor | 0 | compiled |
| third-party `com.gdk.core` | **GameFoundation.Utilities** | **1** | **FAILED** |
| third-party `com.gdk.core` | GameFoundation.DI, GameFoundation.Models, GameFoundation.Signals, GameFoundation.UserData, OSA.Utilities.Editor | 0 | compiled |
| third-party `com.frostbun.unit.*` | UniT.Data, .Data.DI, .Extensions, .Extensions.Addressables, .Logging, .Logging.DI, .Pooling, .Pooling.DI, .ResourceManagement, .ResourceManagement.DI | 0 | compiled |
| third-party `com.gdk.core` | Sirenix.OdinInspector.CompatibilityLayer, Sirenix.OdinInspector.CompatibilityLayer.Editor, Sirenix.OdinInspector.Modules.Unity.Addressables, OSA.Core, OSA.Core.Editor, OSA.Utilities, GameFoundation.Packages.DefaultPlayables | 0 | up-to-date |
| third-party `com.gdk.core` | GameFoundation.Script, GameFoundation.Editor, GameFoundation.BlueprintFlow, GameFoundation.BlueprintFlow.Editor, GameFoundation.UIModule, GameFoundation.UIModule.UITK, GameFoundation.UIModule.UITK.Tests, GameFoundation.UIModule.UITK.Editor.Tests | - | BLOCKED |
| third-party `com.gdk.3rd` | 3rd.Configs, 3rd.Editor, 3rd.IAP, 3rd.RemoteConfig, 3rd.RemoteConfig.ByteBrew, 3rd.RemoteConfig.DI, 3rd.RemoteConfig.FireBase, 3rd.ServiceImplementation.Adjust, 3rd.ServiceImplementation.Ads, 3rd.ServiceImplementation.Appsflyer, 3rdCore.Ads, 3rdCore.Analytic, 3rdCore.Analytic.Editor, ByteBrewTracker, FacebookSDK, FirebaseTracker | - | BLOCKED |
| third-party `com.gdk.3rd` | 3rd.Configs.Editor | 0 | up-to-date |
| `Cuvara.DOTS*` | Cuvara.DOTS.DI, Cuvara.DOTS.GameFoundation, Cuvara.DOTS.Tests.DI | 0 | compiled |
| `Cuvara.DOTS*` | Cuvara.DOTS.Runtime, .Editor, .GameLogic, .Netcode, .Netcode.Prediction, .Physics, .Tests.Editor, .Tests.GameLogic, .Tests.Netcode, .Tests.Physics, .Tests.Prediction, .Tests.Runtime | 0 | up-to-date |
| `Cuvara.Netcode*` | Cuvara.Netcode.Runtime, .Bootstrap, .DI, .Tests.Editor, .Tests.PlayMode | 0 | compiled |
| `Cuvara.UIToolkit*` | Cuvara.UIToolkit, .Ecs, .Ecs.Tests, .Flow.Tests, .Tests, .TestSupport, .VContainer | 0 | compiled |
| `Cuvara.UIToolkit*` | Cuvara.UIToolkit.Editor, .Editor.Tests, .Motion, .Motion.Tests, .Prototype, .Prototype.Tests | 0 | up-to-date |
| other dependency | Shared.GameLogic (`sgl-v0.8.0`), NakamaRuntime, NakamaEditor | 0 | up-to-date |
| client (`Assets/`) | NDC.Scripts, NDC.Scripts.Gameplay, NDC.Scripts.Integration.Dots, NDC.Scripts.Nakama, NDC.Scripts.UI, NDC.Scripts.UI.Hud.Ecs, NDC.Tests.Runtime, DOTSSample, GatewayTlsProbe, ReconnectPolicyDemo | 0 | compiled |
| client (`Assets/`) | NDC.Scripts.Input, NDC.Scripts.Session, NDC.Scripts.Benchmark, NDC.Scripts.Benchmark.Dots, NDC.TestLab.Editor, BuildScript.Runtime, Cuvara.ContentBuild.Editor, Cuvara.ContentBuild.Tests.Editor, ClockSyncProbe, Cuvara.DOTS.Samples.PhaseBShowcase (+ .Netcode, .Physics) | 0 | up-to-date |
| client (`Assets/`) | **NDC.Scripts.DI, NDC.Scripts.Nakama.Economy, NDC.Scripts.Benchmark.Workload, NDC.TestLab, NDC.Tests.Editor, BuildScript.Editor, Assembly-CSharp, Assembly-CSharp-Editor** | - | **BLOCKED** |

The rest are 113 Unity assemblies (`Unity.*`, `UnityEngine.*`, `UnityEditor.*`), DOTween (3),
`Company.BuildPipeline.Editor`, `Extensions.Unity.PlayerPrefsEx` and `com.IvanMurzak.Unity.MCP.*` (4).
All of them are up-to-date with 0 errors.

## Every remaining error

### Third-party: `com.gdk.core` (`Packages/com.gdk.core`, submodule)

| Assembly | Location | Code | Cause |
|---|---|---|---|
| GameFoundation.Utilities | `Packages/com.gdk.core/Scripts/Utilities/SoundManager/SoundManager.cs:461:174` | CS0619 | `Object.GetInstanceID()` is obsolete-as-error on 6000.6 ("Use GetEntityId instead"). It is used to suffix the persisted AudioSource GameObject name. |

The `com.gdk.core` fix `ee2d449f` covered the three files named in the plan (Odin
`FixBrokenUnityObjectWrapperDrawer.cs`, Odin `AddressablesInspectors.cs`, OSA `PackedGridLayoutGroup.cs`),
and their assemblies now compile clean. This fourth call site was not in the plan's error list. The
upgrade log `Builds/upgrade-6000.6.7f1.log` never compiled `GameFoundation.Utilities` (no `SoundManager`
line in it). The assembly references VContainer, which failed in that run. Fixing it means one more `GetEntityId()` change
under `UNITY_6000_4_OR_NEWER` (the guard VContainer 1.18.0 uses) on the same submodule branch
`chore/unity-6000.6.7f1`. That is a pins/submodule-leg change, not part of this report.

### Third-party: `com.cysharp.*`, `jp.hadashikick.vcontainer`, `com.gdk.3rd`

None. `com.gdk.3rd` is **not verified**: 16 of its 17 assemblies are BLOCKED behind
`GameFoundation.Utilities`, so its errors, if any, appear only after the fix above.

### `Cuvara.DOTS*`, `Cuvara.Netcode*`, `Cuvara.UIToolkit*`

None. Every assembly compiled or is up-to-date, and none is blocked. This result is complete for the
three Cuvara packages at `com.cuvara.dots` v0.33.0, `com.cuvara.netcode` v0.50.0 and
`com.cuvara.uitoolkit` v0.9.0.

### The client's own assemblies

None in the 22 client assemblies that compiled or are up-to-date. The 8 BLOCKED client assemblies have
**not been compiled**: NDC.Scripts.DI, NDC.Scripts.Nakama.Economy, NDC.Scripts.Benchmark.Workload,
NDC.TestLab, NDC.Tests.Editor, BuildScript.Editor, Assembly-CSharp and Assembly-CSharp-Editor.

**This is the first error set, not necessarily the complete one.** Once `GameFoundation.Utilities` is
fixed, the 32 blocked assemblies will compile for the first time on 6000.6.7f1. New errors can appear in
them: the 8 client assemblies, 8 more `com.gdk.core` assemblies and 16 `com.gdk.3rd` assemblies. A second
batch open is needed before the error list can be called complete.

### Non-error observations from the same log

- 6 distinct `warning CS` (12 log lines with repeats). They are 6000.6 deprecations: `FindObjectOfType` in OSA and `DIExtensions.cs`,
  the `Get/SetScriptingDefineSymbolsForGroup` calls in `EnsureOdinInspectorDefine.cs`, and CS4014 at
  `Assets/Scripts/DI/Dots/LeasedViewAssetProvider.cs:306`. The UAC analyzers add UAC1001, UAC0009 and
  UAC0005. None blocks the compile.
- 18 `com.gdk.core` plugin `.meta` files (7 under `Plugins/Demigiant`, 11 under `Plugins/Sirenix`) carry `PluginImporter` version 1, below
  the 6000.6 minimum (2). Unity asks for them to be re-saved, and this batch run did not rewrite them: the
  submodule working tree is clean.
- Files rewritten by the batch run: none. `ProjectSettings/ProjectVersion.txt` still reads 6000.3.9f1,
  because it belongs to task client-6000-6. The working tree holds only the owner's 4 pre-existing edits.

## Chosen third-party versions

`manifest.json` and `packages-lock.json` agree on every pin below. The details are in
`client-thirdparty-pins-note.md` in the pipeline state directory.

| Package | Was | Now | Lock | Why this version |
|---|---|---|---|---|
| `com.cysharp.unitask` | 2.5.10 | **2.5.11** | 2.5.11 (OpenUPM; tag commit `2e993ff1`) | The next tag after 2.5.10. `UniTaskTrackerTreeView.cs:13-16` aliases the TreeView types to their generic `int` variants under `UNITY_6000_2_OR_NEWER`, which fixes the CS0619 TreeView errors. |
| `com.cysharp.r3` | 1.3.0 (transitive) | **1.3.1** (direct) | 1.3.1 (tag commit `f6eed2dd`) | The next tag after 1.3.0. `ObservableTrackerTreeView.cs:11-14` has the same TreeView alias for 6000.2+. It is pinned directly because the transitive 1.3.0 did not compile. |
| `com.cysharp.messagepipe` | 1.8.1 | **1.8.2** | 1.8.2 (tag commit `58516c36`) | The next tag after 1.8.1. `MessagePipeDiagnosticsInfoTreeView.cs:13-16` has the TreeView alias for 6000.2+. |
| `com.cysharp.messagepipe.vcontainer` | 1.8.1 | **1.8.2** | 1.8.2 (same tag) | Kept in step with MessagePipe. It has no TreeView of its own. |
| `jp.hadashikick.vcontainer` | git `#1.16.9` | **git `#1.18.0`** | hash `6e6972730ce316fab2408f20e7a160aec070e48b` | The oldest fixed tag. `LifetimeScope.cs:139-143` uses `GetEntityId` under `UNITY_6000_4_OR_NEWER`, and 1.17.0 still calls `GetInstanceID`. It is older than the plan's candidate 1.19.0. |
| `Packages/com.gdk.core` (submodule) | upstream `develop` | **`ee2d449f`** on local branch `chore/unity-6000.6.7f1` | embedded | No upstream commit supported 6000.6. The local fix guards the Odin and OSA API changes behind `UNITY_6000_6_OR_NEWER`. **The commit is on no remote yet** (owner step: push and open a PR on NightHowlGames/GameFoundation). It still lacks the `SoundManager.cs:461` fix above. |
| `Packages/com.gdk.3rd` (submodule) | `d00fc97` | **`d00fc97`** (unchanged; reachable on `origin/develop`) | embedded | It had no errors in the upgrade log. It is unverified on 6000.6 because its assemblies are blocked in this run. |

**For the package tasks:** align `package.json` dependencies with **UniTask `2.5.11`** and **VContainer
`1.18.0`**. The other pins are MessagePipe `1.8.2` and R3 `1.3.1`.
