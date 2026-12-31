# g14-pc-dots-20261231-6

- Verdict: **VALID** - leg 2: absolute bound holds, not truncated, development build, uncapped, repeat agreement within 10% at every count, idle-host gate passed before start
- Arm: `dots`, report label `entitycap-dots`
- UTC start (runner): 2026-12-31T21:32:47Z, end: 2026-12-31T21:36:02Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:32:52Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 273455 over 190.0 s
- Host CPU during run (typeperf, 5 s): mean 27.0%, max 32.9% over 37 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.415 | 0.346 | 0.461 | 0.672 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=83123 fps=2770.8 |
| `ramp-50` | 50 | 0.619 | 0.520 | 0.693 | 6.162 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=50032 fps=1853.1 |
| `ramp-100` | 100 | 0.766 | 0.650 | 0.858 | 1.406 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=40210 fps=1489.3 |
| `ramp-200` | 200 | 1.053 | 0.915 | 1.154 | 1.831 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=28772 fps=1065.6 |
| `ramp-400` | 400 | 1.722 | 1.527 | 1.908 | 2.853 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=17351 fps=642.6 |
| `ramp-800` | 800 | 2.878 | 2.582 | 3.078 | 4.524 | 0 | 0 | no line after last phase; Memory EntityCount max=811 (OK, count + system entities) | snapshots: NOT CHECKED (no line after last phase) | frames=10282 fps=380.8 |
