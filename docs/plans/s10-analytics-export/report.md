PASS: PR pending, CI pending (gate NOT_READY overridden by the run lead, see Gate)

# Run report - s10-analytics-export / client (integration)

Candidate SHA: 425b48e480b3d98130967132428d0a98a1a9d5ab   (`git rev-parse HEAD` in the QA tree: 425b48e480b3d98130967132428d0a98a1a9d5ab - equal)
QA agent: claude (SAME_MODEL, Claude only per run-lead note)   Implementers: f1-client-pin: claude
Tree: C:\Workspaces\UnityIndie\wt\client-s10-analytics (worktree; origin/develop ed51679 is an ancestor of HEAD, topic = 1 commit, 3 files)

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| f1-client-pin | manifest and lock pin sgl-v0.13.0 | PASS (as sgl-v0.14.0) | The acceptance text predates the f1b re-bump; the plan objective targets sgl-v0.14.0. Packages/manifest.json:32 and Packages/packages-lock.json:171 pin `#sgl-v0.14.0`; lock hash 763e2c1570eaf72fa09b071926dd7a23c5882339 equals the peeled remote tag (`git ls-remote`: sgl-v0.14.0^{} 763e2c15) |
| f1-client-pin | the client compiles and EditMode tests pass | PASS | Task QA at this same SHA (qa-f1/editmode-results.xml): total=2770 passed=2770 failed=0 skipped=0 inconclusive=0; qa-f1/editmode.log: 0 `error CS` lines, package resolved at `#sgl-v0.14.0`. Topic unchanged since, so not rerun (run-lead note) |
| f1-client-pin | CHANGELOG entry; no tag created | PASS | CHANGELOG.md:162 under [Unreleased]/Changed; `git tag --points-at HEAD` empty |

## Checks
`run-checks.py --repo client --paths Packages/manifest.json Packages/packages-lock.json CHANGELOG.md --tier fast` (exit 0)
| Tier | Check | State | Evidence |
|---|---|---|---|
| fast | client.dots-sample/package-pins | PASS | exit 0 |
| fast | client.packages/package-pins | PASS | exit 0 (shared output) |
| fast | runner/canonical-checkout-guard | PASS | canonical checkout unchanged |
| external | client.tests/unity-test-runner (EditMode) | PASS | task QA run at 425b48e, held the unity-test lock, 2770/2770 |
| external | ci-unity, ci-package-pins, sgl-pin-check, ci-uxml-drift | HUMAN_REQUIRED | CI on the PR |

## Regressions
- Full EditMode suite (2770 tests, all assemblies) at this SHA: 0 failures.

Failing at base: none (listed known_failing checks are server repo checks, out of scope)
Fixed: none

## Edge and failure cases
- Engine contract 0.4 advertisement: `NetworkSettings_AdvertiseTheEngineContractTheClientWasCompiledWith` PASS (task QA run).
- Stale cloud-test SGL id: `Shipped_BuildConfigProfiles_ComposeAndCarryAValidOrAbsentKey` PASS; mismatch is reported, not thrown. CHANGELOG states cloud-test.json must be refreshed with the stack.

## NOT_RUN
- Unity EditMode rerun - `Unity.exe -batchmode -runTests -testPlatform EditMode` - topic unchanged since task QA at the same SHA (run-lead instruction).
- PlayMode - not in the plan checks.
- CI workflows - external, run on the PR.

## Findings
- CHANGELOG.md:165 nit: "golden vectors are unchanged" means existing vectors; new ones were added in 0.12.0-0.13.0. No blocker.

## Gate
Command: `factory-pipeline.py gate C:\Users\duycu\.claude\plans\s10-analytics-export.plan.json`   Result: NOT READY (exit 1)
- Blockers:
  - client: no-worktree repo has pipeline worktrees C:/Workspaces/UnityIndie/wt/client-s10-analytics (Unity project: every worktree needs its own multi-GB Library/ import)
  - platform: integration branch feat/analytics/s10-analytics-export does not exist
  - server: integration branch feat/analytics/s10-analytics-export does not exist
- Commands the gate printed: not printed - gate NOT READY

Run lead override (2026-12-25, recorded in dispatch ctx_52b2a50a25e2): all three blockers are expected, none is a client defect. Platform and server topic branches are gone because PR #42 (hosting-platform main cb506ea) and PR #659 (rpg-mmo-server develop 763e2c15) are merged and cleaned up. wt/client-s10-analytics is a deliberate run-lead worktree, because the main IndieRPGMMOAdventure checkout is in use by s9-social-client and s14. Delivery proceeds.

Integrator assessment: the client worktree was chosen by the run lead on purpose (the main checkout is on feat/social/s9-social-client with uncommitted work), and the platform (#42) and server (#659) topic branches are gone because those PRs merged. None of the three blockers is a defect in the client change. Clearing them needs a run-lead decision (gate override, or marking platform/server integrated) before this leg can push.

## PR
- URL: pending
- Title: chore(deps): pin Shared.GameLogic to sgl-v0.14.0 (s10 analytics export)
- Base: develop   Head: feat/analytics/s10-analytics-export

## CI
Command: `gh pr checks <pr> --watch`
Final state: pending

## Cost
- Sessions: 1 (integrator)
- Models: claude-opus-5-5
- Tokens: not recorded

## Pin coordination
Agreed with the s9-social-client run lead: the first client PR into develop carries its SGL move; the other merges origin/develop and resolves to the higher tag. This PR moves com.rpgmmo.shared-gamelogic to sgl-v0.14.0; s9-social-client (sgl-v0.13.0) and s14-client-mvp must keep sgl-v0.14.0 and every other pin develop has.

VERDICT: PASS
