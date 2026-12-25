PASS: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/197, CI see the CI section

# Run report - s9-social-client / client (integration)

Candidate SHA: 45944341a668594372d25afceeff168411764a55   (`git rev-parse HEAD` in the QA tree: 45944341a668594372d25afceeff168411764a55 - equal)
QA agent: claude   Implementers: client-pin-bump: claude (sonnet); client-social: codex (gpt-6.1-sol; the social-docs subtask claude sonnet); ADR-33 fix 4594434: codex
Tree: clean detached worktree `${RPG_FACTORY_WORKSPACE}/int-s9-social-client` at the candidate. The run lead created it, its Library was seeded from the main checkout, and its submodules were initialised at the recorded pointers.

This PR delivers the S9 epic F client legs:
- It moves the pins to com.cuvara.netcode v0.56.0 and com.rpgmmo.shared-gamelogic sgl-v0.14.0. The higher SGL tag came from the develop merge; the branch's own sgl-v0.13.0 move was dropped. com.cuvara.uitoolkit stays at v0.12.0 and com.cuvara.dots stays unchanged.
- It resyncs the DOTS Sample to Netcode v0.56.0.
- It wires the social client: the Netcode social Nakama client, the SGL chat filter, match entry, and the chat, friends and guild MVVM screens with their scene driver.
- A missing Nakama `game` session variable now reads as the default game id `cuvara` (ADR-33).

## History of this integration
- Integration QA at a44fe30 was **FAIL**. S01 run 20261224T215955Z-S01-00sy got 12 pass and 1 fail on `logs_clean`: 15 times `InvalidOperationException: Nakama session is missing required 'game' variable (ADR-33).` from `SocialService.ConnectCoreAsync`. No client login path sends that variable, and ADR-33 says an absent variable means `DefaultGameID`.
- Fix 4594434 (`fix(social): read a missing game session var as the default game id (ADR-33)`) adds `SocialService.ResolveGameId` with the fallback `DefaultGameId = "cuvara"`. `SocialSceneDriver` uses it, and `SocialServiceTests` gains the missing, empty and present cases. The run lead reviewed the fix, and this QA reviewed the diff again; no finding.
- Integration QA was re-run in full at 4594434. The results are below.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-pin-bump | Pins point at the released tags | PASS | The manifest and the lock both pin netcode `#v0.56.0`, which `ls-remote` resolves to `v0.56.0^{}` = 5f6033d0. `.sample-source` has `version=v0.56.0 commit=5f6033d0`. SGL is pinned at `#sgl-v0.14.0`, and that tag exists on Cuvara/rpg-mmo-server |
| client-pin-bump | Unity EditMode run green (unity-test resource) | PASS | Full Assets/Tests/Editor run: 597 total, 597 passed, 0 failed, 0 skipped |
| client-pin-bump, client-social | No Packages/com.gdk.* change | PASS | `git diff --stat origin/develop HEAD -- Packages/com.gdk.core Packages/com.gdk.3rd` prints nothing |
| client-social | EditMode tests green | PASS | Social filter: 56 total, 56 passed, 0 failed. This includes `ConnectWithoutGameVariableUsesDefaultGame`, `ConnectWithEmptyGameVariableUsesDefaultGame`, `ConnectWithGameVariableUsesIt` and `ResolveGameIdFallsBackToDefault` |
| client-social | S01 player boot smoke passes | PASS | Run 20261224T222017Z-S01-ynvw: RESULT PASS, 13 pass, 0 fail, 0 inconclusive, 2 info (see S01) |

## Checks
`run-checks.py --repo client --paths <branch-diff files> --tier fast`, run in the worktree at 4594434.
| Tier | Check | State | Evidence |
|---|---|---|---|
| fast | client.dots-sample/package-pins | PASS | exit 0 |
| fast | client.packages/package-pins | PASS | exit 0 (output shared with the check above) |
| fast | runner/canonical-checkout-guard | PASS | canonical checkout unchanged |
| unity-test | EditMode full (`-runTests -testPlatform EditMode -assemblyNames 'NDC.Tests.Editor;NDC.Tests.Editor.Social'`) | PASS | total 597, passed 597, failed 0, skipped 0; `Exiting with code 0`; `error CS` 0 |
| unity-test | EditMode Social (`-testFilter 'Tests.Editor.Social;ContainerResolutionTests'`) | PASS | total 56, passed 56, failed 0, skipped 0; `Exiting with code 0`; `error CS` 0 |
| unity-test | testlab player build (`testlab.py build-client`, CUVARA_TESTLAB) | PASS | exit 0, `client_head` 45944341a6. In `NDC.Scripts.Nakama.dll`, the member `ResolveGameId` has 1 hit, the old message `missing required 'game'` has 0 UTF-16 hits, and the control string has 1 |
| external | ci-package-pins, unity-test-runner, ci-unity, ci-uxml-drift, unity-editor | see CI | CI on this PR |
| external | S01 player boot smoke | PASS | 13 pass, 0 fail; see S01 |

Unity runs used Unity 6000.6.7f1 in batchmode with CI=true and UNITY_MCP_KEEP_CONNECTED=false, one Unity at a time. They held the machine-wide unity-test lock:
- at a44fe30: 21:43Z to 21:47Z;
- at 4594434 (player build plus both EditMode runs): 22:10Z to 22:16Z.

Free RAM was at least 13.8 GB at each start.

## Regressions
- The full NDC.Tests.Editor + NDC.Tests.Editor.Social run went from 594 at a44fe30 to 597 at 4594434, because the fix adds 3 tests. None failed.
- Package testables (dots, netcode, uitoolkit) were not run here. They are outside the client's owned suites, and CI covers them.

Failing at base: none measured
Fixed: S01 `logs_clean` (the ADR-33 `game` session variable fallback, 4594434)

## S01 player boot smoke
Command: `testlab.py --config <integration>/testlab.config.json --stack-mode external --stack-forward gateway,nakama --stack-port REDIS_PORT=7399 run S01 --build-server`.
- The players ran on this PC. The scratch stack ran on the shared AWS VM from the scratch clone `rpg-mmo-server-s01` (in the VM user home), a plain local clone detached at server 763e2c15 with `.env` from `.env.example`.
- One temp SG rule was opened for udp 9300 on the operator /32 and revoked by id after each attempt.

| Attempt | Run | Candidate | Result | Cause |
|---|---|---|---|---|
| 1 | 20261224T215210Z-S01-0zp2 | a44fe30 | INCONCLUSIVE | environment: the live dir's deploy `.env` turns on the Nakama TLS hop, and testlab's http readiness probe got 400 |
| 2 | 20261224T215827Z-S01-ckyq | a44fe30 | INCONCLUSIVE | environment: the scratch volumes left by attempt 1 held other credentials, so postgres-game-roles exited 1. The integrator removed the volumes its own run had created |
| 3 | 20261224T215955Z-S01-00sy | a44fe30 | FAIL (12/1) | candidate: `logs_clean`, the missing `game` session variable (see History) |
| 4 | 20261224T222017Z-S01-ynvw | 4594434 | **PASS (13/0)** | - |

Attempt 4 assertions:
- in_world 3/3; identities 3 distinct Nakama users; one_server (one address); players_online 3.
- redis: 3 session keys and 1 map member; completed 3/3.
- **logs_clean 0 exceptions**: no `missing required 'game'` line in any player log.
- snapshots 15.0 Hz, max gap 76.1 ms; kcp 0 dropped, 0 closed, 0 rejected.
- tick min 59.99 Hz; snapshot_order 0 backward and 0 duplicate; spawn_overlap 0.
- Provenance PASS: server 763e2c15, player built from 45944341a6 with CUVARA_TESTLAB.
- Qualified by host CPU load: 85 % at start and 69 % at end, because other lanes shared this PC. The host guard did not fire.

Teardown after every attempt:
- `stack.sh --scratch down` exit 0, and 0 scratch containers left.
- The temp rule was revoked by id, and 0 `temp-s01` rules remain.
- The pre-existing tcp 22 rule and the g1-r3 rule were not touched. No local players are left.
- The scratch clone and its current scratch volumes are kept as a shared S01 checkout, at the run lead's request.

## Edge and failure cases
- A missing, empty or present `game` session variable: the three new `SocialServiceTests` cases and `ResolveGameIdFallsBackToDefault` pass. The S01 players send no `game` variable, and in attempt 4 they logged no exception.
- Unity import noise: the QA runs and the player build rewrote editor-generated files in the worktree. These were Settings assets, GraphicsSettings, two PenpotTest SDF fonts and com.gdk.core `.meta` importer flags. Each time they were restored to the committed state, and the worktree is clean at the report commit.

## NOT_RUN
- Runtime load of the `Social/Social*` Addressables in a player - needs a player and an Addressables content build.

## Findings
- Assets/AddressableAssetsData/AssetGroups/Default Local Group.asset:43 nit (carried over from the client-social verify) - the social UXML are addressable while they sit under `Resources/`, so they ship twice. Fix later.
- BuildConfig/cloud-test.json backend.expectedSglId is stale: it is behind sgl-v0.14.0. It is out of scope and is a follow-up.
- testlab (rpg-factory) follow-up - in external mode:
  - a remote `.env` with the Nakama TLS hop turned on makes the http readiness probe fail with 400;
  - scratch volumes survive `stack.sh --scratch down` and then break a run that uses another `.env`.

  Both are recorded in the plan follow-ups.

## Gate
Command: `factory-pipeline.py gate <plan s9-social-client.plan.json>`   (with `--allow-same-model`, a parent decision)   Result: NOT READY. Every remaining blocker was accepted as known by the run lead:
- `integration tree ... IndieRPGMMOAdventure has uncommitted changes`. This is the owner's Unity editor baseline in the main checkout; the integration ran from the clean worktree.
- `fast checks not PASS on the integrated tree: package-pins STALE`. The main-checkout evidence is stale, while the worktree run at 4594434 is PASS.
- `client-pin-bump: QA ran on 272a379983, which does not contain the reviewed commit 45944341a6`. This is the serial-task defect: two no-worktree tasks share CHANGELOG.md.
- `client-social: qa verdict is STALE` (plan edited for the ADR-33 fix) and `client-social: review is STALE - owned paths changed after 45944341a6: docs/plans/s9-social-client/report.md`. Both are bookkeeping after the plan edit and this report commit.
- Notes:
  - `QA at 45944341a6 covers HEAD`, because only run lead files changed since.
  - The reviews of both tasks are SAME_MODEL (claude), accepted by the parent.
- Commands the gate printed: not used. The run lead's manual spec pushes the topic as a fast-forward and opens the PR itself.

## PR
- URL: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/197
- Title: feat(social): S9 social client wiring and pins (netcode v0.56.0, sgl-v0.14.0)
- Base: develop   Head: feat/social/s9-social-client

## CI
Command: `gh pr checks 197 --watch`
Final state: recorded in the integrator report sent to the run lead (the CI for this report commit runs after this file is pushed)

## Cost
- Sessions: run lead, client-pin-bump lead, client-social lead plus 3 subtask implementers and fix rounds, the ADR-33 fix (codex), cross-model reviews (claude and codex), QA sessions, and this integrator.
- Models: implement claude-sonnet-5-5 / gpt-6.1-sol; review claude and codex; integrator claude-opus-5-5.
- Tokens: not recorded

VERDICT: PASS

🤖 Generated with [Claude Code](https://claude.com/claude-code)
