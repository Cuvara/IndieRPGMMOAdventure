PASS: client QA PASS at a0ba405; gate READY_FOR_PR; PR and CI results are on the pull request

# Run report - s41-gameobject-cap / client (integration)

Candidate SHA: a0ba4051bab89f0fa7d3e617449e03c21d6c97ce   (`git rev-parse HEAD` in the QA tree: a0ba4051bab89f0fa7d3e617449e03c21d6c97ce - equal)
QA agent: claude   Implementers: g14-cap-measure: claude
Tree: main checkout (no-worktree repo), branch test/measure/s41-gameobject-cap

Scope: origin/develop..HEAD is 4 commits (932896c harness, 008fb59 record before any run, 53c863e PC runs,
a0ba405 review fixes), 122 files. g12-docs-cap-audit (wave 2) is not in this tree.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| g14-cap-measure | measured table with run ids for PC (and Android or NOT_RUN with reason) | PASS | `docs/measurements/G14-ENTITY-CAP.md` "PC, `P95Ms` ms" table, counts 0-800 (runs `g14-pc-<arm>-20261231-4/-5/-6`) and 1600 (`-1x/-2x/-3x`). Recomputed independently from the 12 VALID `report.json` files: every median and bracket value matches the table to 3 decimals (e.g. gameobject 800: 1.103 [1.095, 1.103, 1.146]; dots 1600: 5.130 [5.169, 5.130, 5.085]); `Truncated` false in all 12. Android table: every cell `NOT_RUN (phone not attached)`, reason dated (`adb devices` empty 2026-12-31T21:57:37Z and 22:00:10Z) |
| g14-cap-measure | DOTS control arm on same counts | PASS | `dots` arm has the same counts 0/50/100/200/400/800/1600, same players' plan, interleaved runs; 18 run folders under `docs/measurements/g14/runs/` (9 per arm) |
| g14-cap-measure | no number quoted before it exists | PASS | `git log -- docs/measurements/G14-ENTITY-CAP.md`: 008fb59 (all cells `NOT_RUN`, expected values written) precedes 53c863e (runs). `git diff 008fb59 HEAD` on the record removes no expected-value row; only Status, a GPU sentence, the excerpt file name and the results cells change, each disclosed in dated Deviations. 1600 expected values were added in a deviation dated before the extension runs. Android numbers absent (NOT_RUN only) |

## Checks
`run-checks.py --repo client --paths <branch diff files>` (fast tier, RPG_FACTORY_WORKSPACE set to the workspace root), evidence `client-20270101T051644-17400-ccb13baf.json`:
| Tier | Check | State | Evidence |
|---|---|---|---|
| external | client.scripts/unity-test-runner | HUMAN_REQUIRED (run here, see below) | Unity 6000.6.7f1 batch `-runTests -testPlatform EditMode` at a0ba405, holding `unity-test.lock` (released): total 4323, passed 4322, failed 0, skipped 1; assembly `NDC.Tests.Editor.EntityCap` 56/56 |
| external | client.tests/unity-test-runner | HUMAN_REQUIRED (same run) | as above |
| external | client.scripts/ci-unity, client.tests/ci-unity | HUMAN_REQUIRED | covered by PR CI in integration step 4 |
| external | client.scripts/ci-uxml-drift | HUMAN_REQUIRED | diff touches no UXML; CI decides |

The fast tier has no local checks for these paths (Summary: HUMAN_REQUIRED 5).
- [g14-cap-measure] client CI green: pending, verified at step 4 (PR CI).
- [g14-cap-measure] measurement record: PASS - record has claim, criterion, expected values, control arm, planned run ids, validity rules, results, attribution, limitations, deviations; run folders hold `report.json`, `player-excerpt.txt`, `run.md` (and `cpu.csv` for leg 2 and extension).

## Regressions
- Full EditMode suite (all client test assemblies): 4323 total, 4322 passed, 0 failed, 1 skipped.

Failing at base: none
Fixed: none

## Edge and failure cases
- Degraded leg kept, not used: runs `-1` to `-3` are marked DEGRADED and excluded; repeat spread of the used runs recomputed: max 4.6% gameobject, 7.4% dots (record says 7.5%, rounding), within the 10% rule.
- Entity-share cap figures recomputed: 1.831 - 0.410 = 1.42 ms, 5.130 - 0.419 = 4.71 ms (floor = first `ramp-0` phase of each extension run).
- Public-repo hygiene: grep of the branch diff for user folder, Windows and macOS home-directory prefixes, `/mnt/` and IPv4 addresses: 0 hits.
- Release player: `ProjectSettings/EditorBuildSettings.asset` unchanged by the branch; harness asmdef `autoReferenced: false`; the builder deletes its generated scene.
- Unity batch run reserialized `ProjectSettings/ProjectSettings.asset` (serializedVersion 28 to 30); it was clean before the run and was restored; working-tree status equals the pre-run status.

## NOT_RUN
- PlayMode `BenchmarkRecorderPlayModeTests` at a0ba405 - Unity `-runTests -testPlatform PlayMode` - not re-run in this session; task QA ran it 2/2 at the same SHA and PR CI runs `CI / Unity Tests / All`.
- Android leg - device not attached (record states NOT_RUN with reason).

## Findings
- docs/measurements/G14-ENTITY-CAP.md:380 nit: "the sections above are not edited" while Status and two sentences above were edited (disclosed in the 2027-01-01 deviation). Fix: reword to "not edited except as listed in the 2027-01-01 entry".
- Assets/Scripts/Benchmark/EntityCap/NDC.Scripts.Benchmark.EntityCap.asmdef nit: no define constraint, so the assembly compiles into every player (same as existing `NDC.Scripts.Benchmark`). Not referenced by release code.

## Gate
Command: `factory-pipeline.py gate s41-gameobject-cap.plan.json`
- First integrator run: NOT READY (exit 1). Blockers then: `netcode: fast checks not PASS on the integrated tree: check-metas STALE`, `integration:netcode: no qa verdict`, `g12-docs-cap-audit: no review verdict` (wave 2 still running).
- Since then: g12-docs-cap-audit review and QA PASS at 771a1f4; integration:netcode QA PASS at 43f6485. The two integrators' uncommitted run reports then blocked the gate for each other (deadlock). The run lead allowed committing both run reports before READY to break it.
- Current result: READY_FOR_PR (exit 0, deliver: pr), after both run reports were committed and the netcode fast checks were rerun at the new HEAD (check-metas PASS).
- Notes: client tree dirty only with the recorded baseline (14 files); client unity-editor HUMAN_REQUIRED; netcode release-ready STALE (release prep only), ci HUMAN_REQUIRED (PR CI); QA and review verdicts cover HEAD (only run lead files changed since); SAME_MODEL notes for both tasks (Codex unavailable).
- Commands the gate printed: `git push -u origin test/measure/s41-gameobject-cap`, `gh pr create --base develop --head test/measure/s41-gameobject-cap ...`, `gh pr checks <pr> --watch` for each repo.

## PR
- URL: this pull request (client and netcode PRs are cross-linked in their descriptions)
- Base: develop   Head: test/measure/s41-gameobject-cap

## CI
Command: `gh pr checks <pr> --watch`
Final state: see this pull request's checks; the integrator records the final CI state in its report to the run lead

## Cost
- Sessions: 2 (integrator, then the joint client + netcode integrator)
- Models: integrator claude-opus-5-5
- Tokens: not recorded

VERDICT: PASS
