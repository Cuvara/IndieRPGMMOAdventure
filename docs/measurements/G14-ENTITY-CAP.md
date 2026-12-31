# G14: entity cap, GameObject path against DOTS path

Status: **RECORD WRITTEN BEFORE ANY RUN.** Every measured cell reads `NOT_RUN`. No measured number exists
in this file yet. Expected values below were written first and are not edited after a run; a run that
misses them is reported as a miss (see "Reading a miss").

Plan `s41-gameobject-cap`, task `g14-cap-measure`. Harness: `Assets/Scripts/Benchmark/EntityCap/`
(commit `932896c`, flags in its `README.md`). Record shape: the `measure` skill's measurement record.

## Claim

Frame time rises with the number of remote entities drawn. There is a count above which the main-thread
CPU frame time of the **GameObject** presentation path (`NetworkWorldPresenter` with
`GameObjectViewPool`) no longer fits the frame budget. This record measures that count on PC and on a
low-end Android phone, and measures the **DOTS** presentation path (`DotsEntityView` with
`com.cuvara.dots`) on the same counts as the control arm.

## Cap criterion

The **entity cap** of an arm on a platform is:

> the largest tested count whose phase `P95Ms` stays within the frame budget in **every** valid repeat.

| Platform | Budget | Reason |
|---|---|---|
| PC (Windows player) | 16.67 ms | 60 fps. `docs/CUVARA-DOTS-IMPROVEMENT-PLAN.md` states the same 60 fps and 30 fps budgets for the whole frame. |
| Android (SM-A025F) | 33.3 ms | 30 fps. The device cannot hold 60 fps in the shipped client: leg e `gate-e-20261227` measured a world frame median of 33.407 ms (`docs/DEVICE-BENCHMARK.md`, "Android frame pacing"). A 60 fps budget would make the cap trivially zero. |

Rules that go with the criterion:

- P95 is the 95th percentile of main-thread CPU frame time over the phase, after the settle window
  (`P95Ms` of the `ramp-<count>` phase entry). P99 and median are recorded next to it and are not the criterion.
- The grid is coarse (50, 100, 200, 400, 800). The cap is a tested count, not an interpolation. The true
  limit lies between it and the next tested count. If 800 passes, the cap is reported as "at least 800"
  and the 1600 extension runs (below).
- **Secondary figure, entity share.** The harness frame holds only the entity presentation and the root
  scope, not the HUD, terrain, audio or the rest of the game. So a second cap is reported: the largest
  count where `P95(count) - P95(0)` is at most half the budget (8.33 ms PC, 16.65 ms Android). `P95(0)` is
  the floor phase of the same arm and run. The half is a planning share, not a measured fact; the plan
  document says to allocate the share after measuring the rest of the game.
- The primary cap is an **upper bound** for the real client for the reason above. Say so wherever it is quoted.

## Object measured

- **Metric:** `P95Ms` (also `MedianMs`, `P99Ms`, `MaxMs`, `GcAllocatedPerFrameMedianBytes`) per phase in the
  `BenchmarkRecorder` report. Source counter: Profiler "CPU Main Thread Frame Time". It is main-thread CPU
  time. GPU time is 0 (`enableFrameTimingStats` is off project-wide) and is not measured.
- **Phases:** one per count, label `ramp-<count>`, 30 s each, the first 3 s (settle) excluded from the
  phase aggregates. Warm-up 10 s before the first phase, excluded from everything.
- **Counts:** 0 (floor), 50, 100, 200, 400, 800. Extension 1600 only if 800 passes the budget in either
  arm on that platform (bounds the arm that holds up).
  - The floor phase `0:30` is an addition to the harness default ramp (`50:30,...,800:30`). The recorder
    accepts count 0. Whether the harness runs a 0-entity phase cleanly is **not yet verified**: if the first
    floor phase fails to start, `P95(0)` is recorded `NOT_RUN (reason)` and the entity-share cap is
    reported `NOT_RUN`. The criterion for the primary cap does not depend on it.
- **Entities:** half `mob`, half `player` (remote), orbiting fixed centres. Same `SyntheticEntityStream`
  in both arms, seed 1729, 15 Hz snapshots (`GameConstants.DefaultTickRate`), keyframe every 30 ticks.
- **Run time:** 10 s warm-up + 6 phases x 30 s = **190 s** per run (+30 s with the 1600 extension).

## Arms

| Arm | What draws the entities | Player |
|---|---|---|
| `gameobject` | `Cuvara.Netcode.GameObjects` `NetworkWorldPresenter` + `GameObjectViewPool` + `WorldViewBinder` | one player per arm |
| `dots` (control) | `DotsEntityView` + `DotsNetcodeBootstrap.Install` + `WorldViewBinder`, views from `PrimitiveViewAssetProvider` | one player per arm |

**One variable:** the `IEntityView` behind the binder. Same stream, same session, same interpolation
settings (`EntityCapInterpolation.Config`), same primitive meshes with one material per instance, both
pools prewarmed to the ramp peak, same build target, same editor version, same harness commit, same host.

Known differences that are part of what is compared (from the harness README): the DOTS view sync writes
position, rotation and scale of every view every frame; the GameObject sink writes position and facing.

## Setup

| Item | PC | Android |
|---|---|---|
| Player | Windows 64 standalone, Mono2x, managed stripping disabled (`CLAUDE.md` backend table). Development build. | Android, IL2CPP, managed stripping Minimal. Development build. |
| Builder | `EntityCapPlayerBuilder.Build`, one player per arm | same; the plan is baked into the boot scene |
| Quality | project default for the platform | **Low** (platform default, `docs/DEVICE-BENCHMARK.md` "Android frame pacing") |
| Frame pacing | vSync 0, `targetFrameRate` -1, set by the boot component and logged | display pacing, vSync not forced; `androidUseSwappy: 0`; `targetFrameRate` -1 |
| Recorder buffer | `MaxExpectedFps` 5000 | recorder default 1000 |
| Plan override | `-benchPhases`, `-benchArm` allowed at run time | none: the baked plan is the plan |
| Device | Windows 11 desktop, CPU and GPU model recorded in each run's `run.md` | Samsung SM-A025F |

- **Development build** adds profiler overhead equally to both arms. Numbers are comparable between arms
  and runs, not to a release build.
- The root `GameLifetimeScope` autoruns in every scene, so **both arms carry its overhead**. It is the same
  in both arms and cancels in the comparison. It is **not** removed from the absolute numbers, so the
  absolute cap is conservative by that amount. The floor phase (count 0) measures it.
- The DOTS arm draws through GameObject primitives (`PrimitiveViewAssetProvider`), not through Entities
  Graphics. It compares the two **presentation paths**, not "GameObjects against pure ECS rendering".
- **Android device status at time of writing: not attached.** `adb devices` returned an empty list on
  2027-01-01. No Android number can exist until the phone is attached. If it is still absent when the PC
  legs finish, the Android rows stay `NOT_RUN (device not attached)`. No step in this plan asks anyone to
  touch the phone.

## Expected values (written before any run)

**Derivation, honestly stated.** No measurement of this harness exists yet, and the repository has no
per-entity presentation cost on either platform. These ranges are reasoning, not prior data:

- PC: floor = empty scene plus root scope, uncapped, development build: 1 to 4 ms. Per entity: interpolation
  sample, transform write and draw submission for an unbatched mesh with its own material, 6 to 15 us per
  entity per frame on one main-thread core. Phase P95 is about 1.2 to 1.5 times the phase mean (the
  recorder reports the spread). Example at 800: floor 2 ms + 800 x (6 to 15 us) = 6.8 to 14 ms mean,
  P95 7 to 20 ms.
- Android: the only device anchor is leg e `gate-e-20261227` (real client, world frame median 33.407 ms,
  p90 49.992 ms) and the s38 attribution run in `docs/DEVICE-BENCHMARK.md`. Per-entity cost taken as 4 to 8
  times the PC figure for the Cortex-A53 class core under IL2CPP: 40 to 100 us per entity. The floor is
  taken as 8 to 25 ms because the presentation wait shows in the main-thread frame on this device.
  **Low confidence.**
- DOTS arm: both arms draw the same GameObjects. The DOTS path adds the ECS query and the sync of three
  transform properties per view, and removes the GameObject presenter's per-entity work. The ratio
  `dots / gameobject` is expected between 0.8 and 1.5 at every count. A DOTS arm that is much faster is
  not expected, because the draw cost is shared.

### PC, `P95Ms`, ms (expected)

| Count | `gameobject` expected | `dots` expected | `dots / gameobject` |
|---|---|---|---|
| 0 (floor) | 1 to 4 | 1 to 4 | 0.8 to 1.2 |
| 50 | 1 to 4 | 1 to 5 | 0.8 to 1.5 |
| 100 | 1.5 to 5 | 1.5 to 6 | 0.8 to 1.5 |
| 200 | 2 to 7 | 2 to 9 | 0.8 to 1.5 |
| 400 | 3 to 11 | 3 to 14 | 0.8 to 1.5 |
| 800 | 7 to 20 | 7 to 25 | 0.8 to 1.5 |

Expected PC cap (budget 16.67 ms): 400 to 800 for both arms. The 800 cell straddles the budget by design.

### Android SM-A025F, `P95Ms`, ms (expected)

| Count | `gameobject` expected | `dots` expected | `dots / gameobject` |
|---|---|---|---|
| 0 (floor) | 8 to 25 | 8 to 25 | 0.8 to 1.2 |
| 50 | 10 to 30 | 10 to 35 | 0.8 to 1.5 |
| 100 | 12 to 35 | 12 to 45 | 0.8 to 1.5 |
| 200 | 16 to 45 | 16 to 60 | 0.8 to 1.5 |
| 400 | 25 to 70 | 25 to 90 | 0.8 to 1.5 |
| 800 | 45 to 120 | 45 to 160 | 0.8 to 1.5 |

Expected Android cap (budget 33.3 ms): 50 to 200 for both arms. Low confidence; the 0 and 50 cells may
already miss the budget if the floor is at the top of its range.

### Allocation (both platforms)

`GcAllocatedPerFrameMedianBytes` in a steady phase is expected to be a few hundred bytes or less in
both arms, and **0 is the target**. Not a cap criterion. A median above 1 KB per frame is reported as a
finding with the arm named.

### Reading a miss

A measured P95 outside its expected range is reported as a miss with the measured value next to the
expected one. The expected values are not rewritten. A miss of more than 2x in either direction at any
count, or a `dots / gameobject` ratio under 0.5 or over 2 at 800, is first checked against the absolute
bound below (a presentation path that is not drawing is the usual cause), and only then reported as a
result.

## Absolute bound

What each arm must be in its own right, checked per phase before the P95 is read:

| Quantity | Must be | Source |
|---|---|---|
| views drawn | equal to the phase count | `[ENTITY-CAP]` log line at phase start (world, view and snapshot counts) |
| `EntityCount` in `Memory[]` | the phase count plus a few system entities | recorder report |
| snapshots applied in a 30 s phase | 15 Hz x 30 s = 450, within 5% | `[ENTITY-CAP]` snapshot counter |
| frames recorded | `AverageFps` x phase wall-clock seconds, no `Truncated` | recorder report |
| phase labels | `ramp-0`, `ramp-50`, ... in order | recorder report |
| arm label | `entitycap-gameobject` or `entitycap-dots` | report `Label` |

A phase whose view count is not the phase count is INVALID for that arm: a path that draws nothing has a
very good frame time.

## Validity rules

A run is **VALID** only if all hold. Otherwise it is INVALID with the reason named, and is **excluded from
aggregates and the cap**, not counted as a failure of the arm.

1. Absolute bound table above holds in every phase.
2. `Truncated` is false in the report. A truncated result is not a measurement.
3. `DevelopmentBuild` is true in the report, and both arms report the same value.
4. Build identity matches: same harness commit, same Unity version, same plan string in both arms.
5. PC host: no other Unity process, no build, no deploy, no stack or container workload and no
   antivirus full scan running. Mains-powered, high-performance power plan, one player at a time.
   CPU and GPU model, driver version and OS build recorded.
6. PC thermal: 30 s idle between runs. If the repeat disagreement rule below fails and the later run is
   slower, treat it as a throttling symptom.
7. Frame pacing as in the Setup table: the `[ENTITY-CAP]` or boot line must show vSync 0 and
   `targetFrameRate` -1 on desktop. A run that shows a cap is INVALID.
8. Android only: airplane mode, fixed screen brightness, screen on and foreground, not charging, 2 minute
   cooldown between runs, saved graphics choice cleared (`adb shell pm clear <package>` or reinstall) and
   the active quality level confirmed Low from the `[FrameRateCap]` log line. The first run after a fresh
   install is discarded. Do not run the phone while it charges.
9. **Repeat agreement:** 3 repeats per arm per platform. For each count, the three `P95Ms` values must
   agree within about 10% (spread over median). A disagreement above 10% is a symptom of throttling or host
   load, not noise: repeat the leg after the cause is found, and keep the disagreeing runs in the folder
   marked INVALID or DEGRADED.
10. Arm order is interleaved (`gameobject`, `dots`, `gameobject`, `dots`, `gameobject`, `dots`) so slow
    drift hits both arms.

## Planned run ids

Format: `g14-<platform>-<arm>-<yyyymmdd>-<n>`. `<yyyymmdd>` is the UTC date the run starts. The dates below
are the planned date at the time of writing; if a run slips, its actual date replaces it in the run's own
folder and in this table, and the old planned id is deleted, not reused. `<n>` is the repeat number.

| Order | Run id | Platform | Arm | Counts |
|---|---|---|---|---|
| 1 | `g14-pc-gameobject-20270101-1` | PC | `gameobject` | 0, 50, 100, 200, 400, 800 |
| 2 | `g14-pc-dots-20270101-1` | PC | `dots` | same |
| 3 | `g14-pc-gameobject-20270101-2` | PC | `gameobject` | same |
| 4 | `g14-pc-dots-20270101-2` | PC | `dots` | same |
| 5 | `g14-pc-gameobject-20270101-3` | PC | `gameobject` | same |
| 6 | `g14-pc-dots-20270101-3` | PC | `dots` | same |
| ext | `g14-pc-<arm>-20270101-<n>x` | PC | arm that passes 800 | 1600 (only if 800 passes the budget) |
| 7 to 12 | `g14-android-<arm>-20270101-<n>` (same interleave) | Android | both | same counts |

Android ids exist on paper only. The phone is not attached. Each Android id stays `NOT_RUN (device not
attached)` until a device is present and the leg is run.

## Results path

`docs/measurements/g14/runs/<run id>/` holds, per run:

- `report.json`: the recorder JSON (`benchmark-<scene>-entitycap-<arm>-<timestamp>.json`) unchanged.
- `player-excerpt.log`: the `[ENTITY-CAP]` lines, the `[BENCH-RESULT]` line and the frame-pacing line,
  with local paths removed.
- `run.md`: run id, UTC start, harness commit, Unity version, build target, plan string, seed, snapshot
  rate, host CPU, GPU, driver, OS build (or device model and Android version), validity verdict with reason,
  and the absolute-bound check result per phase.

No local absolute path or user folder name is committed. Paths in these files are written relative to the
project (`<project>/Builds/...`) or as placeholders.

## Results (all `NOT_RUN`)

Filled after the runs, one table per platform. Each cell holds the median of the valid repeats, with the
three values in `run.md`. Until then:

### PC, `P95Ms` ms

| Count | `gameobject` | `dots` | `dots / gameobject` | `gameobject` run ids | `dots` run ids |
|---|---|---|---|---|---|
| 0 | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |
| 50 | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |
| 100 | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |
| 200 | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |
| 400 | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |
| 800 | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |
| 1600 (extension) | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN | NOT_RUN |

| PC result | `gameobject` | `dots` |
|---|---|---|
| Cap, budget 16.67 ms | NOT_RUN | NOT_RUN |
| Entity-share cap, 8.33 ms over floor | NOT_RUN | NOT_RUN |
| Validity | NOT_RUN | NOT_RUN |

### Android SM-A025F, `P95Ms` ms

| Count | `gameobject` | `dots` | `dots / gameobject` | `gameobject` run ids | `dots` run ids |
|---|---|---|---|---|---|
| 0 | NOT_RUN (device not attached) | NOT_RUN (device not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 50 | NOT_RUN (device not attached) | NOT_RUN (device not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 100 | NOT_RUN (device not attached) | NOT_RUN (device not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 200 | NOT_RUN (device not attached) | NOT_RUN (device not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 400 | NOT_RUN (device not attached) | NOT_RUN (device not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 800 | NOT_RUN (device not attached) | NOT_RUN (device not attached) | NOT_RUN | NOT_RUN | NOT_RUN |

| Android result | `gameobject` | `dots` |
|---|---|---|
| Cap, budget 33.3 ms | NOT_RUN (device not attached) | NOT_RUN (device not attached) |
| Entity-share cap, 16.65 ms over floor | NOT_RUN (device not attached) | NOT_RUN (device not attached) |
| Validity | NOT_RUN | NOT_RUN |

## Attribution

Who pays and where it shows:

- **Main thread, presentation work:** `P95Ms` and `MedianMs` of the phase. This is what the cap uses.
- **Allocation:** `GcAllocatedPerFrameMedianBytes`, `GcCollections`, `GcSpikeFrames`. A GC spike frame is a
  visible hitch even if P95 passes, so it is reported next to the cap.
- **Memory:** `Memory[]` reserved and GC bytes across a constant-count phase; a climb is a leak, not a cost.
- **Not measured here:** GPU time, render-thread time, draw-call count, network and server cost. A
  presentation path that moves cost to the render thread or the GPU does not show as a win in this record.
  Draw-call parity between the arms is expected (same meshes and materials) but is not asserted.

## Limitations

- Synthetic orbiting entities, no combat, no animation, no terrain, no HUD. The cap is an upper bound.
- Root `GameLifetimeScope` runs in both arms (equal overhead; measured by the floor phase).
- The DOTS arm uses GameObject views from `PrimitiveViewAssetProvider`. It is the path comparison, not an
  Entities Graphics comparison.
- Development builds; relative comparison only.
- One PC and one phone. No claim about other hardware.
- Count grid is coarse; the cap is a tested count.
- Android is `NOT_RUN` while the device is not attached.
