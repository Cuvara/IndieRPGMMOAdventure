# G14: entity cap, GameObject path against DOTS path

Status: **PC MEASURED 2026-12-31, ANDROID NOT_RUN (phone not attached).** The record was written and
committed before any run (`008fb59`); the expected values, criterion and planned run ids below are
unchanged since then, and every departure from the plan is in "Deviations" at the end, dated and written
before the runs it concerns. A run that misses its expected value is reported as a miss (see "Reading a miss").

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
  time. GPU time is not measured (`enableFrameTimingStats` is off project-wide). The report's `GpuMeanMs`
  field is filled but untrusted and not read (corrected 2027-01-01, see Deviations).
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
- `player-excerpt.txt`: the `[ENTITY-CAP]` lines, the `[BENCH-RESULT]` line and the frame-pacing line,
  with local paths removed.
- `run.md`: run id, UTC start, harness commit, Unity version, build target, plan string, seed, snapshot
  rate, host CPU, GPU, driver, OS build (or device model and Android version), validity verdict with reason,
  and the absolute-bound check result per phase.

No local absolute path or user folder name is committed. Paths in these files are written relative to the
project (`<project>/Builds/...`) or as placeholders.

## Results

Measured 2026-12-31 UTC on PC. Android not run. Each cell holds the **median of the three valid
repeats**; the three values follow in brackets, and each run's `run.md` holds its full phase table. Run
folders: `docs/measurements/g14/runs/<run id>/`.

### PC, `P95Ms` ms

Counts 0 to 800: leg 2, runs `-4`, `-5`, `-6` of each arm. Count 1600: extension runs `-1x`, `-2x`,
`-3x` of each arm. Leg 1 (runs `-1` to `-3`) is DEGRADED and excluded (see Deviations).

| Count | `gameobject` | `dots` | `dots / gameobject` | `gameobject` run ids | `dots` run ids |
|---|---|---|---|---|---|
| 0 | 0.402 [0.401, 0.402, 0.410] | 0.415 [0.421, 0.407, 0.415] | 1.03 | `g14-pc-gameobject-20261231-4`, `-5`, `-6` | `g14-pc-dots-20261231-4`, `-5`, `-6` |
| 50 | 0.486 [0.486, 0.486, 0.495] | 0.619 [0.607, 0.627, 0.619] | 1.27 | same | same |
| 100 | 0.523 [0.523, 0.523, 0.540] | 0.766 [0.796, 0.739, 0.766] | 1.46 | same | same |
| 200 | 0.587 [0.587, 0.592, 0.587] | 1.035 [1.025, 1.035, 1.053] | 1.76 | same | same |
| 400 | 0.778 [0.778, 0.773, 0.807] | 1.712 [1.653, 1.712, 1.722] | 2.20 | same | same |
| 800 | 1.103 [1.095, 1.103, 1.146] | 2.878 [2.822, 2.955, 2.878] | 2.61 | same | same |
| 1600 (extension) | 1.831 [1.810, 1.831, 1.844] | 5.130 [5.169, 5.130, 5.085] | 2.80 | `g14-pc-gameobject-20261231-1x`, `-2x`, `-3x` | `g14-pc-dots-20261231-1x`, `-2x`, `-3x` |

Cross-check inside the extension runs (same players, other plan): `ramp-0` P95 median 0.410 (`gameobject`)
and 0.419 (`dots`); `ramp-800` P95 median 1.152 and 2.890. Both agree with leg 2 within 5%.

Median frame time (`MedianMs`, median of the three valid repeats), for reading the spread: `gameobject`
0.337 / 0.393 / 0.427 / 0.482 / 0.654 / 0.930 ms at 0 / 50 / 100 / 200 / 400 / 800, 1.502 ms at 1600;
`dots` 0.345 / 0.518 / 0.650 / 0.901 / 1.513 / 2.582 ms, 4.672 ms at 1600.

Repeat agreement (spread over median of the three `P95Ms`): leg 2 at most 4.6% (`gameobject`) and 7.5%
(`dots`, at 100); extension at most 3.4% and 1.9%. All within the 10% rule.

| PC result | `gameobject` | `dots` |
|---|---|---|
| Cap, budget 16.67 ms | **at least 1600** (largest tested count; worst valid P95 at 1600 is 1.844 ms, 11% of the budget) | **at least 1600** (worst valid P95 at 1600 is 5.169 ms, 31% of the budget) |
| Entity-share cap, 8.33 ms over floor | **at least 1600** (P95(1600) - P95(0) = 1.42 ms, same-run floors) | **at least 1600** (P95(1600) - P95(0) = 4.71 ms) |
| Validity | 6 VALID (`-4` to `-6`, `-1x` to `-3x`), 3 DEGRADED (`-1` to `-3`) | 6 VALID, 3 DEGRADED (same ids) |

Both caps are **upper bounds for the real client** (harness frame: entity presentation plus root scope
only; see "Cap criterion"). Above 1600 nothing was tested, so no count above 1600 is claimed.

**Marginal cost per entity** (from 0 to 1600, P95 medians): `gameobject` (1.831 - 0.410) / 1600 =
0.89 us; `dots` (5.130 - 0.419) / 1600 = 2.94 us. Linear extrapolation to the budget (not measured, for
orientation only): about 18 000 entities `gameobject`, about 5 500 `dots`.

**Allocation.** `GcAllocatedPerFrameMedianBytes` is 0 in every phase of every run, both arms, and
`GcAllocatedTotalBytes`, `GcCollections` and `GcSpikeFrames` are 0 in every measured phase. The run's
`Overall` aggregate (which includes warm-up and settle windows) shows allocation, for example 1.43 MB and 0
collections for `gameobject` leg 2 and 2.49 MB and 3 collections for `dots` leg 2, probably the spawn bursts, outside
the measured windows. Target of 0 met in steady phases. No finding above 1 KB per frame.

**Memory.** Across the measured window of each constant-count phase, `GcUsedBytes` is flat in every valid
run. `TotalReservedBytes` shows a single step of about 256 MB in one phase of one valid run
(`g14-pc-gameobject-20261231-1x` `ramp-800`), not a climb; read as a native allocator block reservation.
No leak shown.

### Misses against the expected values

The expected values are not edited. Leg-2 and extension medians against them:

| Count | `gameobject` expected / measured | `dots` expected / measured | ratio expected / measured |
|---|---|---|---|
| 0 | 1 to 4 / **0.402 miss, 2.5x below** | 1 to 4 / **0.415 miss, 2.4x below** | 0.8 to 1.2 / 1.03 hit |
| 50 | 1 to 4 / **0.486 miss, 2.1x below** | 1 to 5 / **0.619 miss** (1.6x below) | 0.8 to 1.5 / 1.27 hit |
| 100 | 1.5 to 5 / **0.523 miss, 2.9x below** | 1.5 to 6 / **0.766 miss** (2.0x below) | 0.8 to 1.5 / 1.46 hit |
| 200 | 2 to 7 / **0.587 miss, 3.4x below** | 2 to 9 / **1.035 miss** (1.9x below) | 0.8 to 1.5 / **1.76 miss** |
| 400 | 3 to 11 / **0.778 miss, 3.9x below** | 3 to 14 / **1.712 miss** (1.8x below) | 0.8 to 1.5 / **2.20 miss** |
| 800 | 7 to 20 / **1.103 miss, 6.3x below** | 7 to 25 / **2.878 miss, 2.4x below** | 0.8 to 1.5 / **2.61 miss** |
| 1600 | 1.5 to 3 / 1.831 hit | 4 to 9 / 5.130 hit | 2 to 4 / 2.80 hit |

Expected PC cap 400 to 800: **miss**, measured at least 1600 in both arms. The 1600 expectations were
written after leg 1 (Deviations) and are not independent of the data.

Per "Reading a miss", the misses above 2x and the ratio above 2 at 800 were checked against the absolute
bound before being read as results: every measured phase of every valid run has its view count and world
count equal to the phase count at the end of the phase (the `ramp-800` end is checked in the extension
runs, the `dots` `ramp-800` end also by `Memory[]` `EntityCount` 811 = 800 + 11 system entities), 450
snapshots per 30 s phase (the leg-2 `ramp-800` snapshot count is not checked, because no line follows the
last phase; the extension runs check it at `ramp-800` and `ramp-1600`), no truncation. Both paths draw what they should. The misses are results: the
prior per-entity model (6 to 15 us) was 7x to 17x too high for `gameobject` and 2x to 5x too high for
`dots` on this host, and the floor (no HUD, no terrain) is far cheaper than assumed.

### Android SM-A025F, `P95Ms` ms

| Count | `gameobject` | `dots` | `dots / gameobject` | `gameobject` run ids | `dots` run ids |
|---|---|---|---|---|---|
| 0 | NOT_RUN (phone not attached) | NOT_RUN (phone not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 50 | NOT_RUN (phone not attached) | NOT_RUN (phone not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 100 | NOT_RUN (phone not attached) | NOT_RUN (phone not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 200 | NOT_RUN (phone not attached) | NOT_RUN (phone not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 400 | NOT_RUN (phone not attached) | NOT_RUN (phone not attached) | NOT_RUN | NOT_RUN | NOT_RUN |
| 800 | NOT_RUN (phone not attached) | NOT_RUN (phone not attached) | NOT_RUN | NOT_RUN | NOT_RUN |

| Android result | `gameobject` | `dots` |
|---|---|---|
| Cap, budget 33.3 ms | NOT_RUN | NOT_RUN |
| Entity-share cap, 16.65 ms over floor | NOT_RUN | NOT_RUN |
| Validity | NOT_RUN | NOT_RUN |

Reason for every Android cell: **phone not attached (adb devices empty at 2026-12-31T21:57:37Z)**, checked
with the Unity-bundled `adb` after the PC legs finished. No Android player was built and no Android run
id was used. The Android ids in "Planned run ids" stay unused.

### Attribution of the arm delta (PC)

The `dots` arm costs more per entity than the `gameobject` arm on this host (2.94 us against 0.89 us, ratio
2.6 at 800, 2.8 at 1600). The floors are equal (ratio 1.03), so the difference is per-entity presentation
work, not the arm's fixed cost. Both arms draw the same primitive GameObjects with one material per
instance, so draw submission is shared. What differs is what the harness README names: the `dots` path runs
the ECS query and its view sync writes position, rotation **and** scale of every view every frame through
the GameObject bridge, while the `gameobject` sink writes position and facing only. **No profiler capture
splits the 2 us per entity between those causes, so this is the probable attribution, not a measured
one.** A capture of one `ramp-800` frame per arm would settle it.

This contradicts the record's expectation that a much faster or much slower `dots` arm is unlikely
because the draw cost is shared. On this host draw submission is a small share of the frame, so the sync
path dominates the difference.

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

## Deviations

Appended after the record above was committed; the sections above are not edited.

### 2026-12-31 (UTC), written before the first PC run

- **Run-id date.** The planned ids carry `20270101`, the local date when the record was written. The id
  format uses the **UTC** start date, and the PC runs start on 2026-12-31 UTC (2027-01-01 local, UTC+7).
  The PC run ids are therefore `g14-pc-<arm>-20261231-<n>`, in the planned interleave:
  `g14-pc-gameobject-20261231-1`, `g14-pc-dots-20261231-1`, `g14-pc-gameobject-20261231-2`,
  `g14-pc-dots-20261231-2`, `g14-pc-gameobject-20261231-3`, `g14-pc-dots-20261231-3`. The planned
  `20270101` PC ids are not used for any run and are not reused.
- **Players.** Two Win64 development players, one per arm, built with
  `EntityCapPlayerBuilder.Build -entityCapArm <arm> -entityCapPhases 0:30,50:30,100:30,200:30,400:30,800:30 -development`
  (warm-up 10 s, settle 3 s, seed 1729, 15 Hz baked by default) from commit `008fb59` (harness files
  unchanged since `932896c`), Unity 6000.6.7f1. No run-time `-bench*` override is passed.
- **Window.** Both arms run windowed at 1280x720 (`-screen-fullscreen 0 -screen-width 1280
  -screen-height 720`) so the drawn area is the same in every run. The record did not fix a resolution.
- **Host load.** One unrelated, pre-existing `python` process uses about one logical core continuously
  (measured 0.99 core over 5 s before the runs). It is not stopped, because this session did not start
  it. Total CPU load before the runs: about 7% of 20 logical cores. It applies to both arms equally and
  the interleave spreads any drift; it is a departure from validity rule 5 and is recorded in each `run.md`.

### 2026-12-31 21:10 UTC, after PC runs 1 to 3, before the leg repeat and the extension

- **Repeat agreement failed on the first leg.** Runs `-1` to `-3` of both arms completed (no FATAL, no
  truncation). The later runs are slower: the `dots` P95 spread over median exceeds 10% at several counts,
  and `gameobject` run 3 is slower than runs 1 and 2 at every count above 0. The later run slower is the
  symptom rule 6 names. At 21:05 UTC the host showed about 47% total CPU from another session's `vitest`
  run (started 21:00 UTC, after the last run ended) plus agent processes; host load from concurrent
  sessions is the probable cause but was not sampled during runs 1 to 3, so it is not proven. Per rule 9
  the six runs are kept and marked in their `run.md`, and the leg is repeated.
- **Leg repeat.** Runs `g14-pc-<arm>-<UTC date>-4` to `-6`, same players, same plan, same interleave
  (`gameobject`, `dots`, ...). Each run starts only after the host has been under 12% total CPU for 60 s,
  and total CPU is sampled every 5 s during each run (stored as `cpu.csv` in the run folder). Expected
  values: the record's table above, unchanged.
- **Extension is due.** Both arms pass 800 (every P95 of runs 1 to 3 at 800 is below 16.67 ms), so the
  1600 extension runs for both arms: ids `g14-pc-<arm>-<UTC date>-<n>x`, n = 1 to 3, interleaved, after
  the leg repeat. Plan through the run-time override `-benchPhases 0:30,800:30,1600:30,0:10`: the floor
  phase gives `P95(0)` in the same run; the trailing `ramp-0` phase exists only so that its start line
  logs the view count at the end of the 1600 phase (the absolute-bound check for the last measured
  phase; the planned ramp has no line after its last phase). The trailing phase is not read for the cap.
- **Expected values for 1600, written before the extension runs.** The record has none. These are a
  linear extrapolation of runs 1 to 3 (not the record's prior model, which runs 1 to 3 already missed),
  so they are informed by data and say so: `gameobject` P95 1.5 to 3 ms, `dots` P95 4 to 9 ms, ratio
  2 to 4. Both arms expected to pass 16.67 ms at 1600, so the PC cap is expected to be reported as
  "at least 1600".

### 2026-12-31 22:00 UTC, after all PC runs

- **Verdicts.** Leg 1 (`-1` to `-3`, both arms): DEGRADED, excluded. Every absolute-bound check the log
  allows passed in leg 1, so the slow-down is not a presentation fault. Worst case: `dots` P95 spread over
  median 98% at 100 (0.809 / 1.003 / 1.792 ms) and a 35.2 ms max frame in `g14-pc-dots-20261231-2`
  `ramp-200`; `gameobject` up to 15.9% at 400. The `dots` run `-3` also took 5 min 18 s wall-clock instead
  of about 3 min 15 s (190 s plan plus start and quit), which points at the host, not the player. Leg 2
  and the extension: VALID, all twelve runs.
- **CPU sampling reads high because it includes the player.** Every leg-2 and extension run started after
  60 s under 12% total CPU, and total CPU during the runs was a mean of 25% to 33% of 20 logical cores
  (`cpu.csv` in each run folder). An uncapped player keeps its main thread, render thread and job workers
  busy, so this figure includes the player itself; the idle gate before each start is the host-quiet
  evidence, the in-run figure is not. Per-arm in-run means are steady (`gameobject` 31% to 33%, `dots` 25% to 27%),
  which is consistent with no outside load arriving mid-run.
- **`gameobject` `ramp-800` view count.** The planned ramp logs no line after its last phase, so in the
  leg-2 runs the `gameobject` view count at the end of `ramp-800` is not in the log (the `dots` arm has
  `Memory[]` `EntityCount`). The extension runs log it: 800 views at the end of `ramp-800` and 1600 at the
  end of `ramp-1600`, both arms, all three repeats. The leg-2 `gameobject` runs are VALID on that evidence.
- **Raw files.** `report.json` in each run folder is the recorder's file copied unchanged; the
  `[BENCH-FILE]` line in `player-excerpt.txt` names it with the user folder replaced by `<user-home>`.
  Full player logs stay on the build host (under the gitignored `Builds/`), not committed.
- **Android.** `adb devices` (Unity-bundled `adb`) was empty at 2026-12-31T21:57:37Z, after the PC legs.
  Re-checked empty at 2026-12-31T22:00:10Z, before this record was handed over. Every Android cell is
  `NOT_RUN (phone not attached)`.

### 2027-01-01 (UTC), review fixes, no measured number or expected value changed

- **`GpuMeanMs` is present but untrusted.** The record said GPU time is 0. It is not: the recorder calls
  `FrameTimingManager.GetLatestTimings` every frame and averages every non-zero `gpuFrameTime` into
  `GpuMeanMs`. Over the 18 committed `report.json` files (114 `GpuMeanMs` values, phases and `Overall`),
  81 values lie between 0.084 and 0.487 ms and 33 values lie between about 1.1e7 and 3.6e9 ms. The large
  values occur in `Overall` and in some `ramp-0` to `ramp-200` phase entries. Frame timing stats are off
  project-wide, so neither range is a GPU time this record can stand behind. `GpuMeanMs` is not read for
  any figure, criterion or cap here; GPU time stays "not measured" (see "Limitations").
- **Snapshot count at the leg-2 `ramp-800` end.** The absolute-bound paragraph said 450 snapshots for every
  measured phase. The leg-2 `ramp-800` snapshot count is `NOT CHECKED` in each leg-2 `run.md` (no log line
  follows the last phase). The paragraph is qualified accordingly; the extension runs check the count at
  `ramp-800` and `ramp-1600` (450 each).
- **Excerpt files renamed.** The per-run excerpts were named `player-excerpt.log`, which the repository's
  `.gitignore` (`*.log`) excludes, so they were not committed. They are renamed `player-excerpt.txt`,
  content unchanged, and the references in this record and in `README.md` follow.
