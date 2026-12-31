# g14-pc-gameobject-20261231-5

- Verdict: **VALID** - leg 2: absolute bound holds, not truncated, development build, uncapped, repeat agreement within 10% at every count, idle-host gate passed before start; view count at the end of ramp-800 is not logged in this plan and is covered by the extension runs' check
- Arm: `gameobject`, report label `entitycap-gameobject`
- UTC start (runner): 2026-12-31T21:18:33Z, end: 2026-12-31T21:21:48Z, exit code 0
- Recorder `StartedAtUtc`: 2026-12-31T21:18:37Z
- Harness commit: 932896c (record 008fb59); Unity 6000.6.7f1; build target StandaloneWindows64, Mono2x, development build = True
- Plan: phases baked 0:30,50:30,100:30,200:30,400:30,800:30, warm-up 10 s, settle 3 s, seed 1729, snapshot 15 Hz, MaxExpectedFps 5000
- Window: 1280x720 windowed
- Host: MS-7D99 (Micro-Star International Co., Ltd.); Intel Core i5-14600KF; NVIDIA GeForce RTX 5060 driver 32.0.16.2124; Windows 11  (10.0.26300); 32546 MB; power plan Ultimate Performance
- Frame pacing line: `[ENTITY-CAP] desktop uncapped: vSyncCount 0 -> 0, targetFrameRate -1 -> -1.` (OK)
- Truncated: False; total frames 388973 over 190.0 s
- Host CPU during run (typeperf, 5 s): mean 31.5%, max 34.9% over 37 samples (includes the player itself)
- `report.json`: recorder file copied unchanged

| Phase | Count | P95 ms | Median ms | P99 ms | Max ms | GC/frame median B | GC spikes | Views (absolute bound) | Snapshots | Frames |
|---|---|---|---|---|---|---|---|---|---|---|
| `ramp-0` | 0 | 0.402 | 0.337 | 0.447 | 1.380 | 0 | 0 | views=0 world=0 at phase end: OK | snapshots=600 (expected 600 incl. 10 s warm-up): OK | frames=85463 fps=2848.8 |
| `ramp-50` | 50 | 0.486 | 0.393 | 0.538 | 1.603 | 0 | 0 | views=50 world=50 at phase end: OK | snapshots=450 (expected 450): OK | frames=65751 fps=2435.2 |
| `ramp-100` | 100 | 0.523 | 0.427 | 0.578 | 0.809 | 0 | 0 | views=100 world=100 at phase end: OK | snapshots=450 (expected 450): OK | frames=60527 fps=2241.7 |
| `ramp-200` | 200 | 0.592 | 0.490 | 0.656 | 0.957 | 0 | 0 | views=200 world=200 at phase end: OK | snapshots=450 (expected 450): OK | frames=53352 fps=1976.1 |
| `ramp-400` | 400 | 0.773 | 0.654 | 0.859 | 1.659 | 0 | 0 | views=400 world=400 at phase end: OK | snapshots=450 (expected 450): OK | frames=40171 fps=1487.8 |
| `ramp-800` | 800 | 1.103 | 0.930 | 1.226 | 1.721 | 0 | 0 | no line after last phase; GameObject arm has no ECS entity count: NOT CHECKED in this run | snapshots: NOT CHECKED (no line after last phase) | frames=28255 fps=1046.4 |
