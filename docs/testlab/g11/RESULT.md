# G11 result: two clients on the GameObject path, recorded run

The expected values are in `EXPECTED.md`, committed in 7bd9f22 before any live run. They were not edited after the
run. The C12 window was not widened.

## Verdict

**33 of 34 rows PASS. C12 is INCONCLUSIVE because evidence is missing. No row failed on a measured value.**

A sees B, and B sees A, for move, jump (Z), fight and reconnect inside the 30 s hold. Two independent runs gave the
same grade.

| Run | testlab result | `g11_grade.py` |
|---|---|---|
| `20261231T185006Z-G11-sqmd` | 8 PASS, 0 FAIL, 1 INCONCLUSIVE (provenance), 2 INFO | 33/34 PASS, C12 no evidence |
| `20261231T185341Z-G11-qkfg` | 8 PASS, 0 FAIL, 1 INCONCLUSIVE (provenance), 2 INFO | 33/34 PASS, C12 no evidence |

Each run directory under `runs/` holds `grade.txt` (the grader output), `report.md` and `results.json` (testlab).
Local paths, the stack host and its address are replaced with placeholders. Raw player logs are not committed,
because they contain the game server address.

## What each row group proved (run `sqmd`)

- **P1:** both clients presented through the GameObject path (`presentation: gameobject`).
- **Visibility (V0 to V2):** A saw B in 98.9 % of its sample rows, and B saw A in 100 %, also during A's link drop.
  The largest separation was 26.6 u (AOI radius 50 u).
- **Move (M1 to M5):** each client saw the other walk exactly 20 u at 5.00 u/s. At rest, the rendered position was
  0.00 u from the server position.
- **Jump (J1, J2):** the peak rendered Z was 1.527 u (expected 1.53 +- 0.15 u). The peak received Z was 1.533 u and
  1.528 u. The air time was 0.87 s and 0.90 s (expected 0.78 +- 0.25 s). Both clients stayed on the ground before and
  after the jump.
- **Fight (F1 to F5):** B recorded 12 Damage events with A as the source. The first hit was 23 points on `enemy-7`,
  and the server hp went from 100 to 77. A and B recorded the same 12 hits.
- **Reconnect (C1 to C11):** the link drop fired at 42.00 s. A was back after 0.91 s, as the same user, with its own
  entity in the first rejoin snapshot (generation 1 to 2). The held entity did not move. The server held exactly A
  and B in all 108 samples. B saw exactly one A entity for the whole run, and A was absent from B's rows for at most
  0.05 s. A saw B again 0.05 s after the rejoin, and saw B walk 15 u in -y.

Run `qkfg` passed the same rows with close values: A saw B in 98.6 % of rows, peak rendered Z 1.523 u and 1.525 u,
first hit 23 points on `enemy-16` (100 to 77), and A reconnected 1.20 s after the drop. See its `grade.txt`.

## C12: INCONCLUSIVE, missing evidence

C12 compares A's rendered B with the server's B in the 1 s window 58.5 s to 59.5 s. The grader needs at least two
server samples there. The `/debug/entities` probe reaches the external stack over SSH and samples at about 1.3 to 1.7 Hz,
so in both runs the window held only one sample. The grader prints this as FAIL ("no evidence"), because its rule
is that missing evidence never passes. This is not a measured mismatch: M5 (the same comparison at rest before the
reconnect) measured 0.00 u, and C11 confirms A tracks B after the rejoin.

**Follow-up for the next run:** raise the server entity probe rate on the external stack, or write a 3 s C12
window into the expected values before that run.

## Provenance and deviations

- Server: the scratch stack on the stack host, `rpg-mmo-server` at `d563e9cc`. The scratch images carry revision
  label `d563e9cc`, which matches the checkout.
- **No `--build-server`.** The stack host had 2.8 GB free disk at the window start, which is below the 3 GB abort
  limit, so the existing scratch images were used (`stack.sh --scratch up --no-build`). No images were built.
- Client: the player `Builds/G11GameObjectTestLab/StandaloneWindows64/IndieRPGMMOAdventure.exe` was built from
  7bd9f22 plus the uncommitted G11 tree. That tree's content was then committed as 6239b1f and 8627c70. The
  player has no client-sha stamp, so testlab grades its provenance row INCONCLUSIVE.
- testlab: `rpg-factory` at `5af409f27b`, `--stack-mode external`, `--stack-forward nakama`,
  `--stack-port REDIS_PORT=7399`. Teardown was `stack.sh --scratch --wipe down` after each run.
