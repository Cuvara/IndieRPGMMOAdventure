# g14-pc-dots-20261231-3

- Verdict: **DEGRADED** - leg 1: repeat agreement failed (spread over median above 10% for this arm's leg; later runs slower); host load not sampled during leg 1. Every absolute-bound check that the log allows passed. Excluded from aggregates and the cap; kept for the record.
- Arm: `dots`, report label `entitycap-dots`
- UTC start (runner): 2026-12-31T20:53:59Z, end: 2026-12-31T20:59:17Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T20:54:03Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 209109 over 190.0 s
- Host CPU during run (typeperf, 5 s): NOT SAMPLED (leg 1 had no sampler)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.450 | 0.359 | 0.518 | 1.102 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=79708 fps=2657.0 |
| `ramp-50` | 50 | 1.041 | 0.564 | 1.486 | 3.994 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=41955 fps=1553.9 |
| `ramp-100` | 100 | 1.792 | 1.327 | 2.066 | 3.330 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=19821 fps=734.2 |
| `ramp-200` | 200 | 2.348 | 1.891 | 2.601 | 3.342 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=14023 fps=519.4 |
| `ramp-400` | 400 | 3.245 | 2.739 | 3.505 | 4.470 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=9727 fps=360.3 |
| `ramp-800` | 800 | 4.531 | 3.913 | 4.970 | 6.684 | 0 | 0 | no line after last phase; Memory EntityCount max=811 (OK, count + system entities) | snapshots: NOT CHECKED (no line after last phase) | frames=6818 fps=252.5 |
