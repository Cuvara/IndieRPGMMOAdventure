# Entity-cap harness

Offline harness for the entity-cap measurement (frame time against entity count, GameObject path
against DOTS path). No server and no network: a deterministic synthetic snapshot stream feeds a
`WorldState`, and one of two presentation arms draws it.

## Pieces

| File | Role |
|---|---|
| `SyntheticEntityStream` | N entities orbiting fixed centres, half `mob` and half `player` (remote). First snapshot full, one keyframe every 30 ticks, deltas in between, removals on shrink. 15 Hz by default (`GameConstants.DefaultTickRate`). Same seed, same entity states, tick for tick. |
| `SyntheticPresentationSession` | `IPresentationSession` over one `WorldState`: always in world, one session object, fixed user id that no entity carries. |
| `GameObjectEntityCapArm` | `NetworkEntityViews` + `GameObjectViewPool` + runtime `NetworkPrefabLibrary` + `WorldViewBinder`, driven by `NetworkWorldPresenter.Initialize(session, binder)`. |
| `DotsEntityCapArm` | `DotsEntityView` + `DotsNetcodeBootstrap.Install` + `WorldViewBinder(view, null, null, interpolation)` ticked through a `SessionResetGate`, as `EcsSessionInstallation` does; views from `PrimitiveViewAssetProvider`. |
| `EntityCapPrimitives` | The GameObject arm's meshes, scales and colours: the DOTS provider's values (an EditMode test fails if they drift). |
| `EntityCapBoot` | Boot-scene component: resolves the plan, builds one arm, advances the stream each frame, and sets the count on each `BenchmarkRecorder` phase start. |
| `Editor/EntityCapPlayerBuilder` | Batch-mode builder: generates the boot scene, bakes the plan, builds a Win64 or Android player, deletes the scene. |

Both arms use the same stream, the same session, the same interpolation settings
(`EntityCapInterpolation.Config`), the same primitive meshes with one material per instance, and
prewarm their pools to the ramp's peak count. Only the `IEntityView` behind the binder differs.

## Build

The target is the Editor's active build target (`-buildTarget Win64` or `-buildTarget Android`).
Build one player per arm:

```bash
Unity.exe -quit -batchmode -nographics -projectPath <project> -buildTarget Win64 \
  -executeMethod Scripts.Benchmark.EntityCap.Editor.EntityCapPlayerBuilder.Build \
  -entityCapArm gameobject -logFile <project>/Builds/entitycap-build-gameobject.log
```

Builder flags (all optional): `-entityCapArm gameobject|dots`, `-entityCapPhases 50:30,100:30,...`,
`-entityCapWarmup S`, `-entityCapSettle S`, `-entityCapSeed N`, `-entityCapSnapshotHz N`,
`-entityCapNoQuit`, `-buildOutput <root>` (default `Builds/EntityCap`, gitignored), `-development`.
The player lands at `<root>/<target>-<arm>/EntityCap-<arm>.exe|.apk`.

`EditorBuildSettings` is never written: the scene list goes through `BuildPlayerOptions.scenes`,
and the generated scene under `Generated/` is deleted after the build.

## Run

The plan is **baked into the boot scene** by the builder, because command-line extras do not reach
an Android player. An Android player runs exactly the plan it was built with.

A desktop player accepts run-time overrides of the baked values: `-benchArm gameobject|dots`,
`-benchPhases`, `-benchWarmup`, `-benchSettle`, `-benchNoQuit`, `-benchSeed`, `-benchSnapshotHz`,
`-benchMaxFps N`.
An unknown arm, malformed phases, a malformed seed, a snapshot rate below 1 or a max fps below 30 stop the player with
`[ENTITY-CAP] FATAL invalid plan` and no result; they never fall back.

Results are the existing recorder output: `[BENCH-RESULT] {json}` in the player log and
`benchmark-<scene>-entitycap-<arm>-<timestamp>.json` under `Application.persistentDataPath`. The
report `Label` is `entitycap-gameobject` or `entitycap-dots`, and each phase is `ramp-<count>`.
`[ENTITY-CAP]` log lines record the plan at start and the world, view and snapshot counts at each
phase start.

**Desktop runs are uncapped.** On desktop the boot component sets `QualitySettings.vSyncCount = 0` and
`Application.targetFrameRate = -1` (overriding `-targetFps` and the quality level) and logs the change once,
so both arms run as fast as they can. The recorder preallocates `seconds x MaxExpectedFps` samples and
truncates beyond that (`Truncated: true`, aggregates then cover part of a phase only), so the harness hands it a
`BenchmarkConfig` with `MaxExpectedFps` 5000 on desktop (`-benchMaxFps N` to change it; at least 30). On
mobile it hands none, so the recorder keeps its default of 1000 and the display paces the frame rate. A
result with `Truncated: true` is not a valid measurement.

## Known differences between the arms

- The DOTS view sync writes position, rotation and scale of every view every frame; the
  GameObject sink writes position and facing. That is the shipped behaviour of each path and part
  of what the measurement compares.
- The root `GameLifetimeScope` autoruns in every scene, so both arms run with it. The DOTS arm
  re-points the world's view registry at its own primitive provider.
- The DOTS view configs lift each view above its entity position (`player-remote` y +1,
  `mob` y +0.5, as in the client's placeholder library); the GameObject templates draw at the
  entity position with no lift. It moves where a view is drawn and adds no work per frame.
- Android keeps its display pacing (vSync is not forced there); record it with each run.
