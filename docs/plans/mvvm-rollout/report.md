PASS: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/200, CI green at 48c15ed (report commit CI: see final report)

# Run report - mvvm-rollout / client (integration)

Candidate SHA: 48c15ed5a44a7ba1a22d5561f62fd2c643d96a1a   (`git rev-parse HEAD` in the QA tree: 48c15ed5a44a7ba1a22d5561f62fd2c643d96a1a - equal)
QA agent: claude (integrator session)   Implementers: client-pin-013, client-pin-014, client-develop-sync, client-develop-sync-2, client-drop-gdk-core, client-ci-green: claude
Tree: ${RPG_FACTORY_WORKSPACE}/wt/client-mvvm-rollout (linked worktree, branch feat/ui/mvvm-rollout; owner waiver 2026-12-25 for the no-worktree policy)

Topic diff: `git diff origin/develop...48c15ed` - 19 commits on top of origin/develop 3ea529d, 70 files, +1619 / -359.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-pin-013 | Client on v0.13.0 (manifest = lock) | PASS (superseded) | moved to v0.13.0 in 5cf66d8, then to v0.14.0 by client-pin-014 (row below) |
| client-pin-013 | No MVP guidance left in client UI docs | PASS | `git grep -ni presenter -- docs Assets/Scripts/UI Assets/Tests`: only the game's own `CurrencyHudPresenter` / `SessionStatusPresenter` binders, the historical note docs/UI-ARCHITECTURE.md:187 and plan text |
| client-pin-013 | New PlayMode binding tests compile locally and pass in CI | PASS | csc harness `OK NDC.Tests.Runtime: files=4 errors=0`; run 51802920753 attempt 2 results XML: GameplayPanelViewBindingTests 8/8 Passed, ShopViewBindingTests 6/6 Passed |
| client-pin-013 | Bind-once wiring of HudWorldBridge and GameplayPanelDriver is tested | PASS | HudWorldBridgeBindOnceTests 3/3 Passed, GameplayPanelDriverBindOnceTests 4/4 Passed (same run) |
| client-pin-013 / 014 / sync / gdk | CHANGELOG entry | PASS | CHANGELOG.md [Unreleased] has the pin moves, tests, develop-sync migration and the com.gdk.core / com.gdk.3rd removal |
| all | Client main checkout untouched | PASS | run-checks `runner/canonical-checkout-guard` PASS; main checkout manifest still pins uitoolkit `#v0.12.0`; its branch and uncommitted files are the owner's own work, none from this plan |
| client-pin-014 | uitoolkit v0.14.0, manifest = lock | PASS | pin-status.py (temp workspace with junction IndieRPGMMOAdventure -> this worktree): `com.cuvara.uitoolkit v0.14.0 True True`; `OK: 6 git-URL pins checked, 0 problem(s), 0 warning(s)` |
| client-pin-014 / sync / sync-2 / gdk / ci-green | Assemblies compile with 0 errors | PASS | csc harness (own copy, out dir /tmp/int-qa-48c15ed/out): 25/25 client asmdefs `errors=0`, `TOTAL OK` (all 25 non-sample asmdefs in the tree); one CS0618 warning in BuildScript.Editor |
| client-develop-sync | Contains origin/develop 4e802cf (merge) | PASS | `git merge-base --is-ancestor 4e802cf HEAD` true; merge commit d1be606 |
| client-develop-sync | No reference to a symbol removed in 0.13 | PASS | `git grep -E 'IUIToolkitScreenPresenter\|PresenterTypes\|BaseUIToolkit(Screen\|Popup)Presenter\|IUIToolkitItemPresenter\|BaseUIToolkitItemPresenter\|ActivatorPresenterInstantiator' -- Assets`: 0 lines |
| client-develop-sync-2 | Contains origin/develop 3ea529d (merge), uitoolkit v0.14.0 and netcode v0.57.1, manifest = lock | PASS | ancestor check true, merge commit 7a1351b; pin-status: netcode v0.57.1 True True, DOTS Sample `.sample-source` v0.57.1 = pin |
| client-develop-sync-2 | PR #200 mergeable | PASS | `gh pr view 200`: state OPEN, mergeable MERGEABLE, mergeStateStatus CLEAN, headRefOid 48c15ed |
| client-drop-gdk-core | com.gdk.core / com.gdk.3rd and .gitmodules entries gone; nothing depends on them | PASS | `ls Packages`: GoogleDependency, manifest.json, packages-lock.json; .gitmodules holds only unity-build-workflows; `git grep -E 'com\.gdk\.(core\|3rd)\|using GameFoundation' -- Assets Packages/manifest.json Packages/packages-lock.json .gitmodules`: 0 lines (control: `com.cuvara.uitoolkit` 2 hits in manifest); remaining GameFoundation mentions in docs and comments state that it is removed |
| client-drop-gdk-core | R3.dll still resolves | PASS | manifest:52 `"org.nuget.r3": "1.3.0"` direct, lock:416 entry; CI compiled and ran the project |
| client-drop-gdk-core | 01-ci compiles in Unity, 02-package-pins green | PASS | run 51802920753 attempt 2 success at 48c15ed (EditMode and PlayMode ran); Package pins, Shared.GameLogic pin, UXML Codegen Drift success at 48c15ed |
| client-drop-gdk-core | GameFoundation and ThirdPartyServices repos untouched | PASS | no commit or push in this plan targets them; the branch only removes the submodule gitlinks |
| client-ci-green | Bind-once tests pass in CI with root causes named | PASS | 3/3 and 4/4 Passed; root causes in the client-ci-green lead report (48c15ed: remove HUD systems from their groups before destroying them; f4401d7: count inventory subscribers from the delegate) |
| client-ci-green | 01-ci green | PASS | attempt 2 success; attempt 1 failed on two package timing tests (below), not client tests |

## Checks
`run-checks.py --repo client --repo-path ${RPG_FACTORY_WORKSPACE}/wt/client-mvvm-rollout --tier fast`
(evidence client-20261225T225931-34688-28e88184.json):
| Tier | Check | State | Evidence |
|---|---|---|---|
| fast | client.dots-sample/package-pins | PASS | exit 0 |
| fast | client.buildscripts/buildconfig-json | PASS | exit 0 |
| fast | client.packages/package-pins | PASS | exit 0 (shared output) |
| fast | runner/canonical-checkout-guard | PASS | canonical checkout unchanged |
| external | ci-package-pins, unity-test-runner, ci-unity, ci-uxml-drift, ci-build, unity-editor | HUMAN_REQUIRED | proven by PR #200 CI below, except ci-build (10-build-development.yml dispatch, not in scope) |
| local | pin-status.py against the worktree | PASS | 6 pins, 0 problems, 0 warnings |
| local | csc harness, 25 client asmdefs vs uitoolkit v0.14.0 | PASS | errors=0 x25 |
| CI | 01-ci.yml run 51802920753 attempt 2 (head 48c15ed) | PASS | EditMode: total 3533, passed 3532, failed 0, skipped 1. PlayMode: total 555, passed 549, failed 0, inconclusive 6 |
| CI | 02-package-pins.yml, sgl-pin-check.yml, uxml-codegen-drift.yml at 48c15ed | PASS | all success, attempt 1 |

Summary of run-checks: PASS 4, HUMAN_REQUIRED 10. No local Unity test run (no `unity-test` resource taken, no Editor started).

## Regressions
- Full CI suites ran: EditMode 3533 tests and PlayMode 555 tests at 48c15ed (merge ref 832b847), 0 failed in attempt 2.
- Attempt 1 of the same run failed 2 tests, both in package code and timing-dependent:
  `Cuvara.Netcode.Tests.Editor.TransportReceivePacingTests.AReceiveLoopContinuedOnTheFrameContext_ReadsTheBacklog(False)` (EditMode)
  and `Cuvara.UIToolkit.Prototype.Tests.PrototypeRunnerTests.AfterDelayTriggerFiresOnItsOwn` (PlayMode). Both passed in attempt 2
  (TransportReceivePacingTests 3/3, PrototypeRunnerTests 17/17). Recorded as package flakes, follow-up.

Failing at base: none
Fixed: none

## Edge and failure cases
- Harness catches a GameFoundation reference (negative control) - temp root with asmdef QaBad, `using GameFoundation.Script;` - `FAIL QaBad: files=1 errors=1` (CS0246).
- Harness deny-list - the main checkout's Library still holds GameFoundation, 3rd.* and Odin assemblies; deny.txt keeps them out, so a green compile cannot come from a stale removed assembly.
- Skipped EditMode test: `Tests.Editor.Party.PartyServiceCloudTests.TwoPlayers_CreateJoinGetLeave` (Ignored, live backend). Inconclusive PlayMode tests: 6 `Cuvara.UIToolkit.Prototype.Tests.PrototypeTransitionTests.*` (package, headless).
- Newer upstream tags exist (uitoolkit v0.14.1, sgl-v0.14.1); the plan names v0.14.0 / sgl-v0.14.0, so not a defect.

## NOT_RUN
- Local Unity EditMode/PlayMode - Unity Test Runner - no local Editor in this session; CI covers it.
- ci-build - `gh workflow run 10-build-development.yml` - human gate workflow-dispatch, not in scope.

No tests/run-all.sh run started; no run-all slot held for this checkout.

## Findings
- none blocking. Follow-ups: package timing flakes (PrototypeRunnerTests, TransportReceivePacingTests); stale `com.frostbun.*` scopedRegistries scope (nit).

## Tasks in this run (client)
- client-pin-013: uitoolkit v0.12.0 -> v0.13.0, MVP guidance removed from client docs, PlayMode binding tests for the gameplay panel and the shop, bind-once tests and fix.
- client-pin-014: uitoolkit v0.13.0 -> v0.14.0 (tag commit 7b03bdd).
- client-develop-sync: merge of origin/develop 4e802cf (PR #198); develop's code moved to the 0.13 names.
- client-develop-sync-2: merge of origin/develop 3ea529d (PR #199, 7a1351b); netcode v0.57.1 and the DOTS Sample `.sample-source` come from develop.
- client-drop-gdk-core: submodules `Packages/com.gdk.core` (GameFoundation) and `Packages/com.gdk.3rd` (ThirdPartyServices) removed with their `.gitmodules` entries and lock-only dependencies; `org.nuget.r3` 1.3.0 is a direct dependency; the IAP store adapter (`IIapServices`, `IAPModel`, `DummyIapServices`) is now client-owned under `Scripts.Nakama.Economy.Purchase.Store`. The GameFoundation and ThirdPartyServices repos are untouched.
- client-ci-green: the two bind-once test failures in PR #200 CI fixed with named root causes. 48c15ed removes the HUD systems from their groups before destroying them. f4401d7 makes the bind-once fake count inventory subscribers from the delegate.

## Follow-ups (backlog)
- Lesson (csc harness): the local csc harness falls back to the main checkout's `Library/ScriptAssemblies`, so assemblies of a removed package still resolve and a green compile can hide a dangling reference (this masked `3rd.IAP`). Deny the removed packages' assembly names (48 for com.gdk.core / com.gdk.3rd) or drop the fallback for them.
- Lesson (asmdef grep): a grep over asmdef names must accept names that start with a digit (`3rd.IAP`, `3rdCore.Ads`); a `[A-Za-z]`-leading pattern misses them.
- Nit: the `com.frostbun` OpenUPM scope is still in `Packages/manifest.json` scopedRegistries (line 13), `ProjectSettings/PackageManagerSettings.asset` and CLAUDE.md, with no package left in it. Harmless, left deliberately.
- Flake (com.cuvara.uitoolkit): `PrototypeRunnerTests.AfterDelayTriggerFiresOnItsOwn` - `Expected: "Menu" But was: "Timer"` (PrototypeRunnerTests.cs:302); red in attempt 1 of run 51802920753 and in earlier runs, green in attempt 2.
- Flake (com.cuvara.netcode v0.57.1): `TransportReceivePacingTests.AReceiveLoopContinuedOnTheFrameContext_ReadsTheBacklog(False)` - `Expected: 30 But was: 31` (TransportReceivePacingTests.cs:237); one CI frame read 0 datagrams; red in attempt 1, green in attempt 2.
- Newer upstream tags exist (uitoolkit v0.14.1, sgl-v0.14.1); moving to them is outside this plan.

## Gate
Command: `factory-pipeline.py gate docs/plans/mvvm-rollout/plan.json`   Result: NOT READY (waived blockers only, see below)
- First run at 48c15ed after the QA verdict: three blockers - client no-worktree (owner-waived); uitoolkit integration branch
  missing (the run lead recreated wt/uitk-mvvm-rollout at b13719b); client-develop-sync-2 review not cross-model (the run lead
  re-recorded the review PASS at 7a1351b, now a SAME_MODEL note).
- Final run after the report commit: see the integrator's final report to the run lead.
- Open notes for client: ci-package-pins, unity-test-runner, ci-unity, ci-uxml-drift, ci-run, unity-editor HUMAN_REQUIRED, proven by this PR's CI.

## Gate waivers
- `client: no-worktree repo has pipeline worktrees ${RPG_FACTORY_WORKSPACE}/wt/client-mvvm-rollout` - waived by the owner (decision 2026-12-25).
- Review and QA STALE caused only by run-lead files (report.md, plan.json, backlog.md) - waived by the owner (decision 2026-12-25).

## PR
- URL: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/200 (already open; body refreshed from this report)
- Title: feat(ui): finish the uitoolkit MVVM rollout on the client (pin v0.14.0, binding and bind-once tests)
- Base: develop   Head: feat/ui/mvvm-rollout

## CI
Command: `gh pr checks 200` at head 48c15ed
| Check | State | Link |
|---|---|---|
| CI / Validate & Test (01-ci) - Unity Tests / All | pass (attempt 2, 14m44s) | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51802920753 |
| CI / Validate Unity Project, Validate Unity License, Quality Gate, Resolve Build Config, Select Environment, Final Report | pass | same run |
| CI / Validate & Test (docs) | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51802919790 |
| Package pins (02-package-pins): manifest and lock pin the same versions; Imported DOTS Sample matches the netcode pin | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51802919849 |
| Shared.GameLogic pin: manifest and lock agree, and the tag is real | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51802919833 |
| UXML Codegen Drift: Check generated UXML bindings | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/51802920265 |
| Addressables, Release Manifest, matrix validate | skipped | not part of a PR run |

Test counts (results XML of attempt 2): EditMode 3533 total, 3532 passed, 0 failed, 1 skipped; PlayMode 555 total, 549 passed, 0 failed, 6 inconclusive.
Final state: green at 48c15ed. A report commit retriggers CI; its result is in the integrator's final report.

## Cost
- Sessions: 1 integrator session here (integration QA passes at 8bf4f88, be5caf9 and 48c15ed); task leads, reviewers and QA sessions per the plan state
- Models: claude-opus-5-5 (configured effort medium)
- Tokens: not recorded

VERDICT: PASS
