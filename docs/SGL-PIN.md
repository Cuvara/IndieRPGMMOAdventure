# Pinning the Shared.GameLogic of a release

This guide is for a customer who deploys game logic on the platform and builds a Unity client against
it. IndieRPGMMOAdventure is the public reference client: every name below exists in this repository or
in the backend it talks to.

## 1. What SGL is, and why client and stack must match

Shared.GameLogic (SGL) is the deterministic C# that the game server runs and the Unity client runs
too: movement, combat, validation, area of interest. The client predicts with it and the server
decides with it. If the two compile different SGL sources, prediction drifts from the server's
answer and the player rubber-bands.

The platform therefore compares one value, the **SGL content id** (`sgl1-sha256:` plus 64 lowercase
hex characters). It is the `Id` constant in the package's `SglIdentity.cs`, a hash of the package's
`.cs` files. A client and a stack that carry the same id compile the same SGL.

## 2. Where the SGL lives and how `SglIdentity.cs` is kept fresh

**In a customer project.** The SGL is an embedded Unity package inside your own client project,
by default `Packages/com.rpgmmo.shared-gamelogic/`. The exporter `tools/sgl-template/export.sh` in
rpg-mmo-server writes it, with `SglTools/` next to it (`SglTools/sgl-identity.py` is the id tool).
You set the package folder (the SGL path) when the repository is connected, with the
`sgl_path` field of the hosting-platform `connectRepository` request (default
`Packages/com.rpgmmo.shared-gamelogic`). The platform builds that folder. StudioHub only displays the path on
the **Deploy game logic** page.

**In this reference client.** This client does not embed the package. It pins `com.rpgmmo.shared-gamelogic`
by git URL in `Packages/manifest.json` and `Packages/packages-lock.json`, from the engine repository
(`Cuvara/rpg-mmo-server`, path `/backend/gameserver-dotnet/Shared.GameLogic`, tag `sgl-v0.9.0` at the time
of writing). It has no `SglTools/` folder. Everything in section 3 applies to both shapes.

**Regenerating `SglIdentity.cs`.** After you change any `.cs` file in the package, regenerate the id
and commit the result:

```bash
python3 SglTools/sgl-identity.py --sgl-dir <package dir> --write
```

(In the engine tree the same tool is `python3 tools/sgl-identity/sgl-identity.py --write`.)
The tool also has `--check`, which exits 1 when the file is stale, and `--print`, which prints the id.

**Why the offline build refuses a stale one.** The offline game server build recomputes the id from the
stripped source tree. If `SglIdentity.cs` declares another id, the build fails with
`SGL_ID_STALE: SglIdentity.cs declares <id> but the stripped tree hashes to <id>. ...`, and every
failure message carries the regenerate command. The build never rewrites the file for you. A missing file
fails with `SGL_ID_MISSING`. The build step stamps the verified id on the server image as the label
`io.cuvara.sgl.id`, so a stale id can never reach a running server.

## 3. The pin line of a release

Every build the platform accepts carries a `client_pin` (hosting-platform API 0.4.0, field
`Build.client_pin`). It tells you what to put in `Packages/manifest.json` so the client compiles the
same SGL as that build. A release has no pin of its own: its pin is the `client_pin` of its build.

`client_pin.line` is the exact manifest dependency line, with no indentation and no trailing comma:

```
"<package_name>": "<git_url>?path=<path>#<ref>"
```

`ref` is a tag or a commit SHA, never a branch:

- Build from a tag (`repository_ref` is `refs/tags/<tag>`): `ref` is the tag name.
- Build from a commit SHA: `ref` is the 40-character commit SHA.
- Build from a branch (`refs/heads/...`): `ref` is still the commit SHA of the build. A branch is
  never pinned, because it moves.

Tag pin (contract example build `bld_01`):

```json
"com.rpgmmo.shared-gamelogic": "https://github.com/acme-games/acme-rpg.git?path=Packages/com.rpgmmo.shared-gamelogic#sgl-v0.8.0"
```

SHA pin (contract example build `bld_03`):

```json
"com.rpgmmo.shared-gamelogic": "https://github.com/acme-games/acme-rpg.git?path=Packages/com.rpgmmo.shared-gamelogic#b7c6d5e4f3a2910817263544d3c2b1a099887766"
```

`client_pin` is `null` until the platform's shape check of the build finishes, and stays `null` when
the package has no `name` in its `package.json` (contract example `bld_05`). A `null` pin means: no pin
line for this build yet.

**Where StudioHub shows it.** The Hub's **Deploy game logic** page lists the builds. The **Game logic**
section of the stack page shows the deployed release and its **Release history**. As of StudioHub
`origin/main` these views show the game logic
version, engine version, commit and content hash, but **not yet** the pin line or the SGL id. The Hub
change that adds them is in progress and not merged. Until then read `client_pin.line` and `sgl_id` from
the API: `GET /v0/tenants/<tenant>/builds/<build_id>` (for a release, read the build named by its `build_id`).

**How to apply it.** Put the line in **both** files. Only `Packages/packages-lock.json` resolves; a change
to `manifest.json` alone is silently ignored (see "Package pins" in `CLAUDE.md`).

1. In `Packages/manifest.json`, replace the existing `com.rpgmmo.shared-gamelogic` dependency with the
   `line` of the build, as it is.
2. In `Packages/packages-lock.json`, set the same URL as `version` of `com.rpgmmo.shared-gamelogic`
   (and let Unity refresh `hash`, or open the project once so it resolves).
3. Open the project and confirm the build gate passes (section 4).

This repository's own pin has the same shape:
`"com.rpgmmo.shared-gamelogic": "https://github.com/Cuvara/rpg-mmo-server.git?path=/backend/gameserver-dotnet/Shared.GameLogic#sgl-v0.9.0"`.

## 4. The id is checked at three points

| Point | Who compares | What |
|---|---|---|
| Build time | `SglIdentityBuildCheck` in the client build | compiled-in `SglIdentity.Id` vs the id you expect |
| Join time | the game server | `JoinTokenRequest.sgl_id` vs the server's own `SglIdentity.Id` |
| Stack side | the image build and `/status` | `io.cuvara.sgl.id` label, `sgl.*` fields |

### 4.1 Build time: `backend.expectedSglId` / `-expectedSglId`

Tell the build which id the target stack runs (the `sgl_id` of the release, from the API). Two inputs:

| Input | Where | Notes |
|---|---|---|
| `backend.expectedSglId` | `metadata` of a `BuildConfig` overlay, merged over `base.json` | Selected with `-backendProfile <environment>`, else `BUILD_BACKEND_PROFILE`. Empty or absent: no check. |
| `-expectedSglId <id>` | Unity command line | Wins over the profile key. CI passes the stack's id without editing JSON. |

The id must match `sgl1-sha256:` plus 64 lowercase hex characters. `PlayerBuilder.Build` runs
`SglIdentityBuildCheck.Run` before `BuildPipeline.BuildPlayer`; the same class is an
`IPreprocessBuildWithReport`, so builds started any other way are covered. Details and tests:
`docs/BACKEND-PROFILE.md`, "Build-time SGL id gate".

Messages (all start with `[SglIdentityBuildCheck] `):

- Skip, no profile and no flag: `skipped: no build profile (-backendProfile / BUILD_BACKEND_PROFILE) and no -expectedSglId, so there is no expected id to compare.`
- Skip, key not set: `skipped: backend.expectedSglId is not set for build profile '<profile>' (BuildConfig/<profile>.json merged over BuildConfig/base.json).`
- Match: `match: SglIdentity.Id <id> (Shared.GameLogic <version>) equals the expected id from <source>.`
- Mismatch, the build fails with `BuildFailedException`:

  ```
  [SglIdentityBuildCheck] SGL id mismatch.
    expected: <id>  (from <source>)
    actual:   <id>  (Shared.GameLogic SglIdentity.Version <version>, compiled into this build)
  This player would be refused at join by a stack that runs the expected Shared.GameLogic.
  Fix: move the com.rpgmmo.shared-gamelogic pin (Packages/manifest.json AND Packages/packages-lock.json) to the pin line of the stack release shown in StudioHub, or, if this build is meant for a different stack, update backend.expectedSglId (or pass the right -expectedSglId).
  ```

- Malformed id: `<key> is not a valid SGL id: '<value>'. Expected sgl1-sha256:<64 lowercase hex characters> (the value of Shared.GameLogic SglIdentity.Id, shown in StudioHub and in the game server /status sgl.id).`

`BackendProfileBaker` validates the key but never bakes it into the player: the player compiles its own id
in, and the game server compares it at join.

### 4.2 Join time: `sgl_id` and `sgl_version_mismatch`

At startup `ClientRootInstaller` sets `NetworkSettings.SglId` to `Shared.GameLogic.SglIdentity.Id`. It is
read from the compiled package and has no flag or variable, so a client cannot claim an id it was not built
with. Every join carries it as `JoinTokenRequest.sgl_id` (field 3). The game server compares it, exactly
(ordinal), with its own `SglIdentity.Id` after the protocol version check and before the token is checked.
Both replies carry the server's id in `JoinTokenResponse.sgl_id` (field 7).

| Case | Result |
|---|---|
| Ids equal | joins |
| Ids differ | refused with `sgl_version_mismatch` (`JoinTokenResponse.error`) |
| Client sent no id (a build from before the field) | joins, and counts in `gameserver_handshakes_sgl_unidentified_total` |
| Client sent no id and `GAMESERVER_REQUIRE_SGL_ID=1` | refused with `sgl_version_mismatch` |
| Ids differ and `GAMESERVER_SGL_MISMATCH=warn` | joins; logs both ids once per connection and counts in `gameserver_handshakes_sgl_mismatch_warned_total` |

The two server knobs, set by the deployment manifests (the image does not set them):

| Knob | Values | Default when unset or empty |
|---|---|---|
| `GAMESERVER_REQUIRE_SGL_ID` (`--require-sgl-id`) | `0` or `1` | `0` |
| `GAMESERVER_SGL_MISMATCH` (`--sgl-mismatch`) | `refuse` or `warn` | `refuse` |

Any other value fails server startup with exit code 2. Turn `GAMESERVER_REQUIRE_SGL_ID` to `1` only after
`gameserver_handshakes_sgl_unidentified_total` stays at zero.

**What the player sees.** A refused join reaches `SessionFailureMapper`. A mismatch is shown as
`Your game version is out of date. Please update your client.` with no Retry button, because asking again
cannot succeed (it looks through inner exceptions, so a mismatch wrapped by an exhausted reconnect is found
too). Every other failure keeps its own message and its Retry. The client log gets one error line that names
both ids, so support can see which build met which server:

```
[DOTSNet] SGL version mismatch: client=<id> server=<id>; the player is told to update the client
```

An id that is missing on a side reads `(none)`.

**Gateway checks (Netcode v0.54.0 / sgl-v0.11.0).** The gateway compares the same ids at `enter_world`,
before it hands out a game server address. `ClientRootInstaller` also sets `NetworkSettings.EngineContract` to
`Shared.GameLogic.SglIdentity.EngineContract` (`MAJOR.MINOR`, read from the package, never configured), and the
client sends it with `enter_world`. The gateway refuses with `sgl_version_mismatch` when the SGL ids differ, and
with `engine_contract_mismatch` when the selected game server does not serve the client's contract (same MAJOR,
server MINOR at least the client MINOR). Both reach the client as a `NetworkException` (`Refusal`), the player
sees the same update message with no Retry, and the log line names both builds:

```
[DOTSNet] Engine contract mismatch: client=<MAJOR.MINOR> server=<MAJOR.MINOR> (client SGL id <id>); the player is told to update the client
```

### 4.3 Stack side

- Image label `io.cuvara.sgl.id`: the id the offline build verified. The labels `io.cuvara.sgl.tree-id`,
  `io.cuvara.sgl.tree-id-kind`, `io.cuvara.sgl.version` and `io.cuvara.build.id` are provenance only and are
  never compared.
- Game server `/status`, object `sgl`: `id` (`SglIdentity.Id`, the value a join's `sgl_id` is compared
  with), `version`, `tree_id`, `tree_id_kind`, `build_id`, `require_sgl_id` and `sgl_mismatch` (the two knobs
  in force). Compare `sgl.id` with the `sgl_id` of the build to know what a running server holds.
- Metric `gameserver_handshakes_rejected_total{reason="sgl_version"}`: joins refused with `sgl_version_mismatch`.

## 5. Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| Client build fails with `[SglIdentityBuildCheck] SGL id mismatch.` | The pinned SGL is not the one the target stack runs | Move the `com.rpgmmo.shared-gamelogic` pin in `Packages/manifest.json` and `Packages/packages-lock.json` to the pin line of the stack's release. If the stack is different on purpose, correct `backend.expectedSglId` or `-expectedSglId`. |
| Build fails with `... is not a valid SGL id: '<value>'` | `backend.expectedSglId` or `-expectedSglId` is not `sgl1-sha256:` plus 64 lowercase hex | Copy `sgl_id` from the build exactly. Check for a trailing newline or upper-case letters. |
| Log says `skipped: ...` and you expected a check | No profile selected, key empty, or no flag | Pass `-backendProfile <environment>` (or `BUILD_BACKEND_PROFILE`) with the key set, or pass `-expectedSglId <id>`. |
| I changed `manifest.json` and the build still compiles the old SGL | Only `packages-lock.json` resolves | Change both files; confirm in the Editor log which version resolved. |
| Server image build fails with `SGL_ID_STALE` | `SglIdentity.cs` was not regenerated after a `.cs` change | `python3 SglTools/sgl-identity.py --sgl-dir <package dir> --write`, commit, build again. |
| Server image build fails with `SGL_ID_MISSING` | `SglIdentity.cs` is missing or declares no `Id` | Run the same regenerate command. |
| Player sees "Your game version is out of date. Please update your client." | The server refused the join with `sgl_version_mismatch` | Read the log line `[DOTSNet] SGL version mismatch: client=<id> server=<id>`. Pin the client to the release that holds the server's id, rebuild, and ship it. |
| Player sees the same message, and the log line says `Engine contract mismatch: client=<a> server=<b>` | The gateway found no game server that serves the client's engine contract | Ship a client built against a Shared.GameLogic whose `EngineContract` has the server's MAJOR and a MINOR not above the server's, or roll the fleet forward. |
| The log line shows `client=(none)` | The client did not send `sgl_id` and the server runs `GAMESERVER_REQUIRE_SGL_ID=1` | Ship a client that sets `NetworkSettings.SglId`, or set the knob back to `0` while old clients exist. |
| The same refusal, but the pin looks right | The stack runs another release than you think | Compare `/status` `sgl.id` of the server with the `sgl_id` of the release in the API. |
| A mismatched client still joins | The server runs `GAMESERVER_SGL_MISMATCH=warn` | Check the knob in `/status` `sgl.sgl_mismatch`. Use `refuse` outside migrations. |
| `client_pin` is `null` in the API | The shape check of the build has not finished, or `package.json` has no `name` | Wait for the build to finish; add a `name` to the package's `package.json` and build again. |
| The pin line has a SHA, not the tag or branch I used | The build was made from a branch or a commit | Expected: a branch is never pinned. Build from a tag for a readable pin. |
