# CI notes: Unity 6000.3.9f1 → 6000.6.7f1 (owner steps)

Plan `unity-6000-6`, task `client-6000-6`. Checked 2026-11-30. Every check was read-only: repo
files, `git ls-remote`, `gh api` reads and the public Docker Hub API. Nothing here was run in CI,
and no workflow, variable or secret was changed.

**Which toolkit actually runs.** The client's entry workflows call
`Cuvara/unity-build-workflows/...@v7` (`01-ci.yml:42`, `10-build-development.yml:126`,
`11-build-release.yml:124`). Today the remote tag `v7` resolves to **v7.1.1** (`b8c2fd9`), not
to the submodule's v7.0.3 (`734f4fa`). `generate-license.yml:8` and `license-check.yml:15` call
`@main` (`bae6521`). Every check below was run against v7.1.1 and main. For each line cited, the
two give the same result as the submodule. Line numbers are v7.1.1's, with the submodule's in
brackets where they differ.

## Owner steps

### 1. Set the repo variable `UNITY_VERSION` to `6000.6.7f1`, when the PR is ready

The variable is optional, but if it is set it must equal `ProjectVersion.txt`. Today it holds
`6000.3.9f1`, so every toolkit run fails once `ProjectVersion.txt` moves:

- `unity-pipeline.yml:507` compares the `UNITY_VERSION` variable or the dispatch input with
  `m_EditorVersion` in `ProjectSettings/ProjectVersion.txt`. On a mismatch it exits 1 with
  `Unity version mismatch ... ProjectVersion.txt is the source of truth`.
- `reusable-build-platform.yml:887` [869] and `reusable-unity-tests.yml:477` [458] refuse the
  same mismatch again in the build and test jobs.

The client's own `game-ci` workflows do **not** check this. `30-content-build.yml:166`
(`vars.UNITY_VERSION || 'auto'`) and `gameci-baseline.yml:58` (`vars.UNITY_VERSION`) pass the
variable straight to `game-ci/unity-builder`. With a stale value they would pull the 6000.3.9f1
image and fail on the project, not report a version mismatch. That is one more reason to set the
variable in the same step as merging the `ProjectVersion.txt` change.

Alternative: delete the variable. `unity-pipeline` then uses `ProjectVersion.txt`, and
`30-content-build.yml` falls back to `auto`. But `gameci-baseline.yml:58` and both licence
workflows need a value, so setting the variable is the simpler path.

### 2. Rotate the licence (`UNITY_LICENSE_VERSION`)

- `license-rotation.yml:115` compares `UNITY_LICENSE_VERSION` (the org variable, falling back
  to the repo variable) with `UNITY_VERSION` as an exact string. On a mismatch, `:143` dispatches
  `unity-generate-license.yml` on the toolkit's `main` with `secret-scope=org`. The check runs
  weekly (`:45`, Monday 06:00 UTC) and can also be started by hand.
- `unity-generate-license.yml:214` (org scope) or `:219` (repo scope) then sets `UNITY_LICENSE`
  and `UNITY_LICENSE_VERSION=<version>`.

The owner either approves or watches the rotation-triggered run once `UNITY_VERSION` is
`6000.6.7f1`, or dispatches the client's `generate-license.yml` by hand. Either way, confirm
afterwards that `UNITY_LICENSE_VERSION` reads `6000.6.7f1`.

**UNVERIFIED:** `unity-generate-license.yml:96` starts the editor with a plain `docker run`, with
no `--shm-size`. Unity 6.6+ asks for 1 GiB of shared memory when the editor runs (see step 4).
Whether `-createManualActivationFile` hits that limit was not tested. If licence generation fails
with `Insufficient shared memory available`, that is the cause, and the fix belongs in the
toolkit (reported follow-up; not edited here).

### 3. Docker images: all tags the client CI uses exist for 6000.6.7f1

Checked with `GET hub.docker.com/v2/repositories/unityci/editor/tags?name=6000.6.7f1` (114 tags,
two pages).

| Used by | Tag pattern | 6000.6.7f1 tag | Status |
|---|---|---|---|
| Owner-listed images | `ubuntu-6000.6.7f1-{base,android,webgl,linux-il2cpp,windows-mono}-4.0.0` | all five present (pushed 2026-11-17) | **verified** |
| `reusable-build-platform.yml:1234` [1216], Windows-runner docker lane (`Android`, `WebGL`, `Linux64`, `LinuxServer`) | `ubuntu-$unityVersion-$variant-3`, variant `android`/`webgl`/`linux-il2cpp` | `ubuntu-6000.6.7f1-android-3`, `-webgl-3`, `-linux-il2cpp-3` present (2026-10-21) | **verified** |
| `unity-generate-license.yml:78-79` | `ubuntu-$UNITY_VERSION-linux-il2cpp-{3,1}`, first pull wins | `ubuntu-6000.6.7f1-linux-il2cpp-3` present | **verified** |
| `reusable-unity-tests.yml` test image: `.github/docker/unity-test/Dockerfile:2` | `FROM unityci/editor:ubuntu-${UNITY_VERSION}-linux-il2cpp-3` | present | **verified** |
| `game-ci/unity-builder` and `unity-test-runner` (their own image resolution) | the action chooses the tag | `-3` and `-4` lines both exist for every ubuntu variant | tags present. Which tag the actions pick was **not** traced |

The `-3` suffix is the older image line (3.2.2) and `-4` is the newer one (4.0.0). Both exist for
6000.6.7f1, so nothing has to move to `-4` for this upgrade.

### 4. Shared memory for Unity 6.6+ in the `game-ci` actions

Unity 6.6+ asks for 1 GiB of `/dev/shm`. Docker's default is 64 MB.

- **`game-ci/unity-test-runner@v4.3.2`** (`reusable-unity-tests.yml:396`, `:422`; tag at
  `fa6ced2`) passes `--shm-size=1025m` in both docker commands of `dist/index.js` (`:225`,
  `:266`). **Verified.**
- **`game-ci/unity-builder@v5`**, used by the toolkit (`reusable-build-platform.yml:1009`,
  `:1132`, `:1170`). `v5` currently resolves to `adaf7cd` = **v5.0.1** (2026-09-01). Its release
  notes are titled "Fixes Unity 6.6+ builds failing with 'Insufficient shared memory available'".
  The source at that commit gives `dockerShmSize` a default of `'1025m'` (`src/model/input.ts:252`
  and the built `dist/index.js:1360`) and emits `--shm-size=` on both the Linux and the Windows
  docker command (`src/model/docker.ts:103`, `:154`). An empty `action.yml` input falls through
  to the `1025m` default. **Verified.**
- **`game-ci/unity-builder@v4`**, used by the client's `30-content-build.yml:159` and
  `gameci-baseline.yml:51`. `v4` currently resolves to `4423ee7` = **v4.8.2** (2026-09-01), the
  same fix backported (`input.ts:251`, `dist/index.js:7115`, `docker.ts:93`, `:143`).
  **Verified.** v4.8.1 and older do not pass the flag.
- Caveat: `@v4` and `@v5` are floating major tags. They give 1 GiB **today** because they point at
  the fixed releases. The toolkit already learned what a moving major tag costs: `unity-test-runner`
  `v4` moved to a rewrite, see the comment above `reusable-unity-tests.yml:396`. Pinning
  `@v4.8.2` / `@v5.0.1` would freeze the fix. That is a follow-up for the owner, not a blocker.
- **Toolkit gap, UNVERIFIED in CI:** the Windows-runner docker lane (`reusable-build-platform.yml`
  step "Build with Docker (Windows, native docker run)", `docker run` at `:1268` [1250]) passes
  **no** `--shm-size`. A `build-engine=docker` build on a Windows self-hosted runner would
  therefore probably fail on 6000.6.7f1 with `Insufficient shared memory available`. The
  GitHub-hosted docker lane is not affected, because it goes through `unity-builder@v5`. Reported
  as a toolkit follow-up; not edited.

### 5. `unity-build-workflows` submodule: no move needed

The submodule sits at `734f4fa` = v7.0.3. CI does not use it: the entry workflows resolve `@v7`
(v7.1.1) and `@main` remotely (see the top of this file). Every version check, image pattern and
action pin above is identical in v7.0.3, v7.1.1 and main, except for line numbers. None of the
checks needs a toolkit change before 6000.6.7f1 can build. The two gaps found (step 2 licence
`docker run`, step 4 Windows docker lane) are missing in v7.1.1 and main too, so moving the
submodule would not fix them. **No submodule move.**

## Reported follow-ups (not edited, outside this task's paths)

1. Toolkit: add `--shm-size=1025m` to the Windows-runner `docker run` lane, and probably to the
   `docker run` in `unity-generate-license.yml`.
2. Client workflows `30-content-build.yml` / `gameci-baseline.yml`: consider pinning
   `game-ci/unity-builder@v4.8.2` (or moving to `@v5.0.1`, which the toolkit already uses)
   instead of the floating `@v4`.
3. The workspace-level `C:\Workspaces\UnityIndie\CLAUDE.md` still names the client as
   "Unity 6 (6000.3.9f1)". That file is outside this repo.
