# Remote Addressables content build (ADR-34 decision 11)

`.github/workflows/30-content-build.yml` builds the client's **remote Addressables content** and can
publish it to S3-compatible object storage (MinIO) under `content/<game>/<content version>/`. The same
version folder carries a `manifest.json` that lists every addressable key with its labels. The Studio
Hub reads that file to offer visual keys (`StudioHub/modules/integration-object-storage`).

A human dispatches the workflow and decides whether to publish. Nothing builds or publishes content on
push or PR.

| Piece | Where |
|---|---|
| Workflow | `.github/workflows/30-content-build.yml` |
| Editor entry point | `Cuvara.ContentBuild.ContentBuildRunner.Run` (`Assets/Editor/ContentBuild/ContentBuildRunner.cs`) |
| Manifest writer | `Cuvara.ContentBuild.ContentManifestWriter` (pure, no Addressables types in its API) |
| Addressables adapter | `Cuvara.ContentBuild.ContentManifestAdapter` (collects every entry of every group) |
| Assemblies | `Cuvara.ContentBuild.Editor`, tests `Cuvara.ContentBuild.Tests.Editor` (both Editor-only) |
| Storage contract | `rpg-mmo-server/backend/deploy/docs/OBJECT-STORAGE.md` |
| Hub reader | `StudioHub/modules/integration-object-storage/src/manifest.ts` |
| Remote Addressables setup | [`docs/ECONOMY.md`](ECONOMY.md) §"Remote Addressables: visual keys and the placeholder" |

## What it builds

One run builds **one content version for one Unity build target**:

- **mode `new`** runs `AddressableAssetSettings.BuildPlayerContent`, which is a full content build. Its
  `addressables_content_state.bin` becomes the base state for later updates.
- **mode `update`** runs `ContentUpdateScript.BuildContentUpdate` against the state file of a version
  that is already published. See [New versus update](#new-versus-update).

In both modes the runner sets the active profile's `RemoteBuildPath` and `RemoteLoadPath` **in memory for
this build only**. `RemoteBuildPath` becomes the output folder and `RemoteLoadPath` becomes the version's
public URL. Both values are restored afterwards (in a `finally`), and the runner itself never saves the
settings asset. In CI the checkout is thrown away. After a **local** run, check `git status` under
`Assets/AddressableAssetsData/` and discard any profile change the Addressables build may have written
to disk. Committed profile values belong to the HUMAN_REQUIRED setup, not to a content build.

The manifest lists **every** addressable key in **every** group, local and remote, including folder
sub-entries. The hub uses all of them as visual keys.

## Bucket layout

```
content/<game>/<version>/manifest.json                                 # read by the hub; one per version, platform-independent
content/<game>/<version>/<BuildTarget>/<remote catalog + bundles>        # RemoteBuildPath output for that target
content/<game>/<version>/<BuildTarget>/addressables_content_state.bin    # base state, kept for content updates
```

- `<BuildTarget>` is Unity's `EditorUserBuildSettings.activeBuildTarget` name: `Android`,
  `StandaloneWindows64`, `StandaloneLinux64` or `WebGL`.
- The build's `RemoteLoadPath` is `<ASSET_PUBLIC_BASE_URL>/content/<game>/<version>/<BuildTarget>`.
  `ASSET_PUBLIC_BASE_URL` already includes the bucket, as in OBJECT-STORAGE.md.
- **The state file sits under the public `content/` prefix on purpose.** It holds asset GUIDs, bundle
  names and hashes, and no secrets or credentials. A later update run downloads it over the public URL.
- One version can hold several targets. Build each one in a separate dispatch from the **same commit**:
  each target folder must be new, and `manifest.json` must come out byte-identical (see
  [Publish rules](#publish-rules)).

The workflow's Actions artifact `content-build` (retention 90 days) has the same shape without the
`content/<game>/<version>/` prefix: `manifest.json` and `<BuildTarget>/…`.

## Manifest format

This is the format `readContentManifest` in the hub parses (`manifest.ts`, schema
`cuvara.addressables-manifest/1`):

```json
{"schema":"cuvara.addressables-manifest/1","game":"cuvara","contentVersion":"2026.12.01-1","keys":[{"key":"items/potion","labels":["consumable","item"]},{"key":"visual-placeholder","labels":[]}]}
```

| Field | Rule (hub) | What the writer does |
|---|---|---|
| `schema` | literal `cuvara.addressables-manifest/1` | always writes it |
| `game` | `^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$`, length 2..64, must equal the requested game | validates it and refuses an invalid slug |
| `contentVersion` | `^[A-Za-z0-9][A-Za-z0-9._-]*$`, length 1..128, no `..`, must equal the requested version | validates it and refuses an invalid version |
| `keys` | at most 20000 entries, **unique** `key` (a duplicate makes the hub refuse the whole file) | merges entries that share an address (label union), skips empty and whitespace-only addresses, sorts keys ordinally |
| `key` | length 1..256 | refuses a key over 256 characters |
| `labels` | at most 100 per key, each at most 256 characters | de-duplicates and sorts ordinally, and refuses more than 100 labels or one over 256 characters |
| file | GET is bounded to 1 MiB | refuses output over 1 MiB |

The output is **byte-stable**: the same input produces the same bytes, as compact JSON with standard
string escaping, UTF-8 without a BOM, and a single trailing `\n`. Unknown fields would be ignored by
the hub, but the writer emits none. Publishing depends on byte stability, because a second target of
the same version is compared byte for byte against the published manifest.

The hub reads the manifest with `contentVersion` taken from its environment configuration (or a request
override) and GETs exactly `content/<game>/<contentVersion>/manifest.json` with its own configured
storage credentials. Configure the hub's environment to the version you published.

## Inputs

### Workflow dispatch inputs

| Input | Values | Notes |
|---|---|---|
| `environment` | `development`, `staging`, `production` | the GitHub Environment both jobs run in, so secrets and variables resolve per environment |
| `game` | slug, default `cuvara` | hub slug rule above |
| `content-version` | version string | the **new** immutable version, using the hub rule above |
| `mode` | `new` (default), `update` | |
| `previous-content-version` | version string | required for `update`, must differ from `content-version`. The state file is read from this version's folder for the same target |
| `build-target` | `Android` (default), `StandaloneWindows64`, `StandaloneLinux64`, `WebGL` | |
| `publish` | boolean, default `false` | `false` builds and uploads the Actions artifact only. `true` also runs the publish job |

The `validate` job checks every input with the hub's rules before anything else runs. Runs that share a
game and version are serialised (`concurrency: content-<game>-<version>`, never cancelled).

### Editor entry point (local runs and CI)

`-executeMethod Cuvara.ContentBuild.ContentBuildRunner.Run`, with an environment variable as the fallback
for each flag:

| Flag | Fallback | Required | Meaning |
|---|---|---|---|
| `-contentGame <slug>` | `CONTENT_GAME` | yes | game slug |
| `-contentVersion <v>` | `CONTENT_VERSION` | yes | content version |
| `-contentMode new\|update` | `CONTENT_MODE` | no, default `new` | |
| `-contentStatePath <file>` | `CONTENT_STATE_PATH` | for `update` | the base `addressables_content_state.bin` (the previous version's copy) |
| `-contentLoadUrl <url>` | `CONTENT_LOAD_URL` | yes | becomes `RemoteLoadPath`, with any trailing `/` trimmed |
| `-contentOutput <dir>` | `CONTENT_OUTPUT` | yes | receives `manifest.json` and `<BuildTarget>/…` in the bucket layout |

The command-line value wins over the variable. A local build with nothing uploaded:

```bash
U="/mnt/c/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe"
"$U" -quit -batchmode -nographics -projectPath '<project>' -buildTarget Android \
  -executeMethod Cuvara.ContentBuild.ContentBuildRunner.Run \
  -contentGame cuvara -contentVersion local-1 \
  -contentLoadUrl http://127.0.0.1:9000/rpg-assets/content/cuvara/local-1/Android \
  -contentOutput '<project>\Builds\content' \
  -logFile '<project>\Builds\content-build.log'
```

Every log line starts with `[ContentBuild]`. Success logs `[ContentBuild] Build succeeded.` and exits 0.
Any failure logs one `[ContentBuild] <reason>` error and exits 1. Exit uses the same watchdog as
`AddressableBuilder`: batchmode can hang after `EditorApplication.Exit`, so after 30 s a background
thread forces the exit code.

## Secrets and variables (names only)

Set these on the GitHub Environment (`development`, `staging`, `production`) or at repository level. No
value appears in the workflow or in this document.

| Name | Kind | Job | Holds |
|---|---|---|---|
| `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` | secrets | build | the existing Unity licence secrets that `gameci-baseline.yml` and the toolkit use |
| `ASSET_PUBLIC_BASE_URL` | variable | build | public base URL of the bucket (it includes the bucket name). It becomes the `RemoteLoadPath` prefix, and update mode downloads the previous state from it. Must be `http(s)://…` with no query, fragment or whitespace |
| `UNITY_VERSION` | variable, optional | build | Unity version for GameCI. Default `auto` (from `ProjectSettings/ProjectVersion.txt`) |
| `CONTENT_STORAGE_ENDPOINT` | variable | publish | S3 API endpoint of the MinIO server (not the public URL) |
| `CONTENT_STORAGE_BUCKET` | variable, optional | publish | bucket, default `rpg-assets` |
| `CONTENT_STORAGE_ACCESS_KEY_ID` | secret | publish | the **MinIO uploader identity's access key**, the value deploy stores as `MINIO_UPLOAD_ACCESS_KEY` |
| `CONTENT_STORAGE_SECRET_ACCESS_KEY` | secret | publish | the **MinIO uploader identity's secret key**, the value deploy stores as `MINIO_UPLOAD_SECRET_KEY` |

The uploader identity may put, get and delete under `assets/*` and `content/*` and may list the bucket
(OBJECT-STORAGE.md). Do **not** use the MinIO root user or the hub's reader credentials here. Each job
checks the names it needs first and fails with `Missing secret or variable: <NAME>`. The workflow's
token is `permissions: contents: read`.

## New versus update

**New** produces a complete, self-contained version: catalog, every remote bundle and the base state
file.

**Update** builds a content update against a base state:

1. The workflow downloads
   `<ASSET_PUBLIC_BASE_URL>/content/<game>/<previous>/<BuildTarget>/addressables_content_state.bin` and
   fails if it is missing or empty.
2. `ContentUpdateScript.BuildContentUpdate` writes a **new catalog plus only the changed and new
   bundles** into the new version folder. Measured against Addressables 2.8: the new catalog keeps the
   **original load URL of every unchanged bundle**, which is the folder of the base `new` build that
   introduced it. Addressables writes no new state for an update.
3. The runner copies the **base** state file it was given into the new version's
   `<BuildTarget>/addressables_content_state.bin`. The next update can then take its state from the
   latest version, and the whole chain keeps comparing against the original base.

Consequences:

- **No copy-forward.** Objects are never copied between version prefixes, and an earlier version is
  never written again. An update folder is incomplete on its own, and that is expected.
- **Never delete a content version that a later version may reference.** An update's catalog loads
  unchanged bundles from earlier version folders, so deleting one breaks every later version built on
  it, for every installed client that reads those catalogs. Treat every version in a chain as
  referenced until no client can reach any version of that chain.
- To cut the chain (for example after many updates), build a fresh **`new`** version. It references
  nothing earlier.
- A fix is always a new version, never an overwrite of a published one.

## Publish rules

The publish job runs only with `publish: true`, needs a successful build in the **same run**, runs in the
chosen GitHub Environment, and uses the `aws` CLI with `--endpoint-url "$CONTENT_STORAGE_ENDPOINT"`:

1. If `content/<game>/<version>/<BuildTarget>/` already holds **any** object, it fails:
   `Content target prefix already has objects`.
2. If `content/<game>/<version>/manifest.json` exists, it must be **byte-identical** to the new one, or
   the job fails with `Existing manifest.json differs from this build`. This is how a second target of
   the same version is published.
3. It uploads `<BuildTarget>/` recursively.
4. It uploads `manifest.json` **last**, and only if it was not there already. The manifest marks a
   version as published, so the hub never sees a version whose first target is half uploaded.

## Prerequisites: the HUMAN_REQUIRED Editor steps

The build needs the Remote Addressables setup in [`docs/ECONOMY.md`](ECONOMY.md) §"HUMAN_REQUIRED
Editor steps" (gate `unity-asset-edit`; make the steps in the Editor or through the Unity MCP tools,
never by editing the YAML). **None of them are done yet**: `AddressableAssetSettings` still has
`m_BuildRemoteCatalog: 0` and only `Default Local Group` exists. Until they are done, **every run of
this workflow fails in the build step**, and that is intended. The runner never falls back to a
local-only build.

The runner checks these before it builds anything. Each failure logs one error line ending in
`HUMAN_REQUIRED Editor step: see docs/ECONOMY.md (Remote Addressables).` and exits 1:

| Check | Error (after `[ContentBuild] `) |
|---|---|
| Addressables settings exist | `Missing AddressableAssetSettings.` |
| *Build Remote Catalog* is on | `Missing Build Remote Catalog.` |
| a group named `RemoteVisuals` exists | `Missing RemoteVisuals group.` |
| `RemoteVisuals` builds and loads from `RemoteBuildPath`/`RemoteLoadPath` | `RemoteVisuals must use RemoteBuildPath and RemoteLoadPath.` |
| the remote catalog builds and loads from `RemoteBuildPath`/`RemoteLoadPath` | `Remote catalog must use RemoteBuildPath and RemoteLoadPath.` |
| an entry at address `visual-placeholder` exists | `Missing visual-placeholder key.` |
| the active profile defines both remote path variables | `Missing RemoteBuildPath or RemoteLoadPath profile variables.` |

Argument errors (missing flag, invalid slug or version, `update` without a state path, unreadable state
file) also exit 1 before the build starts. ECONOMY.md step 4 (the `Shop` UXML key) is **not** checked
here because the shop does not need remote content.

## Running the EditMode tests

The tests are in `Assets/Editor/ContentBuild/Tests/ContentBuildTests.cs`, in the
`Cuvara.ContentBuild.Tests.Editor` assembly:

- `ContentBuildManifestTests` covers the golden JSON and label merge, ordinal order with byte-stable
  output and skipped empty addresses, JSON escaping with Unicode kept, invalid game and version refusals,
  and every size limit (key and label length, labels per key, 20000 keys, 1 MiB).
- `ContentBuildOptionsTests` covers flags over environment variables, environment fallback, the `new`
  default, missing required values, and `update` without a state path.

In the Editor, open *Window > General > Test Runner > EditMode* and filter on `ContentBuild`. In
batchmode (close the Editor first, and leave out `-quit` with `-runTests`):

```bash
"$U" -batchmode -nographics -projectPath '<project>' \
  -runTests -testPlatform EditMode -testFilter ContentBuild \
  -testResults '<project>\Builds\contentbuild-tests.xml' \
  -logFile '<project>\Builds\contentbuild-tests.log'
```

The tests cover the manifest writer and argument parsing only. Nothing in them runs an Addressables
build, which needs the Editor steps above.

## Known limit: the installed client's catalog location

A player reads its remote catalog from the `RemoteLoadPath` **baked in when the player was built**. The
content runner overrides `RemoteLoadPath` only for the content build, and each content version lives at
its own immutable URL. So **an installed client does not move to a new content version by itself**:
nothing in the client today points it at `content/<game>/<new version>/<BuildTarget>`.

Serving a new version to installed clients needs a **runtime-evaluated load path**: a profile variable
such as `{SomeType.ContentBaseUrl}`, read when Addressables initialises and set from client
configuration or from the server's current content version. That requires client runtime code plus the
HUMAN_REQUIRED profile edit, and it is outside this task. It is the open step of AC10. Until it exists,
an installed player can load only the content version its build was configured for.

## AC10: owner review step

AC10 says a new drop model shipped as a content build appears as a visual key in the hub and loads in
an installed client. The task does not run it, because dispatch and publish are human gates. Record it
as owner evidence:

1. **Prerequisites.** Complete the ECONOMY.md Editor steps (remote catalog, `RemoteVisuals`,
   `visual-placeholder`) and the runtime-evaluated load path above. Set the Environment's secrets and
   variables from the table above.
2. **Base version.** Dispatch *Content / Build and Publish* with `mode: new`,
   `content-version: <base>` (for example `2026.12.01-1`), `build-target: Android` and `publish: false`.
   Download the `content-build` artifact and check that `manifest.json` lists `visual-placeholder` and
   the `RemoteVisuals` keys, and that `Android/` holds the catalog, bundles and
   `addressables_content_state.bin`. Then dispatch again with `publish: true`.
3. **Installed client.** Build and install a player for the same target whose catalog location
   resolves to `<base>`, and confirm it starts and loads remote visuals.
4. **New drop model.** Add the model prefab to `RemoteVisuals` at a new address (for example
   `drops/<name>`) and set that address as the `visual_key` of a drop in the server-published catalog.
   Dispatch with `mode: update`, `previous-content-version: <base>`, a new `content-version: <next>` and
   `publish: true`. Confirm that `content/<game>/<next>/manifest.json` contains `drops/<name>` and that
   `<base>` is unchanged.
5. **Hub.** Set the hub environment's `contentVersion` to `<next>` (or pass it as the read override) and
   confirm `drops/<name>` appears among the visual keys.
6. **Client.** Point the **installed** player at `<next>` through the runtime load path without
   reinstalling. Trigger the drop and confirm the new model renders, not `visual-placeholder`, and that
   the player log shows no Addressables load error.
7. **Evidence.** Record both run URLs, the two manifests, the hub screenshot and the client screenshot
   or log lines in the task's owner review.

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| Build step fails with `[ContentBuild] Missing Build Remote Catalog.` (or another row of the prerequisite table) | The ECONOMY.md Editor steps are not done. This is expected until they are. |
| `::error::Missing secret or variable: <NAME>` | That name is not set on the chosen GitHub Environment or the repository. Check spelling and the `environment` input. |
| `Invalid ASSET_PUBLIC_BASE_URL` | The variable must be `http(s)://host/path` with no query, fragment, whitespace or shell metacharacters. It is passed to Unity as an argument. |
| `Could not download previous addressables_content_state.bin` | `previous-content-version` was never published for this `build-target`, or `ASSET_PUBLIC_BASE_URL` points at another bucket or environment. Update needs the same target's state. |
| `Content target prefix already has objects` | The version is already published for this target, or an earlier publish stopped part-way. Versions are immutable: pick a new `content-version`. Do not delete objects to retry if any client or later version may have read them. |
| `Existing manifest.json differs from this build` | A second target was built from a different commit or Addressables setup than the first, so the key sets differ. Rebuild from the first target's commit, or publish under a new version. |
| `Missing manifest.json` / `Missing addressables_content_state.bin` in *Verify content output* | The runner exited 0 without its layout. Read the Unity log in the build step for the `[ContentBuild]` lines. |
| Hub says the manifest is missing or does not match | The hub's environment `contentVersion` or game differs from what was published, or the manifest was never uploaded because the publish failed before the last step. |
| Installed client keeps the old content | Expected without the runtime-evaluated load path (see [Known limit](#known-limit-the-installed-clients-catalog-location)). |
| Batchmode Unity never exits after `Build succeeded.` | The exit watchdog forces the exit code after about 30 s. A longer hang is in the build itself, so read the log. |

## Why not the `unity-build-workflows` reusable workflows

The other entry workflows are thin callers of `unity-pipeline.yml@v7.5.0`. This one calls
`game-ci/unity-builder` directly, the same way `gameci-baseline.yml` does, with the same licence secret
names. The toolkit's `reusable-build-platform.yml` accepts a `build-method`, but it builds its own
`customParameters` from the platform map. It has no input for the runner's `-content*` arguments, and
no step publishes to object storage or keeps a state file. Adding that would change the
`unity-build-workflows` submodule, which is a pin-bump follow-up and not part of this task.
