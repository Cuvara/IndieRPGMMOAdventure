# g14-pc-dots-20261231-5

- Verdict: **VALID** - leg 2: absolute bound holds, not truncated, development build, uncapped, repeat agreement within 10% at every count, idle-host gate passed before start
- Arm: `dots`, report label `entitycap-dots`
- UTC start (runner): 2026-12-31T21:23:18Z, end: 2026-12-31T21:26:32Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:23:22Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 275789 over 190.0 s
- Host CPU during run (typeperf, 5 s): mean 26.9%, max 33.4% over 37 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.407 | 0.341 | 0.455 | 0.636 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=84463 fps=2815.4 |
| `ramp-50` | 50 | 0.627 | 0.518 | 0.702 | 1.264 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=50130 fps=1856.7 |
| `ramp-100` | 100 | 0.739 | 0.637 | 0.823 | 2.176 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=41180 fps=1525.2 |
| `ramp-200` | 200 | 1.035 | 0.901 | 1.146 | 2.108 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=29196 fps=1081.3 |
| `ramp-400` | 400 | 1.712 | 1.513 | 1.884 | 3.328 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=17486 fps=647.6 |
| `ramp-800` | 800 | 2.955 | 2.612 | 3.193 | 6.039 | 0 | 0 | no line after last phase; Memory EntityCount max=811 (OK, count + system entities) | snapshots: NOT CHECKED (no line after last phase) | frames=10151 fps=376.0 |
