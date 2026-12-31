# g14-pc-gameobject-20261231-4

- Verdict: **VALID** - leg 2: absolute bound holds, not truncated, development build, uncapped, repeat agreement within 10% at every count, idle-host gate passed before start; view count at the end of ramp-800 is not logged in this plan and is covered by the extension runs' check
- Arm: `gameobject`, report label `entitycap-gameobject`
- UTC start (runner): 2026-12-31T21:08:03Z, end: 2026-12-31T21:11:18Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:08:07Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 390448 over 190.0 s
- Host CPU during run (typeperf, 5 s): mean 31.3%, max 37.0% over 37 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.401 | 0.337 | 0.447 | 0.612 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=600 (expected 600 incl. 10 s warm-up): OK | frames=85694 fps=2856.4 |
| `ramp-50` | 50 | 0.486 | 0.391 | 0.536 | 1.196 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=65993 fps=2444.2 |
| `ramp-100` | 100 | 0.523 | 0.424 | 0.575 | 0.841 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=60779 fps=2251.1 |
| `ramp-200` | 200 | 0.587 | 0.482 | 0.650 | 0.951 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=53821 fps=1993.4 |
| `ramp-400` | 400 | 0.778 | 0.654 | 0.863 | 1.362 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=40151 fps=1487.1 |
| `ramp-800` | 800 | 1.095 | 0.925 | 1.218 | 1.764 | 0 | 0 | no line after last phase; GameObject arm has no ECS entity count: NOT CHECKED in this run | snapshots: NOT CHECKED (no line after last phase) | frames=28422 fps=1052.6 |
