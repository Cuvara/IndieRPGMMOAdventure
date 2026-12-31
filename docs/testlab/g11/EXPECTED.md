# G11 expected values: two clients prove the GameObject path

Written before any live run. The run is graded against this file by `g11_grade.py`, which prints one PASS/FAIL row per
value below (row ids match) and exits non-zero on any FAIL. Missing evidence is FAIL, never a pass.

- Scenario: `G11-gameobject-proof.json` (`testlab.py run docs/testlab/g11/G11-gameobject-proof.json`). Client 0 is **A**, client 1 is **B**, map `map_01`, 2 clients, 66 s.
- Grader: `python3 g11_grade.py <testlab run dir>`. Self-test: `python3 g11_grade.py --selftest` (synthetic data, every row goes red on data that breaks it).
- Step and action times are read by the grader from the scenario file, so they cannot drift apart.
- Players present through the GameObject path (`Cuvara.Netcode.GameObjects`, scene `GameObjectTestLab`).

## Scenario timeline (scenario seconds)

| t | Who | What |
|---|---|---|
| 4 to 8 | B | walks `(0, +1)` for 4 s |
| 11 to 15 | A | walks `(-1, 0)` for 4 s |
| 20 | A | one jump |
| 24 | B | one jump |
| 28 to 36 | A | Fire Bolt at the nearest enemy within 20 u, every 1.0 s (8 casts) |
| 42 | A | `reconnect`: the gameplay link drops, `ReconnectPolicy` rejoins |
| 54 to 57 | B | walks `(0, -1)` for 3 s |

Server settings (`server_env`): `GAMESERVER_ENEMY_MAX=4`, `GAMESERVER_ENEMY_MAX_PER_PLAYER=2` (few enemies),
`GAMESERVER_ENEMY_HP=100` (a hit shows an hp drop instead of a kill), `GAMESERVER_ENEMY_ATTACKS=false` (nobody is hurt).
All other values are server defaults. Planned geometry: A ends near `(-19, 0.5)`, B near `(-1, 6)` after the last walk
and `(-1, 21)` at its peak, so the largest planned separation is about 28 u, and 34 u with the spawn scatter (3 u each).

Source files are in `rpg-mmo-server/backend` (`gameserver-dotnet/...` abbreviated `gs/`).

## Constants and where they come from

| Constant | Value | Source |
|---|---|---|
| Player speed | 5.0 u/s | `gs/GameServer/Server/ServerDefaults.cs` `DefaultPlayerSpeed` |
| AOI radius | 50 u | `ServerDefaults.AoiRadius` |
| Server tick | 60 Hz critical | `/status` `tick_rate`; `Shared.GameLogic` motor steps once per tick |
| Gravity, jump speed | 20 u/s2, 8 u/s | `gs/Shared.GameLogic/Systems/CharacterMotor.cs` `DefaultGravity`, `DefaultJumpSpeed` |
| Ground | z = 0 | `map_01` has no geometry file (`content/maps/` holds only `dev_arena`): flat |
| Fire Bolt | ability 4, projectile, power 15, cooldown 45 ticks (0.75 s), speed 20, range 25 | `content/abilities.json`; the client binds its cast to the lowest-id projectile ability (`GameContentCatalog.FirstProjectileAbility`) |
| Damage formula | `attack + power - defense`, min 1 | `Shared.GameLogic/Systems/AbilityLogic.cs` `CalculateEffectDamage` |
| Player attack, enemy defense | 10, 2 | `ServerDefaults.DefaultPlayerAttack`, `EnemyAiTuning.EnemyDefense` |
| Burning | 4 per 60 ticks, 180 ticks, 3 stacks | `content/statuses.json` id 1 |
| Entity hold | 30 s on a map | `shared/constants/ttl.go` `EntityHoldTTL`; `ServerOptions.HoldTtl` (`Program.cs`) |
| Debug entity row | `[id, type, x, y, hp, max_hp, dead, speed]` | `GameServer/Observability/DebugEntitiesDocument.cs`; no z |
| Sample row | `[id, type, local, rx, ry, x, y, rz, z]` | contract item 4; `rx, ry, rz` rendered wire space, `x, y, z` received |
| `game_event` | `type` is the enum name (`Damage`), `amount` a number only for Damage/Heal/XpGain/LevelUp/StatusApplied, `source`/`target` entity ids | contract item 5 |

Hostility: a projectile only hurts entities of a different type than the caster, so players cannot hit each other.
The fight is A against enemies, observed by B.

## Expected values

Each row: value, tolerance, derivation. "Rendered" means `rx, ry, rz` in the observer's `samples.ndjson`
(20 Hz). Window means use at least 5 rows.

### Presence

| Row | Expected | Tolerance | Derivation |
|---|---|---|---|
| P1 | `presentation == "gameobject"` in both `summary.json` | exact | contract item 3: a `NetworkWorldPresenter` exists in the scene |
| V0 | max A to B distance on the server (5 Hz, st 1 to 65) <= 45 u | 5 u margin under AOI 50 | planned worst case about 34 u (timeline above); beyond 50 the server rightly hides a player |
| V1 | A's sample rows contain B (remote) in >= 98 % of rows, st 1 to 65, skipping the 2 s after A's rejoin | 2 % | AOI 50 covers the whole run (V0); the 2 s after a rejoin are the keyframe and spawn lag, judged by C10 |
| V2 | B's sample rows contain A (remote) in >= 98 % of rows, st 1 to 65, including A's link drop | 2 % | the server keeps a dropped player's entity for the hold (`PlayerTag.Linkdead`, not filtered from snapshots) |

### Move

| Row | Expected | Tolerance | Derivation |
|---|---|---|---|
| M1 | A sees B's rendered position change by `(0, +20)` between st 2.5 to 3.5 and st 9.5 to 10.5 | error vector <= 1.0 u | 5.0 u/s x 4 s = 20 u along +y; 1 u is 0.2 s of input edge and send interval jitter |
| M2 | A sees B at 5.0 u/s (least-squares slope of rendered position, st 5 to 7) | +-0.75 u/s | `DefaultPlayerSpeed`; 15 % covers 20 Hz sampling and interpolation |
| M3 | B sees A's rendered position change by `(-20, 0)` between st 9.5 to 10.5 and st 16.5 to 17.5 | error vector <= 1.0 u | 5.0 u/s x 4 s, direction `(-1, 0)` |
| M4 | B sees A at 5.0 u/s (slope, st 12 to 14) | +-0.75 u/s | same as M2 |
| M5 | rendered vs server position at rest: B in A's view (st 9.5 to 10.5), A in B's view (st 16.5 to 17.5) | <= 0.5 u | `lab/analyze.py` S06 thresholds are p95 0.35 u and max 1.0 u while moving; at rest the interpolator has converged |

### Jump (peak rendered z)

Derivation for the apex and duration: the motor integrates once per 60 Hz tick with semi-implicit Euler
(`vz -= g*dt; z += vz*dt`). With `JumpSpeed` 8 and `Gravity` 20, `vz_k = 8 - k/3` after k ticks and
`z_n = (8n - n(n+1)/6) / 60`. The apex is `z_23 = z_24 = 92/60 = 1.5333 u` (the continuous value 1.6 minus 0.067),
and z returns to 0 at tick 47, so the jump lasts 47 ticks = 0.783 s. Above z = 0.10 it lasts 0.775 s.
A is the jumper in J1 (observer B), B in J2 (observer A). Window: jump time `t0` to `t0 + 1.6`.

| Row | Expected | Tolerance | Derivation |
|---|---|---|---|
| J1p, J2p | peak rendered `rz` = 1.53 u | +-0.15 u (1.38 to 1.68) | apex 1.5333; snapshot chord error at the apex is at most `(20/8) T^2` = 0.011 u at 15 Hz; 0.15 u leaves room for the view's smoothing |
| J1t, J2t | seconds with rendered `rz` > 0.10 = 0.78 s | +-0.25 s | 0.775 s computed above; 20 Hz sampling (0.05 s) and interpolation corner cutting |
| J1g, J2g | `\|rz\|` <= 0.10 u in [t0-1.0, t0-0.2] and [t0+2.0, t0+3.0] | 0.10 u | flat ground z = 0; wire z = Unity y minus `PivotHeight` (contract item 3), so a wrong pivot shows here |
| J1r, J2r | peak received `z` = 1.50 u | +-0.10 u (1.40 to 1.60) | apex 1.5333 cannot be exceeded; a snapshot interval of at most 66 ms loses at most `10 (T/2)^2` = 0.011 u; the rest is slack for a slower replication rate |

### Fight

B observes A casting Fire Bolt. Enemies have 100 hp and do not attack.

| Row | Expected | Tolerance | Derivation |
|---|---|---|---|
| F1 | at least 1 `game_event` of type `Damage` with `source == A's user id` in B's `events.ndjson` | count >= 1 | A's player entity id is its user id; B is inside the AOI of A (V0) and of the target (enemies stay near the players) |
| F2 | first such event: `amount == 23`, `target` starts with `enemy-` | amount exact (0) | `attack 10 + power 15 - defense 2 = 23`; the event carries the damage applied, after mitigation, unclamped (`CombatResolver.ApplyDamage`) |
| F3 | every `(tick, target, amount)` of A's own Damage events (source A) also appears in B's | 0 missing | the event is sent to every connection that sees a participant; B sees both A and the target |
| F4 | server hp of the first target: max over [st_e-1.5, st_e-0.6] = 100, min over [st_e-0.1, st_e+1.0] in 69 to 77 (expected 77) | before exact; after -8 | `GAMESERVER_ENEMY_HP=100`; `100 - 23 = 77`; up to two burning ticks of 4 (`statuses.json` id 1, interval 60 ticks) fit in the window. `st_e` is the scenario time of the event at B, at most 0.3 s after the hit |
| F5 | at least 4 Damage events with source A at B | >= 4 of 8 casts | 8 casts planned (st 28 to 35, 1.0 s apart, above the 0.75 s cooldown); chasers park at contact range 1.0 u, so most 0.3 u-radius bolts connect; at least half is a conservative floor |

### Reconnect inside the 30 s hold

A's `reconnect` action calls `FrameReadTap.DropLink()`; `ReconnectPolicy` goes back through the gateway.
The server keeps A's entity (`PlayerTag.Linkdead`) for `EntityHoldTTL` = 30 s, or supersedes the old session when the
rejoin arrives first.

| Row | Expected | Tolerance | Derivation |
|---|---|---|---|
| C1 | A's `reconnect_requested` with `dropped: true` at st 42 | +-1.0 s | the plan action fires at its `t0` on the first frame at or after it |
| C2 | `reconnected` event within 25 s of `reconnect_requested` (and after it) | 0 < dt <= 25 s | hold 30 s minus 5 s margin (the margin `lab/analyze.py` also uses for sampling slack) |
| C3 | `rejoin_state.user_id` is A's user id, and A's `in_world` events carry one user id | exact | device auth gives the same Nakama user; docs/TESTLAB.md "Rejoin events" |
| C4 | the rejoin's `rejoin_state`: `entity_id` = A's id, `present` true, `generation` = previous + 1 | exact | `NetworkClient.Generation` grows by one per reconnect; the first snapshot after a join is a keyframe, so the own entity is present |
| C5 | position in `rejoin_state` within 0.5 u of `pre_drop_state` | <= 0.5 u | A is idle from st 15 on; a held entity is frozen and out of enemy reach (`Linkdead`) |
| C6 | server samples (st 2 to 65) hold exactly the two players A and B | >= 98 % of samples | the hold keeps one entity per user across the drop; the same user id never creates a second entity |
| C7 | B's rows hold exactly one remote player and it is A: st [drop-4, drop-0.5] and [rejoin+2, rejoin+6] | >= 98 % of rows each | one user, one entity; `rejoin` = time of `reconnected` |
| C8 | remote player ids in all of B's rows are exactly {A} | exact | no second A entity at any time of the run |
| C9 | longest stretch without A in B's rows, from drop-1 to rejoin+2 | <= 1.0 s | the held entity stays in the replicated set for the hold |
| C10 | A's first row containing B at or after the rejoin comes within 2.0 s | <= 2.0 s | the first snapshot after the join is a keyframe with every entity in the AOI; the view spawns on the next frame; 20 Hz rows |
| C11 | A sees B's rendered position change by `(0, -15)` between st 52.5 to 53.5 and st 58.5 to 59.5 | error vector <= 1.0 u | 5.0 u/s x 3 s = 15 u along -y; needs A back in the world before st 52.5 (C2 allows up to 25 s from st 42, so a late rejoin shows here as FAIL, not as a pass) |
| C12 | A's rendered B vs server B at st 58.5 to 59.5 | <= 0.5 u | same as M5 |

## Existing analyzers in the scenario

`clients_in_world`, `distinct_user_ids`, `same_game_server`, `players_online` (mode `last`, expected 2),
`clients_completed`, `client_log_clean` (allows the planned link-drop exception text), `kcp_health`
(`max_sessions_closed` 2, inbound drops not judged because the drop is the point), `snapshot_order`.
They are generic and say nothing about what was rendered; the rows above are the proof.

## What would count as a failure of the expectation, not of the run

If the first live run fails a row, decide before changing this file whether the derivation or the client is wrong,
and record that decision with the run. Do not edit a tolerance to fit a measurement.
