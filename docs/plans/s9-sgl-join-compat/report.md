PASS: integration QA PASS at 4b1a0f30a9 (attempt 7). testlab S01 PASS 13/13 (run 20261224T143532Z-S01-3bym; players on the operator PC, scratch server stack at server 0ea3ddfa on the AWS VM over SSH). Editor compile and EditMode 96/96 PASS carried from attempt 2. PR https://github.com/Cuvara/IndieRPGMMOAdventure/pull/194, CI green.

# Integrator report - s9-sgl-join-compat / client

Outcome: PASS. The integration QA verdict is PASS at 4b1a0f30a9e7308fc0830f0c0a737ad33f74fb35 (attempt 7, after an owner-approved reboot). PR https://github.com/Cuvara/IndieRPGMMOAdventure/pull/194 is open at this SHA, and this report commit is the only new commit on it.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-pin | manifest and lock pin Netcode v0.54.0 and sgl-v0.11.0 | PASS | Packages/manifest.json `Netcode.git#v0.54.0`, `#sgl-v0.11.0`; packages-lock.json hashes 483e626b36a7bbe9195faaa23e3531c762015d3a and 0ea3ddfa03ed09a55b69524fb26c521f7c2d013e. The Editor run resolved `com.cuvara.netcode@483e626b36a7` (package.json version 0.54.0) and `com.rpgmmo.shared-gamelogic@739486c5bbd6` (package.json version 0.11.0, `SglIdentity.EngineContract = "0.2"`) |
| client-pin | the client sends SglIdentity.EngineContract at join | PASS | Assets/Scripts/DI/ClientRootInstaller.cs:62 `EngineContract = global::Shared.GameLogic.SglIdentity.EngineContract`; EditMode `ContainerResolutionTests.NetworkSettings_AdvertiseTheEngineContractTheClientWasCompiledWith` Passed |
| client-pin | both gateway refusals show the clear update-your-client message; EditMode tests pass | PASS | SessionFailureMapperTests 20/20 Passed, including `GatewaySglVersionMismatch_MapsToTheUpdateMessage_WithoutRetry`, `EngineContractMismatch_MapsToTheUpdateMessage_WithoutRetry`, `EngineContractMismatch_WrappedByAnExhaustedReconnect_StillMapsToTheUpdateMessage`, `Recovery_Failed_WithAnEngineContractMismatch_ShowsTheUpdateMessage_AndOffersNoRetry`, `UpdateMessage_IsTheAgreedText` |
| client-pin | no change under Packages/com.gdk.* | PASS | `git diff --stat origin/develop...HEAD` lists 9 files, none under Packages/com.gdk.*; the pre-existing ` m Packages/com.gdk.core` working-tree state (submodule `-dirty`) was not touched |

## Checks
run-checks.py --repo client --tier fast --paths <the 9 changed files> (evidence client-20261223T155709-35644-16fa059e.json):
| Tier | Check | State | Evidence |
|---|---|---|---|
| fast | client.dots-sample/package-pins | PASS | exit 0 |
| fast | client.packages/package-pins | PASS | exit 0 (shared output) |
| external | ci-package-pins (x2), ci-unity (x2), ci-uxml-drift (x2), unity-test-runner (x2) | HUMAN_REQUIRED | run-checks.py external rows (8); CI not reached |
| external | Editor compile clean (batchmode, held `pipeline/unity-test.lock` 08:56Z-09:30Z) | PASS | editmode.log: 0 `error CS` lines; the run reached test execution and exited `Test run completed. Exiting with code 0 (Ok)` |
| external | EditMode SessionFailureMapperTests, BackendProfileTests, ContainerResolutionTests | PASS | editmode.xml `total="96" passed="96" failed="0" skipped="0"`: BackendProfileTests 62/62, ContainerResolutionTests 14/14, SessionFailureMapperTests 20/20 |
| external | boot the player (testlab S01) | PASS | Attempt 7. build-client (validate and player) took about 3 min on a fresh boot, and the reboot cleared the Unity IPC stall of attempts 5-6. The local WSL scratch stack failed in docker build (`failed to receive status: rpc error: code = Unavailable desc = error reading from server: EOF`). The owner then turned local docker off, so the stack ran with `--stack-mode external` on the AWS VM, in a scratch checkout at server 0ea3ddfa. Gateway and Nakama went over SSH forwards, and the game UDP port was reached directly. Run 20261224T143532Z-S01-3bym: RESULT PASS 13 pass, 0 fail, 0 inconclusive, 2 info; provenance PASS. in_world 3/3, 3 distinct users, one game server, players_online 3, Redis 3 sessions and 1 map member, 0 player-log exceptions, snapshots 15.0 Hz (max gap 122.5 ms), 0 KCP drops, tick min 59.98 Hz, 0 backward or duplicate ticks. Qualified by host CPU load (83 % at start, 91 % at end) from other lanes. Player built from 4b1a0f30a9 plus pre-existing Editor-generated working-tree files that are not in the PR (NuGet .dll.meta importer flags, PenpotTest font SDF assets) |
| fast | Tools/WireConformance exit 0 | FAIL (FAIL_AT_BASE) | Carried from attempt 1: the committed tool does not build (CS2001, no embedded `Packages/com.cuvara.netcode`); a scratch copy against Netcode v0.54.0 gave 48 ok / 1 FAIL `auth encodes like the Go struct tags`, exit 1; control arm Netcode v0.53.0 identical. Not caused by this change |

## Regressions
- Carried from attempt 2: BackendProfileTests 62/62 and ContainerResolutionTests 14/14 passed. Full EditMode and PlayMode suites were not run.

Failing at base: Tools/WireConformance (FAIL_AT_BASE) - stale tool, identical on the v0.53.0 control.
Fixed: none

## Edge and failure cases
- Carried from attempt 2 (SessionFailureMapperTests): wrapped engine contract refusal, refusal of another kind, SGL finder versus engine contract refusal, empty server engine contract in the log line - all Passed.

## NOT_RUN
- None for this change. Tools/WireConformance stays FAIL_AT_BASE (see Checks).
## Findings
- Tools/WireConformance/Program.cs:77 pre_existing stale tool (does not build against Netcode after ADR-32) - separate follow-up.
- rpg-factory/testlab/testlab.py:394 hardcoded 3600 s timeout per build-client step is too short for a cold player build on this shared machine (attempt 6 bee pass took 1h10m) - follow-up for rpg-factory.
- The Unity MCP plugin (com.ivanmurzak.unity.mcp) retries its server connection throughout batchmode builds, adding about 100k stack-trace lines to the player log (ConnectFailure, actively refused) - noise, not a cause.

Cleanup (attempt 7): unity-test.lock released 14:50Z; no Unity process left; testlab ran `stack.sh --scratch down` (exit 0) on the VM, 0 scratch containers left, the VM scratch checkout removed; temp security group rules opened 14:34:42Z and revoked 14:50:00Z. Pre-existing Editor-generated working-tree files and ` m Packages/com.gdk.core` untouched.

## Gate
Command: `factory-pipeline.py gate <plan>`   Result: NOT_READY, run 14:51Z after the QA PASS. The blockers do not concern the content of #194:
- server and netcode: fast checks or QA STALE, and an uncommitted server integration tree. Their PRs (rpg-mmo-server#644, Netcode#226) are already merged.
- client: the integration tree has uncommitted changes. These are the pre-existing Editor-generated files listed above, not in the PR diff.
- client: package-pins STALE on the tree. It passed in the fast tier at 4b1a0f30a9, and CI's `Manifest and lock pin the same versions` and `manifest and lock agree, and the tag is real` pass.
- client: docs/SGL-PIN.md is outside every task's owned paths. It is the pin record that the client-pin task updates, and it was reviewed with that task.
- Run-lead decision: merge on green CI, under the owner's standing approval for this plan.

## PR
- URL: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/194 (opened earlier; attempt 7 adds only this report commit)
- Title: feat(session): SGL and engine contract compatibility check at join
- Base: develop   Head: feat/wire/sgl-join-compat

## CI
Command: `gh pr checks 194 --watch` - CI was green at 4b1a0f30a9 (Unity Tests, Validate Unity Project, package-pin checks and UXML bindings all pass). The CI result for this report commit is in the run-lead report.

Final state: green at 4b1a0f30a9

## Cost
- Sessions: integrator sessions for attempts 1-5, then the run lead for attempts 6-7
- Models: claude-opus-5-5
- Tokens: not recorded

VERDICT: PASS
