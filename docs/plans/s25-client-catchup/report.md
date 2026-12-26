READY_FOR_PR by parent authorization (option B, this PR only): the gate is NOT_READY on exactly the two tooling blockers listed under Gate; integration QA is PASS at f999990.

# Run report - s25-client-catchup / client (integration)

Candidate SHA: f9999908c317d7aa3c11e12dc5dfe858c31d2dda   (`git rev-parse HEAD` in the QA tree: f9999908c317d7aa3c11e12dc5dfe858c31d2dda - equal)
QA agent: claude   Implementers: client-report-player: claude, client-matchmaking: claude, client-submodule-guard: claude (sonnet)
Tree: main checkout (no-worktree repo), branch feat/client/s25-client-catchup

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
