# Measurements

Records of measured client numbers. Each record is written **before** its runs: claim, object, expected
values with their derivation, control arm, validity rules and planned run ids come first, and every
measured cell reads `NOT_RUN` until a run exists. A number is never quoted from a record before it has a run id.

## Index

| Record | Subject | Status |
|---|---|---|
| [G14-ENTITY-CAP.md](G14-ENTITY-CAP.md) | Frame time against entity count, GameObject path against DOTS path, PC and Android | PC measured 2026-12-31, Android `NOT_RUN` (phone not attached) |

## Layout

```
docs/measurements/
  README.md              this index
  <ID>-<TOPIC>.md        one record per measurement
  <id>/runs/<run id>/    per-run evidence: report.json, player-excerpt.txt, run.md
```

`<run id>` has the form `<id>-<platform>-<arm>-<yyyymmdd>-<n>`, for example
`g14-pc-gameobject-20270101-1`.

## Rules

- Expected values are written before the run and are not edited afterwards. A miss is reported as a miss.
- A run is VALID, DEGRADED or INVALID with a named reason. INVALID runs stay in the run folder and are
  excluded from aggregates.
- Every table row that quotes a number names the run ids behind it.
- No local absolute path and no user folder name in these files. Use `<project>` or a placeholder.
- Raw recorder output (`BenchmarkRecorder` JSON) is kept unchanged; see `docs/DEVICE-BENCHMARK.md` for how to
  read it.
