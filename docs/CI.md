# CI

How continuous integration runs in this repository, which workflow owns the real Unity test gate, and how to read or reproduce a test result.

## Workflows

| Workflow | Check names it reports | Purpose |
|---|---|---|
| `.github/workflows/01-ci.yml` (`CI / Validate & Test`) | `CI / Resolve Build Config`, `CI / Validate Unity Project`, `CI / Validate Unity License`, `CI / Unity Tests / All`, `CI / Quality Gate`, `CI / Final Report` | **The real merge gate.** Calls `unity-pipeline.yml@v7.6.0` of `unity-build-workflows` (an exact tag, see "Toolkit pin"). Runs the EditMode and PlayMode suites. Builds no player. |
| `.github/workflows/01-ci-docs.yml` (`CI / Validate & Test (docs)`) | the same six names | **A shim, not a test run.** Posts each required context as an `echo` no-op so that a docs-only PR is not blocked. |
| `10-build-development.yml`, `11-build-release.yml` | n/a | Dispatch-only player builds. Not part of the merge gate. |

## Triggers of `01-ci.yml`

- `push` and `pull_request` on `develop`, `staging` and `release-*`, except when the change touches only `**.md`, `docs/**`, `LICENSE` or `.gitignore` (`paths-ignore`).
- `workflow_dispatch`, with no inputs, runs the suite by hand (see "Dispatching the suite by hand").

## The docs shim and its same-name caveat

Six checks of `01-ci.yml` are required by the branch protection on `develop`. A required check that never runs stays pending, so a docs-only PR would block forever. `01-ci-docs.yml` triggers on exactly the paths that `01-ci.yml` ignores and posts the six names as successful no-ops.

Consequence: a green `CI / Unity Tests / All` that finishes in about 2 seconds is the shim. It ran no test.

On a mixed PR (docs and code) both workflows run and post the same context names. GitHub keeps the last status. The real workflow takes minutes and the shim takes seconds, so the real result arrives last and wins. This is ordering, not a guarantee. When in doubt, open the run of `CI / Validate & Test` (not `(docs)`).

Keep the `paths` list of `01-ci-docs.yml` in sync with the `paths-ignore` list of `01-ci.yml`.

## Where the real test count is

1. Open the Actions run named **`CI / Validate & Test`** (not `(docs)`).
2. Open the job **`CI / Unity Tests / All`**.
3. Search the log for `<test-run`. The `game-ci/unity-test-runner` container prints one result line per platform: EditMode first, then PlayMode. Each line carries `total`, `passed`, `failed`, `inconclusive` and `duration`.

The run uses the filter `-testCategory !LiveBackend`: tests that need a live backend are excluded from CI.

`test-mode` defaults to `All` (EditMode and PlayMode). A full run takes about 14 minutes.

## Running the suite on a topic branch

A topic branch proves its tests through its pull request to `develop`: the `pull_request` run of `01-ci.yml` runs EditMode and PlayMode. A push to a feature branch resolves flow `none` and runs no tests.

## Dispatching the suite by hand

`01-ci.yml` has a `workflow_dispatch` trigger with no inputs. The caller passes platform `None` and `run-tests: true`, so a dispatched run validates the project and the licence, runs the EditMode and PlayMode suites, and builds no player:

```bash
gh workflow run 01-ci.yml --ref <branch>
```

Toolkit v7.6.0's `resolve_build_flow.sh` accepts platform `None` on `workflow_dispatch`. Before that support was added, the first attempt (run `51687404168`, `--ref feat/client/s14-client-mvp`) failed in `CI / Select Environment` with `Unknown platform 'None'`, and the trigger was reverted until the toolkit was fixed.

A dispatched run passes `environment: cloud-test` (push and `pull_request` runs pass `production`, the toolkit default, and the toolkit ignores the input there because it derives the environment from the branch). Reason: with no `environment`, the toolkit defaults to `production`, and the `production` GitHub Environment accepts deployments only from `main` and `release-*` (`development` only from `develop`, `staging` only from `staging`), so a dispatch from a topic branch is rejected in Resolve Build Config. `cloud-test` is the only Environment with no branch policy and no protection rules. All secrets (`UNITY_LICENSE`, `DISCORD_WEBHOOK_URL`) are repository-level and every Environment holds none, so nothing is lost. With platform `None` no player is built, so `BuildConfig/cloud-test.json` (placeholder host) is never read for a build and the placeholder-host check of `BackendProfileBaker` does not run.

`01-ci-docs.yml` has no dispatch trigger and must not gain one: it is only a shim for docs-only PRs. The concurrency group of `01-ci.yml` contains `github.event_name`, so a dispatched run does not cancel a `push` or `pull_request` run of the same ref.

## Toolkit pin

Every caller of `unity-build-workflows` is pinned to the exact tag `v7.6.0`, in the `uses:` line and in `toolkit-ref:`. The `unity-build-workflows` submodule gitlink points to the same peeled commit (`6e135233e0c0b52ea30ee6d9d1af761ace95fd6a`). The moving major tag `@v7` is not relied on, so an upstream release cannot change client CI without a client PR. The two licence callers (`generate-license.yml`, `license-check.yml`) stay on `@main`.

The UPM half `com.company.build-pipeline` stays at package 2.5.0 (`#v7.5.0`) in `Packages/manifest.json` and `Packages/packages-lock.json`: v7.6.0 did not change the package. The workflow installs its own copy of the package as an embedded copy for each build.

Move the tag in all places together: every `uses:` line, every `toolkit-ref:`, and the gitlink.

**Pin guard:** `.github/workflows/update-submodule.yml` is a read-only guard, not an updater. It fails when the callers' `@tag`, `toolkit-ref` and the `unity-build-workflows` gitlink do not name the same tag, and it writes nothing. The workflows themselves run the tag named in the callers, not the gitlink. See [BUILDS.md, "Toolkit pin guard"](BUILDS.md#toolkit-pin-guard).

## Evidence

Develop run `51678482983` (`CI / Validate & Test`):

- EditMode: total=3112, passed=3112, duration about 49 s.
- PlayMode: total=526, passed=520, inconclusive=6.
- Job `CI / Unity Tests / All`: 837 s.

Pull request run `51678214664` (`feat/social/s9-social-client` to `develop`): job `CI / Unity Tests / All` (823 s). EditMode total=3112, passed=3112, failed=0. PlayMode total=526, passed=520, inconclusive=6, 180 s. The same commit also carried the docs shim check from run `51678213686` (2 s).

The 2 s check seen on documentation PRs is run `51678213686` of `CI / Validate & Test (docs)`, the shim.
