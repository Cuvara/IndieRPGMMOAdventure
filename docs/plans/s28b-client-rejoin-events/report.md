PASS: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/203, CI green on rerun (attempt 2 of run 51930843154); attempt 1 failed 3 PlayMode PrototypeTransitionTests (UIToolkit timing flake)

# Run report - s28b-client-rejoin-events / client (integration)

Candidate SHA: 064ae7e74ee27dcb9e3ee1edc2edc192dc386a8b   (`git rev-parse HEAD` in the QA tree: 064ae7e74ee27dcb9e3ee1edc2edc192dc386a8b - equal)
QA agent: claude   Implementers: r2-client-rejoin-events: claude
Tree: main checkout C:\Workspaces\UnityIndie\IndieRPGMMOAdventure (no-worktree repo), branch feat/measure/s28b-client-rejoin-events

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| r2-client-rejoin-events | events emitted with the fields the prereg names | PASS | Prereg R2 (rpg-mmo-server `backend/docs/measurements/2026-12-21-g5-unity-churn-prereg.md:89`) names own entity id, x, y, hp, snapshot tick and keyframe flag for `rejoin_state`, and a `pre_drop_state` before every injected drop. `RejoinStateTracker.OnSnapshot` writes `entity_id`, `x`, `y`, `hp`, `tick`, `keyframe` (`Assets/TestLab/Runtime/RejoinStateTracker.cs:147-156`); the runner writes it through `Event("rejoin_state", ...)` from `OnSnapshot`, after `NetworkClient` merged the snapshot into `World` (`TestLabRunner.cs:885,916-924`; netcode `NetworkClient.cs:844-845` merges before raising `SnapshotReceived`). `pre_drop_state` is written by the `reconnect` action (`TestLabRunner.cs:605-615`), the `quit` action (`:632`), and on leaving `InWorld` / `session_closed` (`:900`, `:971`). Fixture `RejoinStateTrackerTests` 26/26 passed. |
| r2-client-rejoin-events | pre_drop_state and rejoin_state carry the r3 field contract in the objective | PASS | `rejoin_state`: `unix_ms,user_id,entity_id,present,keyframe,tick,x,y,hp,generation` in this order (`RejoinStateTracker.cs:147-156`), `unix_ms` from `DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()` (`TestLabRunner.cs:920`), `generation` from `NetworkClient.Generation` (`:919`). `pre_drop_state`: `unix_ms,user_id,entity_id,tick,x,y,hp` plus an extra `trigger` field (`RejoinStateTracker.cs:183-191`). Exact text asserted by `Rejoin_FirstSnapshotAfterArm_CarriesTheContractFieldsInOrder`, `Rejoin_IsWrittenAgainAfterAReconnect_WithTheNewGeneration` and the pre-drop cases in `RejoinStateTrackerTests`. The `in_world`, `reconnect_attempt`, `reconnected`, `reconnect_failed`, `session_closed` writers are unchanged in the diff (only a `EmitPreDrop` call is added before the `session_closed` text). |

## Checks
`run-checks.py --repo client --paths <7 branch files> --tier fast --dry-run`: no fast-tier local checks; 3 external checks (unity-test-runner, ci-unity, unity-editor) HUMAN_REQUIRED. The plan's checks were run as below.
| Tier | Check | State | Evidence |
|---|---|---|---|
| external | EditMode TestLab tests (`Unity -batchmode -nographics -runTests -testPlatform EditMode -assemblyNames NDC.Tests.Editor`) | PASS | 892 total: 892 passed, 0 failed, 0 inconclusive, 0 skipped. TestLab fixtures: RejoinStateTrackerTests 26/26, ScreenCaptureTests 60/60, TestLabTests 11/11, TestLabHooksTests 10/10, BackgroundFileWriterTests 6/6, BinderProbeTests 2/2, DeliveryRecorderTests 5/5, FrameCsvTests 5/5, PredictorTraceRecorderTests 5/5. `Test run completed. Exiting with code 0 (Ok).` `error CS` count 0. Unity 6000.6.7f1, PID 30460, held the machine lock `~/.local/state/rpg-factory/pipeline/unity-test.lock` from 09:47Z to 09:49Z with 12.4 GB free at start; lock released and PID confirmed gone. |
| external | S01 boot | NOT_RUN | Owner rule for this plan: S01 is left to PR CI / a later VM run, local WSL docker stays off. |

## Regressions
- Suites outside the owned paths that ran, with counts: the whole `NDC.Tests.Editor` assembly, 892/892 passed (includes all non-TestLab EditMode fixtures).
- Working tree after the run: only the recorded owner baseline (13 files) plus this report.

Failing at base: none
Fixed: none

## Edge and failure cases
- Delta snapshot omitting the unchanged own entity - `Rejoin_OwnEntityAbsentFromTheSnapshot_IsPresentFalseWithNullState` - PASS (`present:false`, null state).
- Field-level delta after arm - `Rejoin_FirstFieldDeltaAfterArm_UsesMergedValues` - PASS (merged x/y/hp).
- Once per join, re-armed per reconnect with new generation - `Rejoin_IsWrittenOncePerJoin`, `Rejoin_IsWrittenAgainAfterAReconnect_WithTheNewGeneration` - PASS.
- Failed `DropLink` keeps the session observing; synchronous close callback reports `reconnect_action` once - covered in the 26 fixture cases - PASS.
- Session ending before any snapshot (tick -1, nulls) and state changes while connecting (no event) - fixture cases - PASS.

## NOT_RUN
- S01 boot - `testlab.py ... run S01` - owner rule: deferred to PR CI / a later VM run; local docker must stay off.
- PlayMode tests - `Unity -runTests -testPlatform PlayMode` - not in the plan's checks; covered by CI 01-ci on the PR.

## Findings
- docs/TESTLAB.md:260 nit The prereg (R2) says `rejoin_state` is written "at the first keyframe"; the implementation writes it at the first snapshot after `InWorld` and carries a `keyframe` flag, as the r3 field contract in the objective implies. The r3 adapter must read `keyframe` and `present` together (documented). No change required.
- Assets/TestLab/Runtime/RejoinStateTracker.cs:191 nit `pre_drop_state` carries an extra `trigger` field beyond the r3 contract; additive, documented. No change required.

## Gate
Command: `factory-pipeline.py gate C:\Users\duycu\.claude\plans\s28b-client-rejoin-events.plan.json`   Result: READY_FOR_PR (exit 0)
- Blockers: none. The previous integrator's `Packages/packages-lock.json` blocker was cleared by the run lead. The gate was run with this draft report moved out of the tree, because the uncommitted report is itself outside the baseline; it was restored right after.
- Notes: `integration tree dirty only with the recorded baseline (13 files)`; `open (report them): unity-test-runner HUMAN_REQUIRED, ci-unity HUMAN_REQUIRED, unity-editor HUMAN_REQUIRED`
- Commands the gate printed: `git push -u origin feat/measure/s28b-client-rejoin-events`, `gh pr create --base origin/develop --head feat/measure/s28b-client-rejoin-events --title 'G5 prerequisite R2: client TestLab rejoin events'`, `gh pr checks <pr> --watch`

## PR
- URL: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/203
- Title: G5 prerequisite R2: client TestLab rejoin events
- Base: develop   Head: feat/measure/s28b-client-rejoin-events

## CI
Command: `gh pr checks <pr> --watch`
| Check | State | Link |
|---|---|---|
| CI / Unity Tests / All (run 51930843154) | fail | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930843154/job/160559539256 |
| CI / Quality Gate (run 51930843154) | fail (blocked by Unity Tests) | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930843154/job/160564297913 |
| CI / Final Report (run 51930843154) | fail (reports Unity Tests) | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930843154/job/160564343835 |
| CI / Select Environment, Resolve Build Config, Validate Unity License, Validate Unity Project (run 51930843154) | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930843154 |
| CI / Notify Discord (run 51930843154) | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930843154/job/160564461310 |
| CI / Addressables, matrix builds, Release Manifest (run 51930843154) | skipped | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930843154 |
| CI / Unity Tests / All, Quality Gate, Final Report, Resolve Build Config, Validate Unity License, Validate Unity Project (run 51930842536, docs shim) | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51930842536 |

Unity Tests detail (run 51930843154, PR merge SHA b1ae797):
- EditMode: 3773 total, 3772 passed, 0 failed, 1 skipped. `Test run completed. Exiting with code 0 (Ok).`
- PlayMode: 555 total, 547 passed, 3 failed, 5 inconclusive. `Test run completed. Exiting with code 2 (Failed). One or more tests failed.`
- Failed tests, all in package `com.cuvara.uitoolkit@7b03bdd8fb99` (`Tests/Runtime/Prototype`), class `Cuvara.UIToolkit.Prototype.Tests.PrototypeTransitionTests`:
  - `BindingsHearOneTransitionFinishedPerTransitionWhateverEndedIt` - "the transition ended" expected, stack in `WaitIdle`
  - `SlideInMovesTheNewScreenAcrossThePanelInAboutItsDuration` - `Expected: False`
  - `SlowFramesBeforeTheAnimationStartsDoNotCutItShort` - "condition reached within 3 s"
- Attribution: the branch diff against develop touches only `Assets/TestLab/Runtime/*`, `Assets/Tests/Editor/TestLab/*`, `CHANGELOG.md`, `docs/TESTLAB.md` and this report; no UI Toolkit code or package pin. The failing tests are frame-timing PlayMode tests in a package, and develop's CI at the branch base c2d4189 (run 51924986789) was green. This points to a flaky timing test on the CI runner, not to this change, The run lead re-ran the failed jobs once (attempt 2 of run 51930843154): every check passed, including CI / Unity Tests / All, so the failures are recorded as a pre-existing UIToolkit timing flake (the subject of plan s33-uitoolkit-flaky-motion), not caused by this change.

Final state: green on attempt 2 (attempt 1 red: PlayMode, 3 flaky failures in PrototypeTransitionTests)

## Cost
- Sessions: 2 integrators (ctx_59e0c92fa1dd blocked at the gate, ctx_b8e97adecf43 delivered); task-lead sessions not counted here.
- Models: integrator claude-opus-5-5.
- Tokens: not recorded

VERDICT: PASS
