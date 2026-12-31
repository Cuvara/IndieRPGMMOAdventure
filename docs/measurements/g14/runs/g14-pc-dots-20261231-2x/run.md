# g14-pc-dots-20261231-2x

- Verdict: **VALID** - extension: absolute bound holds in every measured phase (views 800 and 1600 at phase end), not truncated, development build, uncapped, repeat agreement within 10%, idle-host gate passed before start
- Arm: `dots`, report label `entitycap-dots`
- UTC start (runner): 2026-12-31T21:48:12Z, end: 2026-12-31T21:50:07Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:48:17Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases override 0:30,800:30,1600:30,0:10, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 154751 over 110.0 s
- Host CPU during run (typeperf, 5 s): mean 26.1%, max 31.7% over 21 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.422 | 0.348 | 0.474 | 0.734 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=82558 fps=2751.9 |
| `ramp-800` | 800 | 2.842 | 2.557 | 3.036 | 4.096 | 0 | 0 | views=800 world=800 at phase end: OK | snapshots=450 (expected 450): OK | frames=10387 fps=384.7 |
| `ramp-1600` | 1600 | 5.130 | 4.672 | 5.356 | 6.340 | 0 | 0 | views=1600 world=1600 at phase end: OK | snapshots=450 (expected 450): OK | frames=5706 fps=211.3 |
| `ramp-0` | 0 | 0.422 | 0.352 | 0.472 | 0.636 | 0 | 0 | no line after last phase; Memory EntityCount max=1611 (not a check for this phase) | snapshots: NOT CHECKED (no line after last phase) | frames=19061 fps=2724.5 |
