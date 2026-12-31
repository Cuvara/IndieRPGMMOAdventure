# g14-pc-dots-20261231-1x

- Verdict: **VALID** - extension: absolute bound holds in every measured phase (views 800 and 1600 at phase end), not truncated, development build, uncapped, repeat agreement within 10%, idle-host gate passed before start
- Arm: `dots`, report label `entitycap-dots`
- UTC start (runner): 2026-12-31T21:41:23Z, end: 2026-12-31T21:43:17Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:41:27Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases override 0:30,800:30,1600:30,0:10, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 154131 over 110.0 s
- Host CPU during run (typeperf, 5 s): mean 25.3%, max 31.2% over 21 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.418 | 0.349 | 0.471 | 0.715 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=601 (expected 600 incl. 10 s warm-up): OK | frames=82539 fps=2751.3 |
| `ramp-800` | 800 | 2.896 | 2.585 | 3.086 | 4.227 | 0 | 0 | views=800 world=800 at phase end: OK | snapshots=450 (expected 450): OK | frames=10269 fps=380.3 |
| `ramp-1600` | 1600 | 5.169 | 4.719 | 5.384 | 7.042 | 0 | 0 | views=1600 world=1600 at phase end: OK | snapshots=450 (expected 450): OK | frames=5644 fps=209.1 |
| `ramp-0` | 0 | 0.423 | 0.348 | 0.471 | 0.625 | 0 | 0 | no line after last phase; Memory EntityCount max=1611 (not a check for this phase) | snapshots: NOT CHECKED (no line after last phase) | frames=19244 fps=2750.6 |
