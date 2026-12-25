PASS: PR pending (opened from this report), CI pending - see the PR checks

# Run report - mvvm-rollout / client (integration)

Candidate SHA: be5caf9d019b917b9357c840e37956e130691e54   (`git rev-parse HEAD` in the QA tree: be5caf9d019b917b9357c840e37956e130691e54 - equal)
QA agent: claude (integrator session, re-run after client-develop-sync)   Implementers: client-pin-013 (pin, mvp-docs, panel-shop-tests, bind-once, changelog): claude; client-pin-014 (pin, docs-changelog): claude; client-develop-sync (merge: lead; runtime-migrate, tests-migrate): claude
Tree: C:/Workspaces/UnityIndie/wt/client-mvvm-rollout (linked worktree, branch feat/ui/mvvm-rollout; owner waiver 2026-12-25 for the no-worktree policy)

Topic diff: `git diff origin/develop...be5caf9` - 10 commits on top of origin/develop 4e802cf (PR #198), 36 files, +1272 / -109.
Since the previous integration QA at 8bf4f88: d1be606 merges origin/develop 4e802cf; 80e7bb7 and be5caf9 move develop's DI, TestLab and test code to the uitoolkit 0.13 names.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-pin-013 | Client on v0.13.0 (manifest = lock) | PASS (superseded) | 5cf66d8 moved both files to v0.13.0; client-pin-014 moved both to v0.14.0 (row below) |
| client-pin-013 | No MVP guidance left in client UI docs | PASS | `grep -rni presenter docs Assets/Scripts/UI Assets/Tests` (plans excluded): only the game's own `CurrencyHudPresenter` / `SessionStatusPresenter` binders and the historical note docs/UI-ARCHITECTURE.md:192 ("presenter bases were deprecated in 0.12 and removed in 0.13"). develop's merged doc text (login, social screens) is MVVM only |
| client-pin-013 | Removed 0.13 symbols are gone from the merged tree | PASS | `grep -rnE "IUIToolkitScreenPresenter\|BaseUIToolkit[A-Za-z]*Presenter\|PresenterItem" Assets --include=*.cs`: 0 lines |
| client-pin-013 | New PlayMode binding tests for the gameplay panel and the shop compile locally | PASS | csc harness: `OK NDC.Tests.Runtime: files=4 errors=0` (GameplayPanelViewBindingTests.cs, ShopViewBindingTests.cs present) |
| client-pin-013 | ... and pass in CI | PENDING | external; graded on the client PR's 01-ci.yml run (PR not opened: coordinator hold) |
| client-pin-013 | Bind-once wiring of HudWorldBridge and GameplayPanelDriver is tested | PASS | Assets/Tests/Editor/BindOnce/HudWorldBridgeBindOnceTests.cs, GameplayPanelDriverBindOnceTests.cs; `OK NDC.Tests.Editor: files=76 errors=0` |
| client-pin-013 / 014 | CHANGELOG entry | PASS | CHANGELOG.md [Unreleased]: v0.12.0 -> v0.13.0, v0.13.0 -> v0.14.0, binding/bind-once tests, bind-once fix, and the develop-sync 0.13-name migration bullet |
| client-pin-013 / 014 | Client main checkout untouched | PASS | run-checks `runner/canonical-checkout-guard` PASS; main checkout C:/Workspaces/UnityIndie/IndieRPGMMOAdventure is on `develop`, manifest uitoolkit `#v0.12.0`, none of this plan's files there |
| client-pin-014 | Client on com.cuvara.uitoolkit v0.14.0 (manifest = lock, tag commit 7b03bdd) | PASS | pin-status.py --remote (temp workspace, junction IndieRPGMMOAdventure -> this worktree): `com.cuvara.uitoolkit v0.14.0 True True ... remote-tag=True`; dots v0.35.1, netcode v0.57.0, shared-gamelogic sgl-v0.14.0 all lock=manifest, tag exists; DOTS Sample .sample-source v0.57.0 = pin; `OK: 6 git-URL pins checked, 0 problem(s), 0 warning(s)` |
| client-pin-014 | Touched assemblies compile with 0 errors | PASS | csc harness, uitoolkit built by this QA from a fresh `git archive v0.14.0` (7 package assemblies, errors=0 each) with the shipped source-generator analyzer; full client chain of 22 assemblies errors=0, including NDC.Scripts.UI (62 files), NDC.Scripts.UI.Hud.Ecs (8), NDC.Scripts.UI.Social (10), NDC.Scripts.DI (19), NDC.TestLab (23), NDC.Tests.Editor (76), NDC.Tests.Editor.Party (8), NDC.Tests.Editor.Social (6), NDC.Tests.Runtime (4). One CS0618 warning in BuildScript.Editor (not an error) |

## Checks
`run-checks.py --repo client --repo-path C:/Workspaces/UnityIndie/wt/client-mvvm-rollout --tier fast`
(evidence client-20261225T125042-36564-5da1de21.json):
| Tier | Check | State | Evidence |
|---|---|---|---|
| fast | client.dots-sample/package-pins | PASS | exit 0 |
| fast | client.packages/package-pins | PASS | exit 0 (shared output) |
| fast | runner/canonical-checkout-guard | PASS | canonical checkout unchanged |
| local | pin-status.py --remote against the worktree | PASS | 6 pins, 0 problems, 0 warnings |
| local | csc harness, 22 client assemblies vs uitoolkit v0.14.0 | PASS | errors=0 x22 |
| local | removed-symbol grep, presenter grep | PASS | 0 lines; justified hits only |
| external | CI 01-ci.yml, 02-package-pins.yml, uxml-codegen-drift.yml, Unity Test Runner (EditMode + PlayMode), Unity Editor asset import | HUMAN_REQUIRED | client PR not open (coordinator hold) |

Summary of run-checks: PASS 3, HUMAN_REQUIRED 9. No Unity test run locally (no `unity-test` resource taken, no Editor started).

## Regressions
- All 22 client assemblies compile, including develop's new Party, Social, Account, Login and Characters code and its tests (NDC.Tests.Editor 76 files, NDC.Tests.Editor.Party 8, NDC.Tests.Editor.Social 6); not executed locally (Unity, CI-only).
- Limitation: the harness takes com.cuvara.netcode and com.cuvara.dots assemblies from the main checkout's Library (develop pins netcode v0.56.0 / dots v0.35.0), older than this branch's v0.57.0 / v0.35.1 pins. Those pins come unchanged from origin/develop 4e802cf (develop CI run 51712515887 green per the client-develop-sync lead report); the PR's CI is the proof for this branch.

Failing at base: none
Fixed: none

## Edge and failure cases
- Harness catches a removed 0.13 symbol (negative control) - temp asmdef QaBad referencing `Cuvara.UIToolkit.IUIToolkitScreenPresenter` - `FAIL QaBad: files=1 errors=1` (CS0234), exit 1.
- uitoolkit harness input independent of the task QA - built from this session's own `git archive v0.14.0`.
- Newer uitoolkit tag exists - pin-status reports v0.14.1 upstream (848eacf, release prep); the plan's acceptance names v0.14.0, so not a defect here.

## NOT_RUN
- Unity EditMode/PlayMode tests locally - Unity Test Runner - no local Editor run in this session; CI 01-ci.yml covers them on the PR.

No tests/run-all.sh run started; no run-all slot held for this checkout (locks/run-all-slots does not exist).

## Findings
- none blocking. Note: com.cuvara.uitoolkit v0.14.1 is now published; moving to it is outside this plan.

Integration QA verdict recorded: `factory-pipeline.py verdict ... --task integration:client --phase qa --sha be5caf9d019b --state PASS`
(integration_client__qa.json). The previous integration QA PASS at 8bf4f88 is superseded by this one.

## Other verdicts in this run (from the run lead, 2026-12-25)
- integration:uitoolkit QA PASS at b13719b.
- client-pin-013 and client-pin-014: delta review and QA PASS at be5caf9 (after client-develop-sync).
- integration:plugin QA PASS under the owner waiver.

## Gate
Command: `factory-pipeline.py gate C:\Workspaces\UnityIndie\IndieRPGMMOAdventure\docs\plans\mvvm-rollout\plan.json`
- First run at be5caf9 (before the run lead's go): NOT READY with stale client-pin-013/014 reviews and QA, no
  integration:uitoolkit verdict and uitoolkit check-metas STALE; all of these were cleared by the run lead.
- Run before the report commit: the only remaining blockers are the untracked report.md files in the integration
  trees, the owner-waived client no-worktree blocker and client package-pins STALE (refreshed by re-running the fast
  checks after the report commit).
- Open notes for client: ci-package-pins, unity-test-runner, ci-unity, ci-uxml-drift, unity-editor HUMAN_REQUIRED,
  proven by this PR's CI.

## Gate waivers
- `client: no-worktree repo has pipeline worktrees C:/Workspaces/UnityIndie/wt/client-mvvm-rollout` - waived by the
  owner (decision 2026-12-25): the linked worktree is the owner's choice for this run.
- `<repo>: integration tree ... has uncommitted changes` - the untracked docs/plans/mvvm-rollout/report.md in each
  integration tree, which is this run report itself; accepted by the run lead's go (2026-12-25) and committed with the
  report.

## PR
- Base: develop   Head: feat/ui/mvvm-rollout
- URL and CI: see the PR page and the integrator's final report to the run lead.

## Cost
- Sessions: 1 integrator session here (two QA passes: 8bf4f88 and be5caf9); task leads, reviewers and QA sessions per the plan state
- Models: claude-opus-5-5 (configured effort medium)
- Tokens: not recorded

VERDICT: PASS
