PASS: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/214, CI green (14 SUCCESS, 4 SKIPPED, 0 failed)

# Run report - s40-gameobject-followup / client (integration)

Candidate SHA: 5b4f8c86e65754f680311fcee1cf1acae42dd77a   (`git rev-parse HEAD` in the QA tree: 5b4f8c86e65754f680311fcee1cf1acae42dd77a - equal)
QA agent: claude   Implementers: client-pin-bump: claude, g11-client-gameobject-proof: claude
Tree: main checkout (no-worktree repo), branch feat/netcode/s40-gameobject-followup

## Scope of this PR

client-pin-bump already shipped in PR #213. That PR was merged into develop as d5292f92 with green CI. This PR is
from the same branch to develop. It carries only the G11 commits 7bd9f22..5b4f8c8 and this run report commit:

- 7bd9f22 docs(testlab): write G11 GameObject-path expected values before the run
- 6239b1f feat(testlab): record GameObject-path presentation in the TestLab runner
- 8627c70 feat(testlab): add the GameObject-path TestLab scene
- b42b177 docs(changelog): note the GameObject-path TestLab scene
- 5543b7a docs(testlab): record the G11 GameObject-path two-client run
- 5b4f8c8 docs(testlab): redact the client host's remote-session timeline from G11 runs

The G11 result, stated plainly: 33 of 34 rows PASS in two independent runs. C12 is INCONCLUSIVE because
evidence is missing: the server probe samples at about 1.3 Hz, so the 1 s window holds only one sample. C12 is
not a pass. TestLab provenance is INCONCLUSIVE because the player has no client-sha stamp.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-pin-bump | pins moved | PASS | `Packages/manifest.json:23-24` and `Packages/packages-lock.json` both pin `UnityDots.git#v0.36.0` and `Netcode.git#v0.58.0`; `Assets/Samples/Netcode/DOTS Sample/.sample-source` says `version=v0.58.0`, `commit=7f248ad2...` |
| client-pin-bump | CI green | PASS | PR #213 MERGED as d5292f92; `gh pr view 213` rollup: 19 SUCCESS, 4 SKIPPED (Addressables, Release Manifest, matrix build jobs), 0 failed, including both `CI / Unity Tests / All` and the three pin gates |
| client-pin-bump | S01 PASS | PASS | PR #213 body: S01 player boot against the scratch stack, 12/12 assertions PASS (3/3 players in world, one server, 15.0 Hz snapshots, max gap 79.6 ms, 0 adverse KCP events, tick min 59.97 Hz). Not re-run here. Provenance row INCONCLUSIVE: no client-sha stamp in the player |
| g11-client-gameobject-proof | A sees B for move/jump/fight/reconnect with pre-written expected values | PASS (C12 INCONCLUSIVE) | `docs/testlab/g11/EXPECTED.md` was touched by one commit only, 7bd9f22, before the run commits. Both `runs/*/grade.txt` print `33/34 PASS; FAIL: C12`. P1, V0-V2, M1-M5, J1/J2, F1-F5 and C1-C11 PASS in both runs. C12 is "no evidence: only 1 server samples of the entity in [58.5, 59.5] s". This is missing evidence, not a measured mismatch, and it is not counted as a pass |

## Checks
`run-checks.py --repo client --tier fast --paths <the 66 files of origin/develop..HEAD>` (RPG_FACTORY_WORKSPACE=C:/Workspaces/UnityIndie):
| Tier | Check | State | Evidence |
|---|---|---|---|
| external | client.tests/unity-test-runner | HUMAN_REQUIRED | external Unity MCP check. Last local evidence: EditMode at b42b177, 4267 total, 4266 passed, 0 failed, 1 skipped (g11 QA). b42b177..HEAD changes docs only (CHANGELOG, RESULT.md, runs/) |
| external | client.tests/ci-unity | HUMAN_REQUIRED | covered by the PR's CI in integration step 4 |
| external | client.unity-assets/unity-editor | HUMAN_REQUIRED | covered by CI `Validate Unity Project` in step 4 |

The fast tier has no local checks for these paths. No Unity Editor run was started in this session, so the `unity-test` resource was not taken.

Other checks run:
- `g11_grade.py --selftest`: `SELFTEST OK`, exit 0 (every row goes red on its flaw; the empty run gives 34/34 FAIL).
- [g11] recorded multi-client run: two runs are committed (`20261231T185006Z-G11-sqmd`, `20261231T185341Z-G11-qkfg`). The raw run directories are not committed and are not on this machine, so the grade was not recomputed from raw data. The committed `grade.txt` files were read.

## Regressions
- none run - no local suite is registered for these paths. The last EditMode run (4266/0 at b42b177) covers all code in this diff.

Failing at base: none
Fixed: none

## Edge and failure cases
- The GameObject TestLab scene must not ship in a release player. `ProjectSettings/EditorBuildSettings.asset` has 0 matches for `GameObjectTestLab`. `NDC.TestLab.GameObjects.asmdef` has the define constraint `CUVARA_TESTLAB || UNITY_INCLUDE_TESTS`. The Editor builder asmdef is Editor-only.
- Expected values were written before the run. `git log -- docs/testlab/g11/EXPECTED.md` shows only 7bd9f22, which comes before 6239b1f..5b4f8c8.
- Public-repo hygiene. A grep of `origin/develop..HEAD` for user folder names, drive paths, `/Users/`, `/mnt/` and IPv4 addresses other than 127.0.0.1 found 0 hits.
- Missing evidence does not pass. The selftest empty run gives 34/34 FAIL, and C12 stays red.

## NOT_RUN
- Unity EditMode/PlayMode at 5b4f8c8 - Unity MCP `tests-run` - not re-run. The delta from b42b177 is docs only, and PR CI runs `CI / Unity Tests / All`.
- Re-grade from raw data - `python g11_grade.py <run dir>` - the raw run dirs are not committed and not present on this machine.

## Findings
- docs/testlab/g11/RESULT.md (C12) nit: the 1 s C12 window gets only one server probe sample at about 1.3 Hz over SSH. Fix: raise the probe rate, or write a wider window into EXPECTED.md before the next run. This is already listed as a follow-up.
- Provenance (S01 and G11) nit: the TestLab player carries no client-sha stamp, so provenance is INCONCLUSIVE. Fix: stamp the client sha into the player.

## Gate
Command: `factory-pipeline.py gate s40-gameobject-followup.plan.json`   Result: NOT READY. The client leg has no
blockers. The PR was opened under the owner's standing PR approval, as the run lead's integrator note directs.
- Blockers:
  - `unitydots: fast checks not PASS on the integrated tree: check-metas STALE, test-floor-selftest STALE`. This
    is outside the client leg. The UnityDots leg is done: PR #48 is merged and v0.36.0 is tagged.
  - `client-pin-bump: reviewed by claude, cross-model review needs codex`. This task is already merged in PR #213
    with green CI.
  - Cleared in this session: `client: fast checks not PASS: package-pins STALE`. Re-run with
    `run-checks.py --repo client --tier fast --paths Packages/manifest.json Packages/packages-lock.json ...`
    gave `client.dots-sample/package-pins PASS` and `client.packages/package-pins PASS`.
- Open notes for the client: ci-package-pins HUMAN_REQUIRED, unity-editor HUMAN_REQUIRED. PR CI covers both.
- Commands the gate printed: not printed, because the gate is NOT_READY. The push and the PR used the commands
  in the integrator spec.

## PR
- URL: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/214
- Title: test(testlab): G11 GameObject-path two-client proof
- Base: develop   Head: feat/netcode/s40-gameobject-followup

## CI
Command: `gh pr checks <pr> --watch`

Two workflows ran on c69cb76: `CI / Validate & Test` (run 53022647530) and its docs shim `CI / Validate & Test (docs)`
(run 53022646622). The real `CI / Unity Tests / All` job ran from 19:08:48Z to 19:21:47Z.

| Check | State | Link |
|---|---|---|
| CI / Select Environment | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164179372277 |
| CI / Resolve Build Config | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164179412911 |
| CI / Validate Unity License | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164179483512 |
| CI / Validate Unity Project | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164179483434 |
| CI / Unity Tests / All | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164179602254 |
| CI / Quality Gate | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185626765 |
| CI / Final Report | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185700930 |
| CI / Notify Discord | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185762744 |
| CI / Addressables | skipped | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185701154 |
| CI / matrix.label | skipped | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185702178 |
| CI / matrix Validate | skipped | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185701798 |
| CI / Release Manifest | skipped | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022647530/job/164185703432 |
| (docs) CI / Resolve Build Config | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022646622/job/164179369075 |
| (docs) CI / Validate Unity License | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022646622/job/164179368845 |
| (docs) CI / Validate Unity Project | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022646622/job/164179368833 |
| (docs) CI / Unity Tests / All | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022646622/job/164179368981 |
| (docs) CI / Quality Gate | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022646622/job/164179368443 |
| (docs) CI / Final Report | pass | https://github.com/Cuvara/IndieRPGMMOAdventure/actions/runs/53022646622/job/164179568870 |

Final state: green

## Cost
- Sessions: integrator 1 (this session). Task leads and verify sessions are recorded in the plan state.
- Models: integrator claude-opus-5-5
- Tokens: not recorded

VERDICT: PASS
