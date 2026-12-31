# Testlab run 20261231T185006Z-G11-sqmd

**Outcome: INCONCLUSIVE** (exit 2) - scenario `G11` v1: GameObject path proof: two clients see each other move, jump, fight and reconnect

Server runtime: docker (scratch container on the stack host, reached over SSH; its clock is the stack host's, the players' clock is this PC's).

Analysis of run `20261231T185006Z-G11-sqmd` at 20261231T185305Z by factory `5af409f27b`; provenance **INCONCLUSIVE**.

## Build and environment

| Item | Value |
|---|---|
| server runtime | docker |
| server | `HEAD` @ `d563e9cc90` - <stack home>/rpg-mmo-server-s01 |
| client | `` @ `` - <workspace>\.wt-client-testlab |
| factory | `` @ `5af409f27b` - <workspace>\rpg-factory |
| player | <workspace>\IndieRPGMMOAdventure\Builds\G11GameObjectTestLab\StandaloneWindows64\IndieRPGMMOAdventure.exe (NDC.TestLab.dll f2970a6b977b5a39) |
| player built from | `unknown` in None at None defines None |
| stack | scratch deploy copy refreshed (no shared .env): backend/.testlab-deploy, .env from .env.example |
| stack | stack.sh --scratch up --no-build exit=0 in 12.5s (settings changed) |
| stack host | external: the server stack ran on the stack host over SSH; the players, the host guard and the host load are this PC's (run.json `attribution`) |
| probe | `{"entities": 135, "entities_failed": 0, "status": 68, "status_failed": 0, "stats": 8}` |

## Assertions

| # | Assertion | Status | Measured | Threshold | Source / sampling |
|---|---|---|---|---|---|
| 1 | `in_world` both clients reached IN WORLD | **PASS** | 2 | 2 | client events.ndjson 'in_world' / net_state InWorld (NetworkClientState.InWorld) (per client) |
| 2 | `identities` two distinct Nakama users | **PASS** | 2 | 2 | client summary.json user_id (Nakama) (per client) |
| 3 | `one_server` both clients assigned the same game server | **PASS** | `["<stack host>:9300"]` | 1 address | player.log 'assigned to' (GatewayClient) (per client) |
| 4 | `players_online` server reports both clients online at the end (A came back, no duplicate) | **PASS** | 2 | 2 | gameserver /status players_online (1 Hz, 56 samples, last) |
| 5 | `completed` both clients ran the scenario to the end | **PASS** | 2 | 2 | client summary.json outcome (per client) |
| 6 | `logs_clean` no exception in any player log except the planned link drop | **PASS** | 0 | 0 | player.log (whole log) |
| 7 | `kcp` at most A's dropped session (and its superseded twin) closed | **PASS** | `{"dropped": 0.0, "sessions_closed": 0.0, "sessions_rejected": 0.0}` | `{"dropped": null, "sessions_closed": 2, "rejected": 0}` | /metrics gameserver_kcp_* counters, delta scenario start -> scenario end (clients still in world) (2 scrapes) |
| 8 | `snapshot_order` received world ticks never go backwards or repeat within a session | **PASS** | `{"backward": 0, "duplicates": 0}` | `{"max_backward": 0, "max_duplicates": 0}` | client snapshots.ndjson (tick, main-thread t) and C2 delivery.csv (world_tick, applied_us); sessions from events.ndjson net_state InWorld (every received snapshot) |
| 9 | `provenance` run provenance (commits, image, player, scenario, evidence hashes) | **INCONCLUSIVE** | `{"run_id": "20261231T185006Z-G11-sqmd", "factory": "5af409f27be5fe23ca7bf7167ae76110e4f516b0", "server": "d563e9cc90493221b8ff9af04949234cd7782248", "server_image": "sha256:0e9c9fc40d091899b43a8facc2bd072765825a479b9940dfe9ebf30a77e5f882", "server_image_revision": "d563e9cc90493221b8ff9af04949234cd7` | complete and matching the run directory | run.json provenance vs the files in the run directory (whole run) |
| 10 | `host_quiet` host-wide stalls (environment) | **INFO** | `{"host_stalls": 0, "host_stalls_info_30ms": 0, "single_process_freezes_1s": 0, "clients_with_frames": 2, "load_start": {"cpu_load_pct": 11.0, "free_mem_mb": 14146}, "load_end": {"cpu_load_pct": 4.0, "free_mem_mb": 18572}}` | - | client frames.csv, frames >= 250 ms ending within 250 ms in >= 2 processes (graded count); INFO tiers: >= 30 ms within 50 ms in >= 2 processes, single-process >= 1 s (every frame) |
| 11 | `host_guard` host guard (AnyDesk session, foreign load, guard blind, clock-rate step) | **INFO** | `{"fired": [], "samples": 31, "samples_in_window": 23, "anydesk_cpu_pct": {"mean": 0.0, "max": 0.0}, "g3": {"threshold_pct": 0.5, "baseline": null, "label": "policy, unvalidated"}, "host_cpu_pct": {"mean": 35.36, "max": 53.01}, "guard_own_cpu_pct": {"mean": 0.0646, "max": 0.2802}, "new_processes_per_` | no guard fires inside the window | host/guard.ndjson + host/anydesk-events.ndjson and server/status.ndjson current_tick / _mono (lab/hostguard.py) (23 samples in window) |

## Details

### provenance - INCONCLUSIVE

Rationale: evidence is only evidence for what it was recorded against; an analysis of a run whose provenance is missing or does not match cannot vouch for any commit

```json
{
  "problems": [
    "provenance.client.sha missing (the client commit the player was built from)",
    "provenance.netcode: unknown whether the player embedded Netcode (no testlab-build.json)"
  ]
}
```

Artifacts: `<workspace>\.testlab-runs\runs\20261231T185006Z-G11-sqmd\run.json`

### host_quiet - INFO

Rationale: a stall shared by separate processes is the host, not the game; checks it explains are INCONCLUSIVE, and the run should be repeated on a quiet host

```json
{
  "stalls": [],
  "info_stalls_30ms": {
    "rule": ">= 30 ms frames ending within 50 ms in >= 2 client processes; INFO",
    "largest": []
  },
  "single_process_freezes": {
    "rule": "one client frame >= 1000 ms outside a graded host-wide stall; INFO, never PRODUCT",
    "events": []
  }
}
```

### host_guard - INFO

Rationale: a contaminated window cannot show that the game, not the host, caused or avoided a freeze; policy limits in testlab/docs/THRESHOLDS.md

```json
{
  "fired": [],
  "window_utc": [
    "2026-12-31T18:51:03.522Z",
    "2026-12-31T18:52:59.522Z"
  ],
  "stats": {
    "samples": 31,
    "samples_in_window": 23,
    "anydesk_cpu_pct": {
      "mean": 0.0,
      "max": 0.0
    },
    "g3": {
      "threshold_pct": 0.5,
      "baseline": null,
      "label": "policy, unvalidated"
    },
    "host_cpu_pct": {
      "mean": 35.36,
      "max": 53.01
    },
    "guard_own_cpu_pct": {
      "mean": 0.0646,
      "max": 0.2802
    },
    "new_processes_per_interval_max": 2
  },
  "guard_not_applicable": [],
  "clock_rate": {
    "source": "server/status.ndjson current_tick / harness _mono",
    "valid_intervals": 55,
    "excluded_intervals": 0,
    "median_ticks_per_harness_s": 59.972,
    "max_window_deviation_pct": 0.87,
    "rate_deviation_limit_pct": 5.0,
    "sustained_limit_s": 2.0,
    "achieved_tick_min_ratio": 0.98,
    "stall_exclusion_pad_s": 3.0,
    "stall_deviation_pct": 35.0
  },
  "guard_cost": {
    "schema": "rpg.testlab.hostguard.v1",
    "interval_s": 5.0,
    "samples": 31,
    "events": 74,
    "no_anydesk": null,
    "errors": [],
    "paths": {
      "ad_trace": "<user home>\\AppData\\Roaming\\AnyDesk\\ad.trace",
      "connection_trace": "<user home>\\AppData\\Roaming\\AnyDesk\\connection_trace.txt"
    },
    "baseline_pids": [],
    "sampler_cpu_pct_of_host": {
      "mean": 0.0646,
      "max": 0.2802
    },
    "python_threads_cpu_pct_of_host": 0.004,
    "note": "the sampler's CPU is its own process; the WMI provider that answers the AnyDesk command-line query runs in a system process and is not included",
    "ad_trace_excerpt": {
      "written": true,
      "lines": 0,
      "since": "2026-12-31T17:50:25.749Z",
      "source": "ad.trace"
    }
  },
  "preflight_failed": null,
  "preflight_not_applicable": null,
  "anydesk_outgoing_sessions": {
    "sessions": [
      {
        "start": "2026-12-31T14:01:51.521Z",
        "start_epoch": 1798725711.521,
        "pid": 22548,
        "end_reason": "session_count",
        "end": "2026-12-31T14:16:51.841Z",
        "end_epoch": 1798726611.841,
        "duration_s": 900.3,
        "overlap_with_window_s": 0.0
      },
      {
        "start": "2026-12-31T14:21:58.310Z",
        "start_epoch": 1798726918.31,
        "pid": 22548,
        "end_reason": "session_count",
        "end": "2026-12-31T14:36:58.656Z",
        "end_epoch": 1798727818.656,
        "duration_s": 900.3,
        "overlap_with_window_s": 0.0
      },
      {
        "start": "2026-12-31T14:42:01.121Z",
        "start_epoch": 1798728121.121,
        "pid": 22548,
        "end_reason": "session_count",
        "end": "2026-12-31T14:57:01.617Z",
        "end_epoch": 1798729021.617,
        "duration_s": 900.5,
        "overlap_with_window_s": 0.0
      },
      {
        "start": "2026-12-31T14:59:36.590Z",
        "start_epoch": 1798729176.59,
        "pid": 22548,
        "end_reason": "session_count",
        "end": "2026-12-31T15:14:36.956Z",
        "end_epoch": 1798730076.956,
        "duration_s": 900.4,
        "overlap_with_window_s": 0.0
      },
      {
        "start": "2026-12-31T15:17:38.121Z",
        "start_epoch": 1798730258.121,
        "pid": 22548,
        "end_reason": "session_count",
        "end": "2026-12-31T15:32:38.446Z",
        "end_epoch": 1798731158.446,
        "duration_s": 900.3,
        "overlap_with_window_s": 0.0
      },
      {
        "start": "2026-12-31T15:40:54.259Z",
        "start_epoch": 1798731654.259,
        "pid": 22548,
        "end_reason": "session_count",
        "end": "2026-12-31T15:48:54.330Z",
        "end_epoch": 1798732134.33,
        "duration_s": 480.1,
        "overlap_with_window_s": 0.0
      }
    ],
    "count_events": 13,
    "active_s_in_window": 0.0,
    "active_fraction_of_window": 0.0,
    "source": "host/ad-trace-excerpt.txt + host/anydesk-events.ndjson"
  }
}
```

## Clients

| # | user | outcome | frame p50/p95/p99 ms | snapshots | max gap ms | render jumps | predict snaps | screenshots |
|---|---|---|---|---|---|---|---|---|
| 0 | `726b1858-9675-425d-9910-d2e966584a9a` | completed | 1.0/1.5/1.8 | 1024 | 1002.0 | 0 (local 0) | 0 | 5 |
| 1 | `8c1606d1-c02e-44d0-abe6-b9d70b8a46e5` | completed | 0.9/1.5/1.8 | 1037 | 93.9 | 1 (local 0) | 0 | 6 |

## Frame budget

GC allocation per frame and stall frames (>= 250 ms) against gen0 collections, from the appended `frames.csv` columns.

| client | frames | GC alloc p50 / p95 / max (B) | gen0 collections | stall frames | stalls with a GC |
|---|---|---|---|---|---|
| 0 | 0 | - / - / - | 227 | 0 | 0 |
| 1 | 0 | - / - / - | 246 | 0 | 0 |

Raw evidence: `client-*/` (status, summary, events, inputs, snapshots, samples, frames.csv, shots/), `server/` (entities, status, container, metrics-start/end), `redis.json`, `run.json`, `orchestrator.log`.
