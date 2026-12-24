BLOCKED: integration QA FAIL - S01 player boot smoke logs_clean (15x `Nakama session is missing required 'game' variable (ADR-33)` from SocialService.ConnectCoreAsync); draft PR https://github.com/Cuvara/IndieRPGMMOAdventure/pull/197, CI: 14 checks pass, 1 (CI / Unity Tests / All, run 51674336842) still running

# Run report - s9-social-client / client (integration)

Candidate SHA: a44fe308c6210db108971153842dead09010a680   (`git rev-parse HEAD` in the QA tree: a44fe308c6210db108971153842dead09010a680 - equal)
QA agent: claude   Implementers: client-pin-bump: claude (sonnet); client-social: codex (gpt-6.1-sol; the social-docs subtask claude sonnet)
Tree: clean detached worktree C:\Workspaces\UnityIndie\int-s9-social-client at the candidate. The run lead created it, its Library was seeded from the main checkout, and its submodules were initialised at the recorded pointers.

This PR delivers the S9 epic F client legs:
- It moves the pins to com.cuvara.netcode v0.56.0 and com.rpgmmo.shared-gamelogic sgl-v0.14.0. The higher SGL tag came from the develop merge; the branch's own sgl-v0.13.0 move was dropped. com.cuvara.uitoolkit stays at v0.12.0 and com.cuvara.dots stays unchanged.
- It resyncs the DOTS Sample to Netcode v0.56.0.
- It wires the social client: the Netcode social Nakama client, the SGL chat filter, match entry, and the chat, friends and guild MVVM screens with their scene driver.

## Acceptance criteria
| Task | Criterion | State | Evidence |
|---|---|---|---|
| client-pin-bump | Pins point at the released tags | PASS | The manifest and the lock both pin netcode `#v0.56.0`, which `ls-remote` resolves to `v0.56.0^{}` = 5f6033d0. `.sample-source` has `version=v0.56.0 commit=5f6033d0`. SGL is pinned at `#sgl-v0.14.0`, and that tag exists on Cuvara/rpg-mmo-server |
| client-pin-bump | Unity EditMode run green (unity-test resource) | PASS | Full Assets/Tests/Editor run: 594 total, 594 passed, 0 failed, 0 skipped |
| client-pin-bump, client-social | No Packages/com.gdk.* change | PASS | `git diff --stat origin/develop HEAD -- Packages/com.gdk.core Packages/com.gdk.3rd` prints nothing |
| client-social | EditMode tests green | PASS | Social filter: 53 total, 53 passed, 0 failed |
| client-social | S01 player boot smoke passes | FAIL | Run 20261224T215955Z-S01-00sy: RESULT FAIL, 12 pass, 1 fail (`logs_clean`: 15 exceptions, 5 per client), 0 inconclusive, 2 info (see S01) |

## Checks
`run-checks.py --repo client --paths <84 branch-diff files> --tier fast`, run in the worktree. Evidence: `evidence/ee8bb0b032b6/runs/client-20261225T044156-25648-3cfc1591.json`.
| Tier | Check | State | Evidence |
|---|---|---|---|
| fast | client.dots-sample/package-pins | PASS | exit 0 |
| fast | client.packages/package-pins | PASS | exit 0 (output shared with the check above) |
| fast | runner/canonical-checkout-guard | PASS | canonical checkout unchanged |
| unity-test | EditMode full (`-runTests -testPlatform EditMode -assemblyNames 'NDC.Tests.Editor;NDC.Tests.Editor.Social'`) | PASS | total 594, passed 594, failed 0, skipped 0; `Exiting with code 0`; `error CS` 0 |
| unity-test | EditMode Social (`-testFilter 'Tests.Editor.Social;ContainerResolutionTests'`) | PASS | total 53, passed 53, failed 0, skipped 0; `Exiting with code 0`; `error CS` 0 |
| external | ci-package-pins, unity-test-runner, ci-unity, ci-uxml-drift, unity-editor | HUMAN_REQUIRED | CI on this PR (see CI) |
| external | S01 player boot smoke | FAIL | 12 pass, 1 fail (`logs_clean`); see S01 |

Both Unity runs used Unity 6000.6.7f1 in batchmode with CI=true and UNITY_MCP_KEEP_CONNECTED=false. They held the machine-wide unity-test lock from 21:43:29Z until both Unity processes had exited, at 21:47Z. Free RAM was 13.8 GB at start.

## Regressions
- The full NDC.Tests.Editor + NDC.Tests.Editor.Social run is 594/594, the same count as the client-social QA at 0c134a9.
- Package testables (dots, netcode, uitoolkit) were not run here. They are outside the client's owned suites, and CI covers them.

Failing at base: none measured
Fixed: none

## Edge and failure cases
- Unity import noise. The QA runs rewrote two `Assets/UI/PenpotTest/Fonts/*SDF.asset` files and the importer flags of the com.gdk.core `.meta` files in the worktree. These are the same editor artefacts that the main checkout carries. Both were restored to the committed state, and the worktree is clean before the report commit.
- Player provenance. testlab records the S01 player as built from 0c134a9d32, plus the main checkout's uncommitted editor noise (CUVARA_TESTLAB define). a44fe30 adds only a CHANGELOG line, so the player still matches the candidate's code.

## S01 player boot smoke
Command: `testlab.py --config <integration>/testlab.config.json --stack-mode external --stack-forward gateway,nakama --stack-port REDIS_PORT=7399 run S01 --build-server`. The players ran on this PC. The scratch stack ran on the shared AWS VM, and one temp SG rule was opened for udp 9300 on the operator /32.

- Attempt 1 (20261224T215210Z-S01-0zp2) was INCONCLUSIVE, an environment fault. The remote dir's deploy `.env` turns on the Nakama TLS hop, and testlab's http readiness probe got 400 from it. No player started.
- Attempt 2 (20261224T215827Z-S01-ckyq) was INCONCLUSIVE, also an environment fault. It ran against a scratch clone `/home/ubuntu/rpg-mmo-server-s01` at 763e2c15, which has no live `.env`. postgres-game-roles exited 1 because attempt 1 had left scratch volumes with other credentials. The integrator removed those volumes, which its own run had created.
- **Attempt 3 (20261224T215955Z-S01-00sy): RESULT FAIL, 12 pass, 1 fail, 0 inconclusive, 2 info.** Provenance PASS: server 763e2c15, player built from 0c134a9 with CUVARA_TESTLAB.
  - Passing assertions:
    - in_world 3/3; identities 3 distinct Nakama users; one_server; players_online 3.
    - redis: 3 session keys and 1 map member; completed 3/3.
    - snapshots 15.0 Hz with max gap 102.6 ms; kcp 0 dropped, closed or rejected.
    - tick min 59.98 Hz; snapshot_order 0 backward and 0 duplicate; spawn_overlap 0.
  - **FAIL `logs_clean`: 15 exceptions, 5 per client.** Each one is `InvalidOperationException: Nakama session is missing required 'game' variable (ADR-33).` at `Scripts.Nakama.Social.SocialService.ConnectCoreAsync`, which `WatchSessionAsync` logs on every 5 s retry.
  - The host was qualified by CPU load: 71 % at start and 91 % at end. The host guard did not fire.
- Teardown: `stack.sh --scratch down` exit 0, 0 scratch containers left, and the temp rule was revoked by id. The scratch clone is kept as a shared S01 checkout.

## NOT_RUN
- Runtime load of the `Social/Social*` Addressables in a player - needs a player and an Addressables content build.

## Findings
- Assets/Scripts/Nakama/Social/SocialService.cs:162 important - `ConnectCoreAsync` requires the `game` Nakama session variable, and no client login path sends one. ADR-33 says "absent means the default game": a missing session var reads as `DefaultGameID` (`cuvara`). In every real player the social client therefore never connects, and it logs an exception every 5 s (S01 `logs_clean` FAIL). `SocialSceneDriver.cs:127` reads the same var and gets null. Expected fix: fall back to `DefaultGameID` when the var is absent (or send `game` in the authenticate vars), and stop logging it as an exception on every retry; then rebuild the testlab player and re-run S01.
- Assets/AddressableAssetsData/AssetGroups/Default Local Group.asset:43 nit (carried over from the client-social verify) - the social UXML are addressable while they sit under `Resources/`, so they ship twice. Fix later.
- BuildConfig/cloud-test.json backend.expectedSglId is stale: it is behind sgl-v0.14.0. It is out of scope and is a follow-up.

## Gate
Command: `factory-pipeline.py gate C:\Users\duycu\.claude\plans\s9-social-client.plan.json`   Result: NOT READY
- Blockers:
  - `integration tree C:/Workspaces/UnityIndie/IndieRPGMMOAdventure has uncommitted changes`. This is known: it is the owner's Unity editor baseline in the main checkout, and the integration ran from the clean worktree.
  - `fast checks not PASS on the integrated tree: package-pins STALE`. This is known: the main-checkout evidence is stale, the worktree run is PASS, and the netcode v0.57.0 / dots v0.35.1 move belongs to the later s14-client-mvp task.
  - `client-pin-bump: QA ran on 272a379983, which does not contain the reviewed commit a44fe308c6`. This is the known pipeline defect with two serial tasks in a no-worktree repo that share CHANGELOG.md, and it is a follow-up.
  - `integration:client: no qa verdict`. The verdict, recorded after this run, is FAIL.
- Commands the gate printed: not printed - NOT READY. The run lead decided to push the topic as a fast-forward and to open this PR as a draft while S01 is pending.

## PR
- URL: https://github.com/Cuvara/IndieRPGMMOAdventure/pull/197 (draft; not to be marked ready until S01 passes)
- Title: feat(social): S9 social client wiring and pins (netcode v0.56.0, sgl-v0.14.0)
- Base: develop   Head: feat/social/s9-social-client

## CI
Command: `gh pr checks <pr> --watch`
Final state: see `gh pr checks 197`; green at the time of writing apart from jobs still running

## Cost
- Sessions: run lead, client-pin-bump lead, client-social lead plus 3 subtask implementers and fix rounds, cross-model reviews (claude and codex), QA sessions, and this integrator.
- Models: implement claude-sonnet-5-5 / gpt-6.1-sol; review claude and codex; integrator claude-opus-5-5.
- Tokens: not recorded

VERDICT: FAIL

🤖 Generated with [Claude Code](https://claude.com/claude-code)
