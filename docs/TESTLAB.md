# Testlab hooks in the client

The rpg-factory testlab (`rpg-factory/testlab/README.md`) drives real, rendered players of this game through scripted scenarios: no keyboard, no mouse, no window focus. It grades each run from what the clients rendered and what the server reported. This page describes the client side of that contract.

## Input seam (production code)

`Assets/Scripts/Input/GameplayInput.cs` (assembly `NDC.Scripts.Input`):

- **`IGameplayInputSource`** has these members:
  - `ReadMove`
  - `JumpPressed` / `CastPressed` / `PickupPressed` / `InventoryTogglePressed`
  - `TryPointerPosition`
  - `TryAimPoint`, an explicit wire-space aim for a cast.
- **`GameplayInputRouter`** (`Assets/Scripts/Input/GameplayInputRouter.cs`) is the single holder, registered in the root scope as `IGameplayInputSource`:
  - It forwards to `DeviceGameplayInputSource` (keyboard, mouse, pointer) by default.
  - `Override(source)` replaces the source, `ClearOverride()` restores the devices. `TestLabRunner` resolves the router from the root container and calls these; it writes no static.
  - A new container builds a new router, so every play starts on the devices.
- **`GameplayInput.Source`** is an `[Obsolete]` static forwarder to the live router, kept for one release. No production code reads it.
- **Readers:** `DotsWorldBridge` (move, jump, cast, aim; `Construct` injection) and `GameplayPanelDriver` (pickup, inventory; constructor injection) read the injected source.

The send schedule, `SendInput`, `LocalMovePredictor.RecordInput`, clock steering and projectile prediction are unchanged. One component still owns input (`docs/DOTS-WIRING.md`); only where the values come from is pluggable.

## Test runtime (`Assets/TestLab/`, assembly `NDC.TestLab`)

**When it compiles.**
- `defineConstraints: CUVARA_TESTLAB || UNITY_INCLUDE_TESTS`.
- In the Editor it compiles, so EditMode tests can reach it.
- In a player it compiles only when built with `PlayerBuilder -extraDefines CUVARA_TESTLAB`.
- A normal build contains no `NDC.TestLab.dll`.

**When it runs.**
- `TestLabBootstrap` (`AfterSceneLoad`) does nothing unless the player was started with `-testlab-plan <plan.json> -testlab-out <dir> [-testlab-control <control.json>]`.

**Components.**
- `TestLabRunner`:
  - installs `ScriptedInputSource`;
  - waits for the shared start instant in `control.json`;
  - plans the controls each frame with `TestLabInputPlanner` (pure, EditMode-tested);
  - records the run. Recorded data:
    - snapshot arrivals;
    - received and rendered positions (with height) of every replicated entity at the plan's `sample_hz`, from the DOTS or the GameObject views (see "Presentation mode and the GameObject path");
    - every received game event (`game_event`);
    - per-frame render discontinuities (`RenderJumpDetector`);
    - frame times;
    - prediction counters;
    - screenshots (`ScreenCapture`, no focus needed).
- It never writes a transform and never calls `SendInput`.

## Delivery instrumentation (contract C2)

Schema `rpg.testlab.delivery.v2` (v1 until the T14 change below), named in the `configured` event (`delivery_schema`) and in `summary.json` (`delivery.schema`). Two CSV files in the `-testlab-out` directory, each with a header row, comma-separated, invariant culture, `\n` line ends. **An empty field means "not known"**, never zero.

**Clock.** Every `*_us` column is microseconds since player start, read from `System.Diagnostics.Stopwatch` (monotonic) and anchored once to `Time.realtimeSinceStartupAsDouble` when the runner starts (`LabClock`). So `us / 1e6` is on the same axis as the `t` column of `events.ndjson`, `snapshots.ndjson`, `samples.ndjson` and `frames.csv`. Never wall-clock.

### `delivery.csv`: one row per received snapshot

| Column | Meaning |
|---|---|
| `world_tick` | Server tick of the snapshot (`ResolvedSnapshot.Tick`). |
| `recv_us` | When its frame body left the KCP transport (`ITransport.ReadFrameAsync` returned). Empty when the tap is not active. |
| `applied_us` | When the snapshot was merged into the client's world state (`NetworkClient.SnapshotReceived`, which fires after `WorldState.Apply`). The ECS drain (`NetworkViewCommandSystem`) runs later in the same or the next frame. |
| `bytes` | Length of that frame body: after KCP reassembly and the transport key's AES-CFB, before the sealed session is opened and before decoding; without the 4-byte length prefix and without KCP/UDP headers. Empty when the tap is not active. |
| `full` | `1` keyframe, `0` delta. |
| `entities` | Entities in the snapshot after resolve. |
| `frame` | The `render.csv` / `frames.csv` frame that can first show it. |

`applied_us - recv_us` is decode + resolve + merge only: netcode processes a frame synchronously after reading it. The receive time is bounded by the frame rate, because the KCP pump runs on the PlayerLoop (`UniTask.Delay(1, ..., PlayerLoopTiming.Update)`).

### `render.csv`: one row per rendered frame

Written from `RenderPipelineManager.beginContextRendering`, once per frame. A player without rendering (`-nographics`) writes no rows.

**Which render clock.** The shipping client draws remote entities through netcode's managed `WorldViewBinder`. `DotsWorldBridge` feeds `DotsEntityView` untimed `SetState` commands (tick 0), so the drain never calls `InterpolationClock.NoteSnapshot`. The ECS `InterpolationTimeline` clock therefore never gets a sample in this client, and in v1 `render_tick` was always empty. v2 reads the binder (`BinderProbe`, reflection on `DotsWorldBridge`'s private binder field) and names the source in `clock_source`:

- `binder`: `WorldViewBinder.RenderTick` and `LastServerTick`. The binder ticks in `DotsWorldBridge.Update`, and `NetworkViewCommandSystem` drains its states in `InitializationSystemGroup` at the start of the **next** frame. So the value in frame N's row is the one captured in frame N-1's `LateUpdate`, which is the clock the positions drawn in frame N were evaluated at.
- `ecs`: `InterpolationTimeline.Clock` (`RenderTick`, `NewestTick`), read at this frame's render callback, after `PresentationSystemGroup` advanced it. Used only when no binder is readable (a timed-path `SetStateAtTick` consumer).
- empty: neither clock is readable yet.

| Column | Meaning |
|---|---|
| `frame` | Frame index. It is the same index as `frames.csv`. |
| `t_us` | When the frame's rendering started. |
| `render_tick` | The fractional server tick remote entities in this frame are drawn at (see `clock_source`). Empty until a clock is readable. |
| `clock_newest_tick` | The newest server tick that clock has consumed: `WorldViewBinder.LastServerTick` (`binder`) or `InterpolationTimeline.Clock.NewestTick` (`ecs`). Empty with `render_tick`. |
| `newest_tick` | Newest `world_tick` received in this session (the maximum, so a late older tick never lowers it). |
| `newest_recv_us` | `recv_us` of that snapshot, or its `applied_us` when the tap is not active. |
| `snapshot_age_ms` | `(t_us - newest_recv_us) / 1000`: the age of the newest snapshot when this frame was drawn. |
| `clock_source` | v2: `binder` or `ecs`, or empty with `render_tick`. Appended last, so a parser that reads by header name reads v1 and v2 alike. |

`newest_tick` and `newest_recv_us` restart when the network client leaves `InWorld` (a reconnect is a new tick sequence). Interpolation delay in ticks is `newest_tick - render_tick`.

### The transport tap, and when it is absent

`FrameReadTap` replaces the `ITransportFactory` that `NetworkClient` holds (a private field, found by type through reflection) with a factory that wraps the KCP transport. This is test-only code and no production assembly changes. The `delivery_tap` event and `summary.json` `delivery.tap` say what happened:

- `installed`: every gameplay session of the run reads through the tap.
- `late`: a session already existed when the runner found the client. That session's rows have empty `recv_us` and `bytes`; the next join (a reconnect) is tapped.
- `unavailable`: the field was not found (a netcode change). `reason` says why. All rows have empty `recv_us` and `bytes`.

One side effect: `GameSessionClient.DescribeJoinTimeout` recognises a `KcpTransport` by type. Through the wrapper, a join timeout uses its generic message, not "no UDP datagram came back".

**Netcode 0.48.0 and the wrapper** (branch `fix/interpolation/autonomous-playtest`, which compiles against 0.48.0):

- **Leave flush is forwarded.** A graceful leave waits for the KCP send queue to be acknowledged only through `IFlushableTransport`, and the wrapper implements it by forwarding to the KCP transport. So a testlab `quit` delivers its leave exactly as the shipping client does.
- **Receive counters come from the tap.** `GameSessionClient.TransportDatagramsRead`, `TransportReceiveWakeups` and `TransportMaxDatagramsPerWake` find the transport with `as KcpTransport`, which the wrapper defeats, so they read 0 in a testlab player. `summary.json` `kcp` reads the same counters from the wrapped transport instead: `present`, `datagrams_read`, `receive_wakeups`, `max_datagrams_per_wake` and `datagrams_received`. They cover the current (last) gameplay session only.

### Cost

Each snapshot writes one row and each frame writes one row. Nothing is retained per snapshot or per frame, and no call does work proportional to the run's length. Files are flushed once a second with the other outputs. At 60 fps and 20 snapshots/s a one-hour soak is about 216k render rows and 72k delivery rows.

### Disconnect and reconnect

`control.json` still carries only `start_at_unix_ms`, `client_user_ids` and `abort`. A plan can now leave or drop the link from inside the process: see the `quit` and `reconnect` actions below.

### `frames.csv`: one row per frame

| Column | Meaning |
|---|---|
| `frame` | Frame index (same index as `render.csv`). |
| `t` | `Time.realtimeSinceStartupAsDouble`, seconds. |
| `dt_ms` | `Time.unscaledDeltaTime`, ms. |
| `scenario_t` | Scenario clock, seconds; negative before the shared start. |
| `gc_alloc_b` | Profiler "GC Allocated In Frame", bytes. Empty if the recorder is not valid. |
| `gc_count` | Cumulative `GC.CollectionCount(0)`. A step between rows is a gen0 collection in that frame. |
| `main_ms` | Profiler "Main Thread" frame time, ms. Empty if the counter is unavailable in the player. |
| `used_mb` | Profiler "Total Used Memory", MiB. Empty if the recorder is not valid. |

The last four columns are appended; older runs have only the first four and stay valid. The row is built by a runner-owned `FrameCsv` formatter and written through `BackgroundFileWriter`. The formatter reuses one `StringBuilder` and one numeric buffer; each row creates only the final string passed to the writer (at most `row length * 2 + 64` bytes, including string overhead), with no temporary numeric strings.

## Coverage hooks (T14)

All test-only (`NDC.TestLab`), all inert unless a plan lists the action. Field names are exact.

### C1: predictor tick rate

- `samples.ndjson`: the `pred` object gains `tick_hz`, which is `LocalMovePredictor.TickRateHz`. That is the rate the predictor steps at, as read at that sample.
- `summary.json`: `prediction.tick_hz`, read at the end of the run.

### C2: stall (`{"kind":"stall","t0":T,"ms":N}`)

- **When it fires:** once, at the first frame with scenario `t >= t0`, inside the runner's `Update`.
- **What it does:** blocks the main thread with `Thread.Sleep(N)`.
- **Event:** `events.ndjson` gets `stall` with:
  - `ms`: the requested duration.
  - `start`, `end`: seconds on the realtime axis.
  - `start_us`, `end_us`: `LabClock` microseconds.
  - `actual_ms`: the measured duration.
- **Summary:** the count is in `summary.json` `actions.stalls`.
- **Fields:** `t1` is ignored.

### C3: entity lifecycle (`events.ndjson`)

- **`entity_added`:** `id`, `type`, `tick` (the snapshot tick it first appeared in), `x`, `y` (that snapshot's wire position), `rx`, `ry` (wire-space position at its first rendered frame) and `frame`.
  - **When:** it is written at the first rendered frame, not at arrival.
  - **Never rendered:** an entity removed before it was ever drawn still gets one, right before its `entity_removed`. In that case `rx`, `ry` and `frame` are null.
- **`entity_removed`:** `id`, `type`, `tick`, `added_tick`, `rendered` (bool) and `reason`.
  - `removed`: the id was in the snapshot's removed list.
  - `keyframe`: a live id was absent from a full snapshot.
- **`entities_reset`:** `count`. Written when the client leaves `InWorld` (reconnect or leave). It forgets the session's ids without one event per entity.
- **Not covered:** a live entity that was never rendered by the end of the run has no `entity_added`.
- **Summary:** `summary.json` `entities`: `added`, `removed`, `live`.
- **Cost:** memory holds one entry per live entity. A keyframe costs one pass over its entities.

### C4: per-sample render tick

Each `samples.ndjson` row gains two fields:
- `render_tick`: the clock the rendered positions in that row were drawn at. It is the same value and the same rule as `render.csv`.
- `render_clock`: `binder`, `ecs` or null.

Compare two clients at the same server tick with `render_tick`, not `world_tick`. `world_tick` is the newest snapshot received.

### C5: negative-path casts

- **`{"kind":"cast_at_point","t0":..,"t1":..,"interval_s":..,"x":X,"y":Y}`:**
  - Plans a cast aimed at wire-space (X, Y).
  - No range check: an out-of-range point is the point.
- **`{"kind":"cast_spam","t0":..,"t1":..,"interval_ms":M,"range":R}`:**
  - Plans a cast every M ms (floor 1 ms, at most one per frame).
  - It aims at the nearest enemy within R, else casts forward.
- **Both** go through the real path: `ScriptedInputSource` latches the press, and `DotsWorldBridge` consumes it and sends it with the next input (`TryAddProjectileCast`).
- **Logging in `inputs.ndjson`:**
  - Every planned cast: `kind: "cast"` with `action` (`cast_at_point` / `cast_spam`), `target` and `aim`.
  - Every press the game actually consumed: `kind: "cast_read"`.
- **Rate limit:** presses planned faster than the bridge reads them merge into one. Sends happen at the input send rate. So `casts_planned >= casts_read >= casts sent`. `summary.json` `input.casts_read` is the middle number.
- **Server side:** rejections are counted by the server (S2), not here.

### C6: leave and reconnect

- **`{"kind":"quit","t0":T}`: leave.**
  - **Sequence:** at T it writes `quit_requested`, calls `NetworkClient.Disconnect()` (the player's own way out: a polite leave, `ReconnectPolicy` never fires), then writes `disconnected`.
  - **Finishing:** it finishes the run with outcome `left`. That writes `summary.json` and `status.json` (`phase: "left"`), then quits the process if `quit_on_done`.
  - **Not a process kill.**
  - **`user_id` survives the leave:** `NetworkClient.UserId` is empty once `Disconnect()` releases the session, so `summary.json` and `status.json` report the id the client joined with (`UserIdLatch`: the live id while there is one, else the last non-empty id seen). Before this fix a leaver's summary had `user_id: ""`.
- **`{"kind":"reconnect","t0":T}`: drop the link.**
  - **Mechanism:** at T, `FrameReadTap.DropLink()` closes the current gameplay KCP transport and fails its pending read with a `TransportException`.
  - **What netcode does:** it sees a `TransportError` close, and `ReconnectPolicy` answers with its own automatic reconnect: back through the gateway with a fresh token, and `DotsWorldBridge.OnReconnected`.
  - **No production change:** the production recovery path runs unchanged, with no change to production code.
  - **Events:** `pre_drop_state` (see "Rejoin events"), `reconnect_requested` (`dropped`, `tap`, `state`, `generation`), then netcode's `reconnect_attempt` (`attempt`), `reconnected` (`generation`, `tapped_sessions`) or `reconnect_failed` (`error`), and `rejoin_state` at the first snapshot after the rejoin.
  - **Requires** the tap on the current session (`delivery.tap` = `installed`). Otherwise `dropped` is false and nothing happens.
  - **Summary:** `summary.json` `actions`: `reconnects_requested`, `reconnect_events`, `tapped_sessions`.
- **Not done: a manual disconnect-then-`ConnectAsync`.** `DotsWorldBridge` resets its view, binder and predictor only on `NetworkClient.Reconnected`, which an explicit `ConnectAsync` does not raise. A manual rejoin would exercise a path the game never takes, and making it safe would need a production change.

## Predictor call trace (netcode >= 8986908; branch `fix/interpolation/autonomous-playtest`)

**Turning it on.** Set `"predictor_trace": true` in the plan (`TestLabPlan.predictor_trace`, default `false`). With the flag off, the runner creates no recorder and writes no file.

**Output.** The trace goes to **`trace.ndjson`** in the client's `-testlab-out` directory, next to `events.ndjson`. It is written by a `BackgroundFileWriter` (64 x 64K-char pool), so the main thread never touches the disk.

**What it records.** Netcode's opt-in call trace of `LocalMovePredictor` and `PredictionClockSteering`, which is what `PredictorTraceReplayer` needs to replay the live session headlessly.
- **Predictor sink:** attached when the runner first resolves the predictor from the root scope, which is before the join.
- **Steering sink:** attached as soon as `DotsPredictionBootstrap.TryGetClockSteering` finds the steering. The lookup runs every frame and on every snapshot until it succeeds. A snapshot is received in the KCP pump before the Simulation group runs the steering's `OnSnapshot`, so attaching there still catches it.
- **Late attach:** both attach times are logged as `events.ndjson` `trace_attached` with `snapshots_before`, so an attach after the first snapshot is visible.

**Line kinds.** There is one JSON object per line. A consumer tells them apart by the first key.

| First key | Line | Fields |
|---|---|---|
| `"kind":"header"` | **line 1**, always: nothing (no frame, event or session line) is written before it, and refused lines are counted in the recorder's `DroppedBeforeHeader` | `schema` (`rpg.testlab.predictor-trace.v1`), `map` (plan map id), `settings_read`, `tick_rate`, `speed`, `bounds` `[minX,minY,maxX,maxY]`, `tick_rate_is_fallback` (the predictor's **construction** `PredictionSettings`, read from its private field: the client registers it with `GameConstants.DefaultTickRate` = 15; the server's 60 arrives later as a traced `UseServerTickRate` call (`c` 2) and in the `session` line's `predictor_tick_rate`), `motor_3d` (at attach time, before the join) |
| `"kind":"session"` | one per join (`in_world`) | `map`, `protocol` (server protocol version), `server_tick_rate`, `motor_3d` (the live client uses the 3D CharacterMotor), `predictor_tick_rate` |
| `"frame"` | one per frame, **before** that frame's predictor calls | `frame` (same index as `frames.csv`), `t` (realtime s), `udt` (`Time.unscaledDeltaTime`), `dt` (`Time.deltaTime`, what the DOTS world advances by) |
| `"c"` | one per traced call | netcode's `PredictorTraceEvent.AppendJson` form (`c`, `a`, `b`, `c2`, `x`..`v`, `f`, `t`); parse with `PredictorTraceEvent.TryParseJson` |

**Replay recipe.**
1. Build `new LocalMovePredictor(new PredictionSettings(tick_rate, speed, new MapBounds(bounds...)))` from the header.
2. Create `new PredictorTraceReplayer(predictor) { Geometry = <the map's geometry for header.map> }`.
3. `Apply` every `"c"` line in order. The `"frame"` lines give the frame boundaries and timing.

**Summary.** `summary.json` `trace` reports `enabled`, `file`, `events`, `frames`, `predictor_attached`, `steering_attached` and `steering_attached_after_snapshots`.

**Cost.** One line per traced call and per frame. Netcode's number formatting allocates a constant amount per event; `PredictorTraceRecorderTests` asserts that per-frame allocations do not grow over 20k frames. The trace is for test players only.

## Session close diagnostics (branch `fix/interpolation/autonomous-playtest`)

**Event.** Every end of a gameplay session (`NetworkClient.SessionClosed`) writes an `events.ndjson` `session_closed` event. It is raised before any reconnect replaces the transport, so its fields describe the session that closed:

| Field | Meaning |
|---|---|
| `cause` | The `DisconnectCause` (`TransportError`, `HeartbeatTimeout`, `PeerClosed`, ...). |
| `reason` | The close reason. |
| `exception` | The exception message, if any. |
| `kcp.failure_reason` | `KcpTransport.FailureReason`. For example, the dead-link stream failure, or the silence detection of netcode >= 4520ccf. |
| `kcp.rto_ms` | The retransmission timeout at the close. |
| `kcp.awake_silent_ms`, `kcp.silence_failures` | The netcode >= 4520ccf silence counters. |
| `kcp.pending_send_segments` | Segments still waiting to be sent. |
| `kcp.session`, `kcp.present`, `kcp.datagrams_received` | Presence and receive counters. |

`KcpDiagnostics` reads them from `KcpTransport` and its internal `KcpClientSession` by reflection. A member a netcode version lacks is `null`, never 0.

**Summary.** `summary.json` gets:
- `session_closes`: the count;
- `last_session_close`: the same object as the event;
- `kcp`: the same fields for the session alive at the end of the run, plus the receive counters.

## Rejoin events (`rejoin_state`, `pre_drop_state`)

Two `events.ndjson` events for the rejoin-churn measurement: what this client's own entity looked like just before a session ended, and what it looked like in the first snapshot of the next one. The own entity is the replicated entity whose id equals the client's user id. The state tracking and the JSON text live in `RejoinStateTracker` (`NDC.TestLab`, pure, covered by `RejoinStateTrackerTests`); the runner only wires it. `in_world` (`user_id`), `reconnect_attempt`, `reconnected`, `reconnect_failed` and `session_closed` are unchanged.

### `rejoin_state`

Written **once** at the first snapshot received after every transition into `InWorld`: the first join and every reconnect. Fields, in this order:

| Field | Meaning |
|---|---|
| `unix_ms` | Wall time at the write, `DateTimeOffset.UtcNow` in milliseconds (an integer). |
| `user_id` | The client's user id (the latch value once the session is gone). |
| `entity_id` | The own entity's id, or the user id when the entity is absent. |
| `present` | True when the own entity is in this snapshot's entity list. |
| `keyframe` | The snapshot's `Full` flag. |
| `tick` | The snapshot's server tick. |
| `x`, `y`, `hp` | The own entity's values from the merged world after this snapshot, carrying forward unchanged fields in a field-level delta; `null` when `present` is false. |
| `generation` | `NetworkClient.Generation`: it grows by one per reconnect. |

A delta snapshot that omits an unchanged own entity gives `present: false`; read `keyframe` next to it.

### `pre_drop_state`

The last own state observed before a session ends. Fields, in this order: `unix_ms`, `user_id`, `entity_id`, `tick`, `x`, `y`, `hp`, `trigger`.

- **What is observed.** Every snapshot refreshes one observation, read from the **merged** world (`NetworkClient.World`) after the snapshot, so a delta that omits the unchanged own entity still counts. `unix_ms` is the wall time at which that snapshot was applied, **not** when the event is written; `tick` is that snapshot's server tick.
- **When it is written.** At most once per session, by whichever comes first:
  - `trigger: "reconnect_action"`: the `reconnect` plan action, during a synchronous close callback from `DropLink()`, or immediately after it returns true. A false return writes no event and leaves the session observing;
  - `trigger: "quit"`: the `quit` plan action, before `Disconnect()`;
  - `trigger: "session_lost"`: the client left `InWorld` (`net_state`) or `session_closed` was raised, and none of the above ran. This covers a link cut the client cannot see coming.
- **Firewall-cut caveat: `pre_drop_state` is retroactive for `session_lost`.** A testlab firewall cut gives the client no warning; the event is written when the client notices (heartbeat or KCP silence), seconds after the cut. Its `unix_ms` and `tick` say when the state was last seen, not when the event was written; the `t` and `st` columns of the line give the write time. `unix_ms` is therefore the moment to compare with, not the line's position.
- **No observation yet** (the session ended before a snapshot): the event is still written, with `tick: -1` and `null` for `unix_ms`, `x`, `y` and `hp`; `entity_id` is the user id.
- **Never written** for a state change while the client is still connecting (`Assigning`, `Joining`, ...): a session starts at `InWorld`. A runner attached after the join starts the session at attach time.
- **Per session.** The next transition into `InWorld` starts a new session with a clean observation, so the next `pre_drop_state` never reports a previous session's state. Snapshots that arrive between a session's end and the next `InWorld` are ignored.

## Presentation mode and the GameObject path (G11)

The runner records the same files whether the world is drawn by the DOTS path (`DotsWorldBridge`, ECS views; `MultiplayerCombatTest.unity`) or by the Netcode GameObject path (`Cuvara.Netcode.GameObjects.NetworkWorldPresenter`; `GameObjectTestLab.unity`). Only where the rendered positions and the render clock are read from differs. Input (`ScriptedInputSource` through `GameplayInputRouter`), plan actions (moves, `jump`, `cast_*`, `stall`, `reconnect` through `FrameReadTap`, `quit`) and every other output are the same in both modes.

**Detection.** `presentation` is `gameobject` when the scene has a `NetworkWorldPresenter`, else `dots` (`PresentationMode`, pure).
- Looked up when the runner starts (`AfterSceneLoad`, so a scene component is already there), then once a second until the scenario starts. A DOTS run therefore does no scene search inside the measured window.
- A presenter found after the start writes one `presentation` event (`mode`, `from`). Once `gameobject`, the mode never changes back.
- Written in the `configured` event (`presentation`) and in `summary.json` (`presentation`).
- `NDC.TestLab` does not reference the scene's own assembly (`NDC.TestLab.GameObjects`). It finds the package types through the scene and VContainer (`GameObjectPresentationProbe`): the presenter with `FindAnyObjectByType`, and `NetworkEntityRegistry` and `GameObjectTransformSink` from whichever `LifetimeScope` resolves them (the scene scope that called `RegisterGameObjectWorld`).

**Rendered positions, `gameobject` mode.** Each entity of the merged world (`NetworkClient.World.EntityMap`) that has a live `NetworkEntity` view in the registry, at that view's `transform.position` mapped back to wire space:

```
wire (x, y, z) = Unity (position.x, position.z, position.y - PivotHeight)
```

`PivotHeight` is the resolved `GameObjectTransformSink.PivotHeight` (default `GameObjectEntityView.PivotHeight`, 1). It is the exact inverse of the sink's write, `Unity (x, z + PivotHeight, y)`. An entity with no view yet, or no longer in the merged world, writes no row. In `dots` mode the rows still come from the ECS `LocalTransform` of every view entity, with pivot 0: `EntityElevationSystem` writes the wire height into `Position.y` as it is.

**Render clock, `gameobject` mode.** `render_clock` and `render.csv` `clock_source` are `binder`, read from the presenter's binder (`NetworkWorldPresenter.Core.Binder`: `RenderTick`, `LastServerTick`). It has **no** frame of latency: `NetworkWorldPresenter.Update` ticks the binder and the sink writes every transform synchronously in that call, so the clock the runner reads in `LateUpdate` is the clock of the positions drawn in the same frame. (In `dots` mode the value is still the one captured in the previous frame, see `render.csv` above.) `summary.json` `render_clock_unavailable` names the GameObject reason in this mode (`NetworkWorldPresenter not found in scene`, `NetworkWorldPresenter not initialised (no Core)`). With `predictor_trace`, the steering trace attaches to the binder's `ClockSteering`.

### `samples.ndjson` entity rows (both modes)

Each entry of a sample's `ents` array is one rendered entity (`SampleRow`, pure):

| Entries | When | Row |
|---|---|---|
| 9 | this client has received the entity | `[id, type, local, rx, ry, x, y, rz, z]` |
| 5 | drawn, but not in the merged world | `[id, type, local, rx, ry]` |

- `local` is `1` for the local player, else `0`.
- `rx, ry, rz`: the rendered position in wire space. `x, y, z`: the newest position this client merged.
- Non-finite numbers are `null`.
- **Backward compatible.** Before G11 a received row had 7 entries, `[id, type, local, rx, ry, x, y]`. Indexes 0 to 6 are unchanged, and `rz, z` are only appended. rpg-factory `testlab/lab/analyze.py` reads indexes 0 to 6 only and tests `len(row) >= 7`, so it reads both lengths alike.

### `game_event` (`events.ndjson`, both modes)

One line per game event of every snapshot this client received (`NetworkClient.SnapshotReceived`, `ResolvedSnapshot.Events`), written in arrival order right after the snapshot's `snapshots.ndjson` line (`GameEventLine`, pure):

```
{"t":…,"st":…,"event":"game_event","tick":1234,"type":"Damage","source":"<id>","target":"<id>","amount":17}
```

| Field | Meaning |
|---|---|
| `tick` | The snapshot's server tick. |
| `type` | The `GameEventType` name: `Damage`, `Heal`, `Death`, `AbilityCast`, `XpGain`, `LevelUp`, `StatusApplied`, `StatusRemoved`, `ProjectileHit` (an unknown value is its number). |
| `source`, `target` | Entity id, or `null` when the event has none or this client could not resolve it. |
| `amount` | A number for `Damage`, `Heal`, `XpGain`, `LevelUp` and `StatusApplied` (stack count); `null` for every other kind. |

Events are edge-triggered and never re-sent, so a snapshot this client missed is an event it never logs. A client that is not the subject of an `XpGain` or `LevelUp` never receives it.

**Tests.** `GameObjectPresentationTests` (`Assets/Tests/Editor/TestLab/`) cover the mode detection, the Unity-to-wire mapping (including that it inverts the sink's write), the 5- and 9-entry rows with their old indexes, and the exact `game_event` text.

## Output files are written off the main thread

Every streamed output goes through `BackgroundFileWriter`: `events.ndjson`, `inputs.ndjson`, `snapshots.ndjson`, `samples.ndjson`, `frames.csv`, `delivery.csv` and `render.csv`. The main thread only copies characters into a pooled buffer. A dedicated thread per file encodes the bytes and writes them to disk. File contents and line endings are unchanged (UTF-8 without BOM, `Environment.NewLine`).

- **Why it changed:** in soak `20261023T015749Z-S09-4zym`, 11 of the 18 frames over 100 ms came right after a sample frame. About 1 was expected by chance. Two of them were the single-process stalls that the snapshot check blamed on the client.
  - **The mechanism:** a `samples.ndjson` line is about 16 KB, four times `StreamWriter`'s buffer. So every sample (20 Hz) was a synchronous `WriteFile` on the main thread, and any disk hiccup became a frame stall.
  - **Normal cost:** a sample frame also cost about 1.1 ms more than other frames (4.2 vs 3.0 ms mean).
- **Bounded memory:** the buffer pool is fixed. `samples.ndjson` gets 64 buffers of 64K chars (about 25 s of samples). Every other file gets 8 buffers of 32K chars. Writing allocates nothing.
- **Disk slower than the pool:** the main thread waits rather than dropping data. The wait is reported in `summary.json` `writers.backpressure_ms`, so a run that its own instrumentation slowed says so. `0` means the instrumentation never blocked a frame on the disk.
- **Flushing:** `Flush()` (once a second) hands the buffer to the writer thread and does not wait. The end of the run waits until every file is written and closed.
- **A failed write fails the run (R6-1).** If a write, flush or close throws (for example, a full disk), the writer keeps draining so the game never waits, counts what it discarded, and exposes the first exception.
  - **Detection:** the runner checks every writer once a second and again after the files close.
  - **Result:** the run fails with `outcome` `error`, the `error` names the file (`output samples.ndjson failed: IOException: ...`), the player exits with code 3, and `summary.json` `writers` reports `failed`, `failure` and `dropped_chars`.
  - **Order:** `summary.json` and `status.json` are now written after the streamed files are closed, so a failure while closing is reported too.
- **Tests:** `BackgroundFileWriterTests` covers four cases:
  - output byte-identical to the old `StreamWriter`;
  - a 100 ms-per-write disk does not block 40 sample-sized lines (under 150 ms total, 0 backpressure, with the slow drain as the control);
  - backpressure is counted and nothing is dropped;
  - writing allocates nothing (with a positive control).

## Frame statistics: fixed cost

`FrameStats` (overlay and `summary.json` `frames`) holds a fixed amount of memory and does a fixed amount of work per frame and per second, whatever the run length:

- **Whole-run percentiles** (`p50_ms`, `p95_ms`, `p99_ms`):
  - **Method:** nearest rank over 0.1 ms buckets up to 1000 ms, plus one overflow bucket. Each bucket reports its largest sample.
  - **Precision:** the reported value is a real frame time. It is never below the exact percentile and at most 0.1 ms above it. In the overflow bucket (frames of 1 s or more) it is the largest such frame.
  - **Summary:** `summary.json` `frames.percentile_bucket_ms` states the resolution.
  - **What did not change:** `mean_ms`, `max_ms`, `count` and `long_frames` stay exact.
  - **Before T14:** the percentiles were exact, from a list of every frame, sorted on demand.
- **Overlay p95:** exact over the last 600 frames (`FrameStats.WindowFrames`), recomputed once a second by an in-place selection in a preallocated buffer. It allocates nothing.
- **Why it changed:** the old code sorted every frame of the run once a second. That was a main-thread stall that grew to about 200 ms per second over a one-hour soak (testlab soak `20261022T112220Z-S09-eeoa`), and it contaminated the frame times it reported.
- **Tests:** `TestLabHooksTests` feeds 10^6 frames and asserts that retained memory is unchanged and that `Add`, `RecentPercentile` and `Percentile` allocate 0 bytes (with a control proving the allocation probe works).
- **Jump detector:** `RenderJumpDetector` keeps only the previous and current frame's positions. Before T14 it kept every id the run had ever seen.

## Test scene

`Assets/Scenes/Tests/MultiplayerCombatTest.unity` is generated by `TestLab.Editor.TestLabSceneBuilder.Build`:
- It is a copy of `MainScene`, plus a script-free `TestLabArena`.
- The arena has a 5-unit grid and `ServerCollisionBoxes[<map>]`, a mirror of a map file's boxes, shown only when that map runs.

`TestLabSceneBuilder.Validate` checks that the scene opens, has no missing scripts, and still has `MainSceneScope` and `DotsWorldBridge`. The scene is not in `EditorBuildSettings`; builds reach it through `-bootScene`. Regenerate it after any MainScene change (`Tools > TestLab > Rebuild MultiplayerCombatTest scene`, or `testlab.py build-client`).

## Screen capture (-testlab-open-screens, open_screen)

Shows a new screen in a rendered player: the runner opens a registered screen, takes a screenshot, and closes it again. Use it to give a screen task a picture of the screen without driving the UI by hand.

- **Compiled only under `CUVARA_TESTLAB`.** It lives in `NDC.TestLab` (`ScreenCaptureArgs`, `ScreenCaptureSequence`, `NavigatorScreenCaptureHost`), so a normal build has none of it.
- **Opt-in.** Without the argument and without an `open_screen` action, no sequence exists and the per-frame step returns at once. S01 behaves as before. The `[DOTSNet]` log lines are not touched.
- **Command-line arguments** (next to `-testlab-plan`):
  - `-testlab-open-screens <key[=model],key[=model],...>`: screen asset keys, in order. Entries are trimmed. Empty entries and repeated entries are dropped. See "Screen model" below for `=model`.
  - `-testlab-open-screens-phase in_world|pre_auth`: when the list starts. Case-insensitive.
    - `in_world` (default): after `NetworkClient.State` first reaches `InWorld`.
    - `pre_auth`: as soon as `MainSceneScope` and its `IScreenNavigator` resolve, before authentication ends. Use it for screens shown before login.
  - An unknown phase with keys present disables the feature and logs `[TestLab] screen capture disabled: ...`. The run continues. No timing is guessed.
- **Plan action:** `{"kind": "open_screen", "t0": <s>, "screen": "<key>", "model": "<string, optional>"}`.
  - One-shot. It fires once when the scenario clock reaches `t0` and queues the key.
  - An empty `screen` is a plan error (`action 'open_screen' needs a non-empty 'screen' key`).
  - The key is the screen's registered asset key, for example `ShopView.AssetKey`.
- **Screen model.** A screen that takes a model gets none by default. Its view model then reads a null model and may fail on it (the Shop screen throws `id must not be empty`, because `ShopViewModel` needs a vendor id). Give the model with the key:
  - Command line: `Shop=<vendorId>`. The text is split at the first `=`, so the model may contain `=`. Spaces around the key and the model are trimmed. The model cannot contain a comma, the list separator.
  - Plan action: the `model` field. An empty `model` means none.
  - The screen is then pushed with `IScreenNavigator.PushAsync<TScreen, string>(model)`. That needs a screen that implements `IUIToolkitScreen<string>`.
  - A model for a screen that takes another model type, or none, is a `screen_error` that names the type. It is not guessed or converted.
  - An empty model (`Shop=`) or an empty key (`=x`) is a `screen_error`. The screen is not opened without its model.
  - The model is an id, so the screenshot label stays `screen-<key>`. The model is not in the file name.
  - The same key with two models (`Shop=a,Shop=b`) is two captures. The frame number in the file name keeps them apart.
- **Frame sequencing**, one screen at a time (`ScreenCaptureSequence.Step`, once per frame):
  1. Push the screen through `IScreenNavigator` (with its string model when one is given).
  2. When the push completes, write the `screen_open` event and hold at least one whole frame, so the screen has rendered.
  3. Capture through the existing `TestLabRunner.Screenshot`.
  4. Pop on a later frame than the capture. `ScreenCapture.CaptureScreenshot` writes at the end of its frame, so a pop in that frame would remove the screen first.
  5. When the pop completes, write the `screen_close` event. Then start the next key.
- **Output.** Screenshots go to `<out>/shots/c<client_index>-<frame:D6>-screen-<key>.png`. Characters in the key other than letters, digits, `-`, `_` and `.` become `_`.
  - `events.ndjson`: `screen_capture_configured` (`keys`, `phase`, command-line use only), `screen_open`, `screenshot` (`file`, `label`), `screen_close`, `screen_error`.
- **Errors never fail the run.** An unknown key (the message lists the registered keys), an unresolved navigator, or a failed push, capture or pop writes `screen_error` (`key`, `error`) and a `[TestLab]` warning. The key is skipped. After a failed capture the screen is still closed, so it does not cover later shots.
- **Example** (Shop screen, key `Shop`, vendor id `<vendorId>`):

```
<player>.exe -testlab-plan plan.json -testlab-out out -testlab-open-screens Shop=<vendorId>
```

  Result: `out/shots/c0-<frame>-screen-Shop.png`. The default phase is `in_world`, and Shop needs it: `ShopService` sends a gameplay command, so it needs a session. Use `-testlab-open-screens-phase pre_auth` only for a screen that needs no session, for example a login or menu screen with no model.
- **Tests:** EditMode tests cover argument parsing, the `key=model` entries, the model-type check and the sequencing with a fake host (`Assets/Tests/Editor/TestLab/`).

## Build

```
Unity -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod PlayerBuilder.Build \
  -buildOutput <dir> -bootScene Assets/Scenes/Tests/MultiplayerCombatTest.unity -extraDefines CUVARA_TESTLAB
```

`-extraDefines` applies to this build only (`BuildPlayerOptions.extraScriptingDefines`); nothing is written to ProjectSettings.
