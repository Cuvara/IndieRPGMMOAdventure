# g14-pc-dots-20261231-4

- Verdict: **VALID** - leg 2: absolute bound holds, not truncated, development build, uncapped, repeat agreement within 10% at every count, idle-host gate passed before start
- Arm: `dots`, report label `entitycap-dots`
- UTC start (runner): 2026-12-31T21:12:48Z, end: 2026-12-31T21:16:03Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:12:52Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 274902 over 190.0 s
- Host CPU during run (typeperf, 5 s): mean 27.2%, max 35.8% over 37 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.421 | 0.345 | 0.477 | 0.728 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=83210 fps=2773.7 |
| `ramp-50` | 50 | 0.607 | 0.511 | 0.673 | 1.029 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=50941 fps=1886.7 |
| `ramp-100` | 100 | 0.796 | 0.673 | 0.874 | 1.313 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=39205 fps=1452.1 |
| `ramp-200` | 200 | 1.025 | 0.893 | 1.126 | 7.990 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=29458 fps=1091.1 |
| `ramp-400` | 400 | 1.653 | 1.482 | 1.794 | 2.699 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=17898 fps=662.9 |
| `ramp-800` | 800 | 2.822 | 2.505 | 3.007 | 4.535 | 0 | 0 | no line after last phase; Memory EntityCount max=811 (OK, count + system entities) | snapshots: NOT CHECKED (no line after last phase) | frames=10553 fps=390.8 |
