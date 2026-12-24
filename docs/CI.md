# CI

How continuous integration runs in this repository, which workflow owns the real Unity test gate, and how to read or reproduce a test result.

## Workflows

| Workflow | Check names it reports | Purpose |
|---|---|---|
| `.github/workflows/01-ci.yml` (`CI / Validate & Test`) | `CI / Resolve Build Config`, `CI / Validate Unity Project`, `CI / Validate Unity License`, `CI / Unity Tests / All`, `CI / Quality Gate`, `CI / Final Report` | **The real merge gate.** Calls `unity-pipeline.yml@v7` of `unity-build-workflows`. Runs the EditMode and PlayMode suites. Builds no player. |
| `.github/workflows/01-ci-docs.yml` (`CI / Validate & Test (docs)`) | the same six names | **A shim, not a test run.** Posts each required context as an `echo` no-op so that a docs-only PR is not blocked. |
| `10-build-development.yml`, `11-build-release.yml` | n/a | Dispatch-only player builds. Not part of the merge gate. |

## Triggers of `01-ci.yml`

- `push` and `pull_request` on `develop`, `staging` and `release-*`, except when the change touches only `**.md`, `docs/**`, `LICENSE` or `.gitignore` (`paths-ignore`).
There is no `workflow_dispatch` trigger, on purpose (see below).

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

There is no manual dispatch of the real suite. A `workflow_dispatch` trigger on `01-ci.yml` was tried and reverted. Proof run `51687404168` (`gh workflow run 01-ci.yml --ref feat/client/s14-client-mvp`) failed in `CI / Select Environment`:

```
[ERROR] resolve-build-flow: Unknown platform 'None'. Valid: Android, iOS, WebGL, Windows, Linux, Linux Server, Desktop, All.
```

The toolkit (`unity-build-workflows`, `scripts/common/resolve_build_flow.sh`, `workflow_dispatch` branch) requires a real platform for a manual run, so a dispatched `01-ci.yml` would build a player.

**HUMAN_REQUIRED (upstream):** `unity-build-workflows` must accept platform `None` (tests only, no player) in its `workflow_dispatch` flow before a test-only dispatch is possible. Do not edit the submodule from this repository.

## Evidence

Develop run `51678482983` (`CI / Validate & Test`):

- EditMode: total=3112, passed=3112, duration about 49 s.
- PlayMode: total=526, passed=520, inconclusive=6.
- Job `CI / Unity Tests / All`: 837 s.

Pull request run `51678214664` (`feat/social/s9-social-client` to `develop`): job `CI / Unity Tests / All` (823 s). EditMode total=3112, passed=3112, failed=0. PlayMode total=526, passed=520, inconclusive=6, 180 s. The same commit also carried the docs shim check from run `51678213686` (2 s).

The 2 s check seen on documentation PRs is run `51678213686` of `CI / Validate & Test (docs)`, the shim.
