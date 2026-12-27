PENDING: local integration QA PASS; client PR CI and final-head EditMode/PlayMode counts remain pending.

# Run report - mvvm-followups / client (integration)

QA candidate: `37684479efced5abc2c7b1f6b6b8e325a2704b84`; independently matched by `git rev-parse HEAD` before and after QA.
Pre-report integration HEAD: `f7d57a4f7884231695123b3e20fef7f69de80224`. Only the plan changed after the QA candidate; the unchanged global gate confirms local QA still covers this HEAD. This commit adds only this report. Final CI evidence will be recorded in persistent plan state and the PR, without modifying this committed snapshot.
QA agent: Codex. Implementation: Claude, with subsequent Codex live-panel test coverage.
Tree: `${RPG_FACTORY_WORKSPACE}/wt/client-mvvm-followups`; branch `fix/ui/mvvm-followups`; base `develop`.

## Acceptance criteria

| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-presenters-mvvm | No UI presenter remains; currency HUD and session status use ViewModel + BaseBindableView with preserved behaviour | PASS locally; execution pending CI | Both views derive BaseBindableView and bind through ViewBindings. ViewModels own notifying state and Retry runs through UICommand. Callers, DI, teardown and existing assertions were updated. Required production and EditMode compiles: 5/5 PASS, errors=0. Source/live-documentation Presenter matches=0. |
| client-presenters-mvvm | Removed package scope absent from manifest, package-manager settings and guidance; main checkout untouched | PASS | Approved live-tree scan matches=0. Only the obsolete scope line was removed from manifest/settings; the registry and other scopes remain. Before removal, manifest dependencies in that scope=0 and lock matches=0. Canonical-checkout guard PASS. |

## Checks

Every executed check set `RPG_FACTORY_WORKSPACE` to the workspace root and used scripts from `${RPG_FACTORY_WORKSPACE}/wt/rpg-factory-mvvm-followups`. No local Unity Editor, batchmode or tests/run-all.sh process was started; no unity-test resource was acquired.

Fast command: `python3 -B ${RPG_FACTORY_WORKSPACE}/wt/rpg-factory-mvvm-followups/scripts/run-checks.py --repo client --repo-path . --paths Assets/Scripts/ Assets/Tests/ docs/ CHANGELOG.md CLAUDE.md Packages/manifest.json ProjectSettings/PackageManagerSettings.asset --tier fast`.

| Tier | Module | Check | State | Evidence |
|---|---|---|---|---|
| fast | client.dots-sample | package-pins | PASS | Initial run exit 0; refreshed at pre-report HEAD. |
| external | client.dots-sample | ci-package-pins | HUMAN_REQUIRED | 02-package-pins.yml, pending PR CI. |
| extended | client.scripts | unity-csc | HUMAN_REQUIRED in fast run; old registry record STALE | Direct required compiles below PASS. No unnecessary compiler rerun after plan/report-only changes. |
| external | client.scripts | unity-test-runner | HUMAN_REQUIRED | Unity execution belongs to PR CI. |
| external | client.scripts | ci-unity | HUMAN_REQUIRED | 01-ci.yml, pending PR CI. |
| external | client.scripts | ci-uxml-drift | HUMAN_REQUIRED | External CI declaration. |
| external | client.tests | unity-test-runner | HUMAN_REQUIRED | Unity execution belongs to PR CI. |
| external | client.tests | ci-unity | HUMAN_REQUIRED | 01-ci.yml, pending PR CI. |
| external | client.ui | ci-uxml-drift | HUMAN_REQUIRED | External CI declaration. |
| fast | client.packages | package-pins | PASS | Shared successful command/output. |
| external | client.packages | ci-package-pins | HUMAN_REQUIRED | 02-package-pins.yml and SGL pin check. |
| external | client.unity-assets | unity-editor | HUMAN_REQUIRED | No local Editor run. |
| fast | runner | canonical-checkout-guard | PASS | Canonical checkout unchanged. |

Initial fast summary: PASS=3, HUMAN_REQUIRED=10, exit=0; evidence run `client-20261227T204238-19308-6d7151e6`.
After inspecting status at the pre-report HEAD, refreshed only `--only client.dots-sample/package-pins client.packages/package-pins`: PASS=3, SKIPPED=10, exit=0; evidence run `client-20261227T224715-10160-80a89926`. Status then confirmed both pin records current. After this report commit, the integrator will inspect final-head status and refresh only stale fast records before pushing.

Compile command: `python3 -B ${RPG_FACTORY_WORKSPACE}/wt/rpg-factory-mvvm-followups/scripts/checks/unity-csc.py --project . --assembly <assembly> --include-tests`.

| Required assembly | State | Sources | References | Compiler errors |
|---|---|---|---|---|
| NDC.Scripts.UI | PASS | 64 | 342 | 0 |
| NDC.Scripts.UI.Hud.Ecs | PASS | 8 | 332 | 0 |
| NDC.Scripts.DI | PASS | 18 | 366 | 0 |
| NDC.Scripts.Session | PASS | 8 | 335 | 0 |
| NDC.Tests.Editor | PASS | 76 | 333 | 0 |

All touched EditMode files are included. Manifest, lock and project-local PackageCache metadata identify UIToolkit v0.14.0. The fallback compiles one selected assembly with project-local references; it does not run Unity import, generators, analyzers or tests.

| Check | State | Evidence |
|---|---|---|
| Approved retired-type/scope scan | PASS | `rg -n 'CurrencyHudPresenter\|SessionStatusPresenter\|com[.]frostbun' Assets docs Packages ProjectSettings CLAUDE.md -g '!docs/plans/**'`: matching lines=0. |
| Presenter source/live-doc scan | PASS | `rg -n Presenter Assets/Scripts docs -g '!docs/plans/**'`: matching lines=0; no non-UI implementation hit. |
| Unrestricted historical scan | Documented exception | 7 original historical/self-referential lines: mvvm-followups/plan.json:37,49,54; mvvm-rollout/report.md:15,73,86; unity-6000-6/compile-report.md:59. The run lead explicitly approved excluding docs/plans/**; this report also resides there. The unrestricted scan is not claimed to have zero matches. |
| Auxiliary NDC.Tests.Runtime compile | BLOCKED | Before csc: `Bee metadata lacks current asmdef dependency NDC.Scripts.Session; rebuild it in Unity`. No resolver bypass, metadata edit, cross-checkout fallback or local Unity refresh attempted. Fresh-import PR CI must assess Runtime behaviour. |
| Auxiliary whitespace check | LOW finding | `git diff --check origin/develop...HEAD` reports 3 trailing-whitespace lines in empty Unity metadata values at Assets/Scripts/UI/Session.meta:6,7,8. Unchanged under read-only QA. |
| Test cleanup | PASS | Started run-all processes=0; matching run-all-slots checkout markers=0 before verdict recording. All check processes completed. |

## Regressions

- Required compiles: 5 passes, 0 compiler errors. Fast checks: 3 passes, 0 failures.
- Unity tests executed during local QA: EditMode=0, PlayMode=0. No earlier candidate's Unity results were substituted.

Failing at base: not assessed; no required local failure needed a base comparison.
Fixed: earlier engine/package reference-resolution blockers no longer prevent the required production compiles.

## Edge and failure cases

- Reviewed currency catalog replacement, in-place balances, unchanged-value notification guard, late icon completion, unbind/rebind and idempotent disposal. CurrencyHudTests declares 5 NUnit tests and 1 UnityTest; declarations are not execution counts.
- Reviewed session active/connecting/ended presentation, Retry availability and flow, disposal and notification guards. SessionRecoveryTests declares 17 NUnit tests.
- Inspected 4 bounded-frame live UIDocument UnityTests covering presentation, Retry activation, Unbind and DestroySelf. Their execution remains pending CI.
- The auxiliary Runtime probe failed closed on stale Bee metadata. The run lead confirmed that it is outside the five required local compile targets; fresh-import PR CI is mandatory before final integration PASS.
- Checked safe scope removal and retention of all remaining registry scopes. Canonical-checkout guard confirms no main-checkout change during checks.

## NOT_RUN

- Required final-head 01-ci.yml EditMode/PlayMode execution and exact nonzero counts: pending PR CI.
- Required final-head 02-package-pins.yml and all other required PR checks: pending PR CI.
- Auxiliary Runtime csc compile: blocked by stale local Bee metadata, pending fresh CI import; no local Editor is authorized.

## Findings

- No required local check failed. Local integration QA PASS is recorded at the exact candidate SHA and the gate accepts it after plan-only changes.
- Auxiliary Runtime metadata limitation and the three metadata whitespace lines remain explicit. No task source changes were made by integration QA.
- External CI remains NOT_RUN at this committed checkpoint; final integration PASS requires green required workflows and exact nonzero test counts on the final PR head.

## Gate

Command: `python3 -B ${RPG_FACTORY_WORKSPACE}/wt/rpg-factory-mvvm-followups/scripts/factory-pipeline.py gate docs/plans/mvvm-followups/plan.json`.
Result after coordinator clearance: `Gate: READY_FOR_PR`, exit=0, at pre-report HEAD.
Blockers: none. Open items: external CI, old extended registry compile record STALE (superseded for required local evidence by the direct 5/5 compiles), and approved SAME_MODEL routing history disclosed by the gate.
An earlier read-only gate observed the known plugin report portability blocker while the coordinator was fixing it. The corrected plugin checkpoint was explicitly re-cleared before this successful gate; no client delivery mutation occurred during that hold.

Delivery commands authorized by `deliver: pr`:

```sh
git push -u origin fix/ui/mvvm-followups
gh pr create --base develop --head fix/ui/mvvm-followups --title 'fix(ui): mvvm-rollout follow-ups (last client presenters, frostbun leftovers, test flakes, pipeline and csc harness lows)' --body-file docs/plans/mvvm-followups/report.md
gh pr checks <pr> --watch
```

## PR

- URL: pending creation after this report commit and final-head fast-evidence validation.
- Title: fix(ui): mvvm-rollout follow-ups (last client presenters, frostbun leftovers, test flakes, pipeline and csc harness lows).
- Base: develop. Head: fix/ui/mvvm-followups.
- The integrator will report the PR URL and exact head in persistent evidence and will not merge or tag.

## CI

Command: `gh pr checks <pr> --watch` after PR creation.

| Check | State | Link |
|---|---|---|
| 01-ci.yml EditMode | NOT_RUN; local executed=0 | Pending client PR |
| 01-ci.yml PlayMode | NOT_RUN; local executed=0 | Pending client PR |
| 02-package-pins.yml | NOT_RUN | Pending client PR |

Final state at this committed checkpoint: NOT_RUN. This is a local-QA and delivery checkpoint, not a final CI PASS claim.

## Cost

- Sessions: one continuing Codex integration session; no subagents.
- Configured model: gpt-6.1-sol, effort high.
- Tokens: not recorded.

VERDICT: NOT_RUN
