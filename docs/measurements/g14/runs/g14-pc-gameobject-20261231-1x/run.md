# g14-pc-gameobject-20261231-1x

- Verdict: **VALID** - extension: absolute bound holds in every measured phase (views 800 and 1600 at phase end), not truncated, development build, uncapped, repeat agreement within 10%, idle-host gate passed before start
- Arm: `gameobject`, report label `entitycap-gameobject`
- UTC start (runner): 2026-12-31T21:37:58Z, end: 2026-12-31T21:39:53Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:38:02Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases override 0:30,800:30,1600:30,0:10, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 191286 over 110.0 s
- Host CPU during run (typeperf, 5 s): mean 32.5%, max 35.7% over 21 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.409 | 0.339 | 0.460 | 0.781 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=84802 fps=2826.7 |
| `ramp-800` | 800 | 1.139 | 0.948 | 1.266 | 1.833 | 0 | 0 | views=800 world=800 at phase end: OK | snapshots=450 (expected 450): OK | frames=27736 fps=1027.3 |
| `ramp-1600` | 1600 | 1.810 | 1.489 | 2.021 | 2.838 | 0 | 0 | views=1600 world=1600 at phase end: OK | snapshots=450 (expected 450): OK | frames=17587 fps=651.4 |
| `ramp-0` | 0 | 0.403 | 0.336 | 0.449 | 0.581 | 0 | 0 | no line after last phase; GameObject arm has no ECS entity count: NOT CHECKED in this run | snapshots: NOT CHECKED (no line after last phase) | frames=20004 fps=2858.0 |
