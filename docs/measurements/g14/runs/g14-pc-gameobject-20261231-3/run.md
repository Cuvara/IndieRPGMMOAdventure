# g14-pc-gameobject-20261231-3

- Verdict: **DEGRADED** - leg 1: repeat agreement failed (spread over median above 10% for this arm's leg; later runs slower); host load not sampled during leg 1. Every absolute-bound check that the log allows passed. Excluded from aggregates and the cap; kept for the record.
- Arm: `gameobject`, report label `entitycap-gameobject`
- UTC start (runner): 2026-12-31T20:50:15Z, end: 2026-12-31T20:53:29Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T20:50:19Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 361306 over 190.0 s
- Host CPU during run (typeperf, 5 s): NOT SAMPLED (leg 1 had no sampler)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.462 | 0.358 | 0.536 | 0.813 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=79402 fps=2646.7 |
| `ramp-50` | 50 | 0.552 | 0.412 | 0.656 | 1.086 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=61502 fps=2277.9 |
| `ramp-100` | 100 | 0.582 | 0.448 | 0.679 | 1.418 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=57089 fps=2114.4 |
| `ramp-200` | 200 | 0.675 | 0.520 | 0.778 | 1.318 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=49633 fps=1838.3 |
| `ramp-400` | 400 | 0.911 | 0.707 | 1.077 | 2.371 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=36649 fps=1357.4 |
| `ramp-800` | 800 | 1.274 | 1.012 | 1.476 | 2.606 | 0 | 0 | no line after last phase; GameObject arm has no ECS entity count: NOT CHECKED in this run | snapshots: NOT CHECKED (no line after last phase) | frames=25777 fps=954.7 |
