READY_FOR_PR by parent authorization (option B, this PR only). Round 2 at the merged head cdeb230: CI 01-ci green, S01 player boot smoke PASS. The gate is NOT_READY; its blockers are listed verbatim under "Round 2 gate".

# Run report - s25-client-catchup / client (integration)

Candidate SHA: cdeb230062bead1c63980d6c6e2c1747da89674a (round 2, merged head). `git rev-parse HEAD` in the S01 tree ${RPG_FACTORY_WORKSPACE}/wt/s25-s01 is cdeb230062bead1c63980d6c6e2c1747da89674a, so the two are equal.
Round 1 candidate: f9999908c317d7aa3c11e12dc5dfe858c31d2dda. The round 1 sections below this one are kept unchanged as history.
QA agent: claude   Implementers: client-report-player: claude, client-matchmaking: claude, client-submodule-guard: claude (sonnet)
Tree: round 1 in the main checkout (no-worktree repo). Round 2 in the temporary worktree ${RPG_FACTORY_WORKSPACE}/wt/s25-s01, which is removed after S01.

## Round 2 (merged head cdeb230)

### The fix
- 4d0a609 merges origin/develop into the branch. That brings uitoolkit v0.14.0 and removes the com.gdk submodules.
- cdeb230 moves the matchmaking navigator test fakes to the uitoolkit 0.13 names (the fake port).
- Codex delta review of 4d0a609..cdeb230: PASS. The gate records the task reviews and task QA at cdeb230 as PASS, as SAME_MODEL fallbacks, because the codex login was down.

### CI evidence
- 01-ci run 51910729689 at cdeb230: green.
- EditMode 3746/3747: 0 failed, 1 skipped.
- PlayMode 549/555: 0 failed, 6 inconclusive. This is the same as develop base run 51814245293.

### S01 player boot smoke, round 2
This session is a Claude fallback. The Codex session that was started for round 2 failed with `401 invalidated oauth token`. That session built the player and drafted helper scripts. This session reviewed the scripts and then ran the steps below.

Player: `testlab.py build-client --project ${RPG_FACTORY_WORKSPACE}/wt/s25-s01`. The build exited 0 at 07:18:30Z and was not rebuilt. `testlab-build.json` records `client_head` cdeb230062, defines `CUVARA_TESTLAB` and netcode v0.57.1 (54a076d2). It also records `client_dirty: true`, for the same Unity re-serialization files as in round 1 plus a one-line `depth` change in `Packages/packages-lock.json`. These files are build artefacts and are not committed. The unity-test lock was free.

Command: `testlab.py --config <integration>/testlab-round2.config.json --stack-mode external --stack-forward gateway,nakama --stack-port REDIS_PORT=7399 run S01`. It was started detached with PowerShell Start-Process and ran without `--build-server`.

VM window, granted by the parent through the run lead after the cd.yml rerun on b1c4faeb went green:
- Start 2026-12-26T08:37:53Z, end 08:42:38Z (teardown finished).
- Scratch clone `rpg-mmo-server-s01` in the VM user home, detached at origin/develop b1c4faeb8b. It was clean before the update and had 0 scratch containers.
- Two temp SG rules (tcp 22 and udp 9300) were opened for the operator /32 and revoked by id.

| Attempt | Run | Result | Cause |
|---|---|---|---|
| 1 | 20261226T083818Z-S01-a62v | INCONCLUSIVE | Environment: the stack would not start. `rpg-mmo/gateway:scratch` and `rpg-mmo/gameserver-dotnet:scratch` were missing on the VM (`pull access denied`). The existing CD images `rpg-mmo/{gateway,gameserver-dotnet}:b1c4faeb...` were tagged `:scratch`. Nothing was built. |
| 2 | 20261226T083940Z-S01-me5b | **PASS (13/0)** | - |

Attempt 2 assertions:
- in_world 3/3; identities 3 distinct Nakama users; one_server (1 address); players_online 3.
- redis: 3 session keys and 1 map member; completed 3/3; logs_clean 0 exceptions.
- snapshots 15.0 Hz, max gap 74.2 ms; kcp 0 dropped, 0 closed, 0 rejected.
- tick min 59.98 Hz; snapshot_order 0 backward and 0 duplicate; spawn_overlap 0 of 4 spawns judged.
- Provenance PASS: server b1c4faeb. The gameserver image is sha256:a9a07d8f and the gateway image is sha256:cb1b4496, both with revision b1c4faeb. The player was built from cdeb230 with CUVARA_TESTLAB.
- Host guard: none fired. Host CPU was 55 % mean and 76 % max.
- The 3 clients were in the world after 7.6 s, and all 3 exited 0.

Teardown after every attempt:
- testlab ran `stack.sh --scratch --wipe down`, exit 0, after each attempt.
- After attempt 2: 0 scratch containers and 0 scratch volumes. Both `:scratch` tags were removed with `docker image rm`, which printed no error. The follow-up tag count line had a shell syntax error, and the ssh rule was already revoked, so that count was not run again.
- Both temp SG rules were revoked by id. 0 `temp-s01` rules remain, and no local players remain.
- VM `/` available: 5452192 KB before and 5006916 KB after (90 % used both times). The 445 MB difference is the testlab deploy copy and the logs in the scratch clone.
- The live deploy dir, the shared .env and the tenant projects were not touched.

Main checkout status (`git status --porcelain`) was recorded before and after round 2, and the two are identical.

### Round 2 gate
Command: `factory-pipeline.py gate <plan>`   Result: NOT_READY (exit 1)

With the worktree still detached at cdeb230:
```
  BLOCKER client: feat/client/s25-client-catchup is not checked out in any worktree; the integrated tree cannot be checked
  BLOCKER client: QA is STALE (ran on f9999908c3, integration HEAD is cdeb230062)
```
After `git -C <wt> switch feat/client/s25-client-catchup`:
```
  BLOCKER client: no-worktree repo has pipeline worktrees ${RPG_FACTORY_WORKSPACE}/wt/s25-s01 (Unity project: every worktree needs its own multi-GB Library/ import. Tasks here run one after another in the main checkout, each with review and QA before the next)
  BLOCKER client: integration tree ${RPG_FACTORY_WORKSPACE}/wt/s25-s01 has uncommitted changes
  BLOCKER client: QA is STALE (ran on f9999908c3, integration HEAD is cdeb230062)
```
- The worktree blockers come from the temporary S01 worktree and its Unity re-serialization files. The worktree is removed after this commit.
- Checking out the branch in the main checkout is a human decision, because re-attaching removes the user-modified com.gdk gitlink.
- The integration QA record is still at f999990. The round 2 evidence at cdeb230 is CI 01-ci plus this S01 run, and no recorded QA verdict exists at cdeb230.
- Run lead update after this report: the integration QA verdict is now recorded PASS at cdeb230 (CI 01-ci 51910729689 plus S01 run 20261226T083940Z-S01-me5b), and the three task reviews and task QAs are recorded PASS at cdeb230 (SAME_MODEL fallbacks: Codex login down). The gate's only remaining blocker is the branch checkout, a human decision.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-report-player | player can report another player; server RPC called with the right payload | PASS | EditMode `NDC.Tests.Editor.UI.Social.Report` 53/53 passed (ReportPlayerViewModelTests, NakamaReportPlayerClientTests). `Assets/Scripts/Nakama/Moderation/ReportPlayerRpc.cs:33,49-53` calls RPC `report_player` with the keys `target_user_id`, `reason`, `note`, `channel_id` and `message_id`. These match the Nakama `Report` record on rpg-mmo-server origin/develop (`backend/nakama/moderation/records.go:151-155`). The registration is in `MainSceneInstaller.cs:120-122`. The player binary contains `report_player` (5 UTF-16 hits in NDC.Scripts.Nakama.dll). |
| client-matchmaking | player can queue and cancel; ticket state shown | PASS | EditMode `NDC.Tests.Editor.UI.Social.Matchmaking` 123/123 passed (MatchmakingViewModelTests queue/cancel/ticket-state cases, NakamaMatchmakingClientTests, MatchmakingSceneDriverTests, ConfiguredMatchmakingContentCatalogTests, MatchmakingViewTests). `ContainerResolutionTests` 15/15 passed and resolves the MainScene entry points with the new registrations. The player binary contains `NakamaMatchmakingClient` (3 hits in NDC.Scripts.DI.dll). |
| client-submodule-guard | gitlink cannot move off the pinned tag | PASS | `.github/workflows/update-submodule.yml` is a read-only guard (permissions `contents: read`, no push). Its script was extracted and run in a sparse scratch clone at f999990. At the candidate it exits 0 with `OK: callers, toolkit-ref and unity-build-workflows gitlink all at v7.5.0 (67d3a598...)`. Each of 5 negative cases exits 1 with an `::error::` line naming the cause: gitlink moved to origin/main, one caller moved to `@v7`, callers on v7.5.1 with toolkit-ref left on v7.5.0, callers and toolkit-ref on v7.4.0 with the gitlink left in place, and a `*.yaml` caller with another pin. The HEAD gitlink `67d3a598` equals `git describe --exact-match` v7.5.0. |

## Checks
`run-checks.py --repo client --paths <122 branch-diff files>` (fast tier): no fast-tier check is declared for these paths. 7 external checks are HUMAN_REQUIRED: client.scripts unity-test-runner, ci-unity, ci-uxml-drift; client.tests unity-test-runner, ci-unity; client.ci ci-run; client.unity-assets unity-editor. Exit 0.

| Tier | Check | State | Evidence |
|---|---|---|---|
| external | EditMode tests for the screens (scoped `-assemblyNames NDC.Tests.Editor.UI.Social.Matchmaking;NDC.Tests.Editor.UI.Social.Report;NDC.Tests.Editor`) | PASS | 1035 total: 1035 passed, 0 failed, 0 skipped (`NDC.Tests.Editor` 859/859, `...Matchmaking` 123/123, `...Report` 53/53). `Test run completed. Exiting with code 0 (Ok).` `error CS` count 0. Unity 6000.6.7f1 batchmode, PID 7332. It held the machine `unity-test.lock` from 01:43Z to 02:00Z with 12.0 GB free at start. |
| external | S01 player boot smoke (report-player and matchmaking) | PASS | Run 20261226T062616Z-S01-rgy6: RESULT PASS, 13 pass, 0 fail, 0 inconclusive, 2 info. Provenance PASS: server 3e03559b (rpg-mmo-server origin/develop), player built from client f9999908 with CUVARA_TESTLAB. Assertions: in_world 3/3; identities 3; one_server 1 address; players_online 3; redis 3 sessions and 1 map member; completed 3/3; logs_clean 0 exceptions; snapshots 15.0 Hz, max gap 78.4 ms; kcp 0/0/0; tick min 59.98 Hz; snapshot_order 0/0; spawn_overlap 0. Host guard: none fired. |
| external | testlab player build (`testlab.py build-client`, CUVARA_TESTLAB, boot scene MultiplayerCombatTest) | PASS | Attempt 4 exit 0 at 06:19Z, `client_head` f9999908c3, under the unity-test lock. `client_dirty: true` is the user's pre-existing Unity re-serialization baseline (Settings assets, NuGet .meta, fonts, GraphicsSettings, com.gdk.core gitlink); no code file is dirty. |
| external | workflow lint (`actionlint .github/workflows/update-submodule.yml`) | PASS | exit 0, no findings |

## Regressions
- `NDC.Tests.Editor` 859/859 passed, including ContainerResolutionTests over MainSceneInstaller.
- Full actionlint over `.github/workflows`: 1 finding, in a file this branch does not touch (see Failing at base).
- PlayMode was not run locally: the run lead's QA policy scopes the run to EditMode. CI 01-ci on the PR covers PlayMode.

Failing at base: actionlint `10-build-development.yml:46:3` "maximum number of inputs for workflow_dispatch event is 10 but 11 inputs are provided" (FAIL_AT_BASE). The file is unchanged since 3ea529d, so this is not from this branch.
Fixed: none

## Edge and failure cases
- Guard negative cases (5) - scratch-clone mutations, see the acceptance row - each exits 1 with a named error.
- Report and matchmaking failure paths (offline, rate limit, invalid argument, in-flight double click, close mid-call, own cancel vs server notice) - covered by the scoped EditMode cases graded in the task QA at a1a2a58 / 153d970. All passed again at f999990 as part of the 53 and 123 counts.
- S01 attempt 1 (20261226T062325Z-S01-e469): 13/13 assertions passed, but the outcome was INVALID. Host guard G4 fired because another session's build tools used 58 % of the host. The cause is the environment, not the candidate, so the run was repeated (attempt 2 above).
- Player build attempts 1 to 3 failed for environment reasons, not because of the candidate. Attempt 1 hung in bee_backend at about 5 GB free and was stopped by PID. Attempt 2 died in the PC reboot. Attempt 3 failed `BadImageFormatException`: `Library/PlayerScriptAssemblies/Unity.Transforms.Hybrid.dll` was 0 bytes, truncated by the earlier kills. Only that player-script cache (ignored `Library/`) was cleared, and attempt 4 built.

## NOT_RUN
- PlayMode tests - `Unity -runTests -testPlatform PlayMode` - scoped out by the run lead's QA policy; covered by CI 01-ci on the PR.

## Findings
- client-flaky-playmode was removed from the plan: its root cause is in com.cuvara.uitoolkit and out of scope, and it was routed to the parent. This PR does not fix the flaky PlayMode test.
- Assets/Scripts/UI/Social/Matchmaking/MatchmakingViewModel.cs:117 nit (carried over from task QA): the doc comment and Matchmaking.uxml disagree on whether the Queue button is visible.
- Assets/Scripts/UI/Social/Matchmaking/MatchmakingViewModel.cs:401 minor (carried over): the "Match found" line goes stale after the offer expires lazily, until the screen reopens.
- .github/workflows/10-build-development.yml:46 pre-existing: 11 workflow_dispatch inputs, and GitHub allows 10. Follow-up outside this plan.


## Gate
Command: `factory-pipeline.py gate <plan>`   Result: NOT READY (exit 1)
- BLOCKER client: integration tree (main client checkout) has uncommitted changes. These are the pre-existing Unity re-serialization changes that the run lead notes say must never be committed, staged, stashed, restored or discarded: Assets/Plugins/NuGet/*.dll.meta, Assets/Settings/*.asset, Assets/UI/PenpotTest/Fonts/*.asset, ProjectSettings/GraphicsSettings.asset, the Packages/com.gdk.core gitlink and the untracked docs/plans/mvvm-rollout/. Unity re-serialization during this integration added none: the status was checked before and after every Unity run.
- BLOCKER client: changes outside every task's owned paths: the folder .meta files of the new folders, committed with the task commits (e.g. 153d970). The gate does not count `<owned dir>.meta` as owned because the owned prefix `X/` does not cover the sibling `X.meta`. The 10 files: Assets/Scripts/DI/Matchmaking.meta, Assets/Scripts/DI/Moderation.meta, Assets/Scripts/Nakama/Moderation.meta, Assets/Scripts/UI/Social/Matchmaking.meta, Assets/Scripts/UI/Social/Report.meta, Assets/Tests/Editor/UI.meta, Assets/Tests/Editor/UI/Social.meta, Assets/Tests/Editor/UI/Social/Matchmaking.meta, Assets/Tests/Editor/UI/Social/Report.meta, Assets/UI/Social.meta. Adding them to the plan's owned paths would change the task fingerprints and make both task reviews and the integration QA stale for identical code, so the plan was left unchanged.
- Decision: the parent run authorized opening this PR with the gate NOT_READY on exactly these two blockers (option B, this PR only). Merge still requires green CI. The gate fix (credit folder .meta files of owned folders; accept a recorded pre-existing dirty baseline) runs as its own rpg-factory plan.
- Commands the gate printed: none (NOT READY); the PR was opened with `gh pr create --base develop`.

## PR
- URL: see the PR this report is the body of
- Title: feat(client): s25 client catch-up - matchmaking and report-player screens, submodule pin guard
- Base: develop   Head: feat/client/s25-client-catchup

## CI
Command: `gh pr checks <pr> --watch`
Final state: watched after the PR opened; see the PR checks

## Cost
- Sessions: task leads, implementers, reviewers and QA for 3 tasks (see status), plus this integrator.
- Models: all claude (codex unavailable at the time); integrator claude-opus-5-5; run lead claude-opus-5-5.
- Tokens: not recorded

VERDICT: PASS (gate NOT_READY accepted by parent authorization for this PR)
