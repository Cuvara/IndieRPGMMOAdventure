# Baked backend profile

A build can ship default backend addresses and TLS settings, so a player (for example an Android
APK, which has no command line and no settable environment) starts already aimed at a cloud test
backend. A cloud-test player with pins enabled needs its PEM files in `Application.persistentDataPath`
before it can connect. The DOTS Sample and Reconnect Policy Demo players carry their own
`BackendCommandLine` copies and ignore the baked profile. The profile is a lower layer under the
existing overrides. When no profile is present, nothing changes.

## Selection order

`BackendCommandLine.Resolve` reads each setting from the first layer that has a non-empty value:

1. Command-line flag (`-cuvara-*`)
2. `CUVARA_*` environment variable
3. `backend.env` file in `Application.persistentDataPath` (`KEY=VALUE`, same `CUVARA_*` names)
4. Baked profile (`Resources/cuvara-backend-profile`)
5. Loopback defaults (the loopback host, Nakama port 7350, key `defaultkey`)

Empty values fall through to the next layer. The profile is read through the same `CUVARA_*` names
(`BackendProfile.Lookup`), so flag parsing and validation are shared by all layers.

## Profile fields

| Profile field | `CUVARA_*` name | Source at build time |
|---|---|---|
| `gatewayHost` | `CUVARA_GATEWAY_HOST` | `backend.gatewayHost` |
| `gatewayPort` | `CUVARA_GATEWAY_PORT` | `backend.gatewayPort` |
| `nakamaScheme` (`http` or `https`) | `CUVARA_NAKAMA_SCHEME` | `backend.nakamaScheme` |
| `nakamaHost` | `CUVARA_NAKAMA_HOST` | `backend.nakamaHost` |
| `nakamaPort` | `CUVARA_NAKAMA_PORT` | `backend.nakamaPort` |
| `mapId` | `CUVARA_MAP_ID` | `backend.mapId` |
| `statusUrl` | `CUVARA_STATUS_URL` | `backend.statusUrl` |
| `gatewayTls` | `CUVARA_GATEWAY_TLS` | `backend.gatewayTls` |
| `gatewayTlsCertFile` | `CUVARA_GATEWAY_TLS_CERT` | `backend.gatewayTlsCertFile` |
| `nakamaTlsCertFile` | `CUVARA_NAKAMA_TLS_CERT` | `backend.nakamaTlsCertFile` |
| `sealed` | `CUVARA_SEALED` | `backend.sealed` |
| `nakamaServerKey` | `CUVARA_NAKAMA_SERVER_KEY` | env `CUVARA_BUILD_NAKAMA_KEY` only |
| `transportKey` | `CUVARA_TRANSPORT_KEY` | env `CUVARA_BUILD_TRANSPORT_KEY` only |
| `profileName` | none (diagnostics) | `backend.profileName` |

## Baking a profile into a build

The profile comes from the `metadata` block of a `BuildConfig` environment, merged over
`BuildConfig/base.json`. Keys use the `backend.` prefix. Pass the environment name to
`PlayerBuilder.Build`:

```bash
Unity.exe -quit -batchmode -nographics -projectPath <path> \
  -buildTarget Android -executeMethod PlayerBuilder.Build \
  -backendProfile cloud-test
```

`BUILD_BACKEND_PROFILE=cloud-test` is the fallback when the flag is absent; the flag wins. With
neither, nothing is baked. The value is an environment name (letters, digits, `-`, `_`), never a path.

`BackendProfileBaker.Bake` writes `Assets/BuildScripts/BakedProfile/Resources/cuvara-backend-profile.json`
before `BuildPipeline.BuildPlayer`. `BackendProfileBaker.Cleanup` deletes the whole `BakedProfile`
folder afterwards, in a `finally` block, so it is removed even when the build fails. The generated
file is never committed.

The baker logs the names of the fields it set and whether each key was supplied, never values.
It accepts `backend.expectedSglId` as a build input only (see "Build-time SGL id gate"). It
rejects other unknown `backend.*` keys, a non-`http`/`https` scheme, ports outside 1..65535 and
unparseable booleans.

### Secrets

The Nakama server key and the transport key are **never** in git. The baker reads them only from
the build process environment:

- `CUVARA_BUILD_NAKAMA_KEY`
- `CUVARA_BUILD_TRANSPORT_KEY`

Set both as CI secrets. `backend.nakamaServerKey` and `backend.transportKey` in a BuildConfig JSON
fail the build. A key left unset stays a runtime input (flag, env or `backend.env`); the
loopback default key `defaultkey` then applies.

A key baked into a player is recoverable from that player. It protects nothing against a person
holding the build; use it only for test builds shared with trusted testers.

### Building `cloud-test`

`BuildConfig/cloud-test.json` targets the cloud test VM. **No address is in git.** Both
`backend.gatewayHost` and `backend.nakamaHost` hold the placeholder `CLOUD_TEST_HOST`:

| Hop | Setting |
|---|---|
| Gateway | host from the build input, port 8000/tcp, TLS on (`gatewayTls`) |
| Nakama | `https`, host from the build input, port 7350 |
| Gameplay | KCP/UDP 9000, sealed (`sealed`) |

The gameplay address is not in the profile: the gateway returns it at join time.

**The baker refuses to bake a placeholder.** `BackendProfileBaker` fails the build when a host
contains `_` (the placeholder) or ends in `.invalid`. A build with no real host therefore stops
with a message instead of shipping a player aimed at a name that cannot resolve.

**Host precedence at build time**, lowest to highest:

1. `BuildConfig/base.json`
2. `BuildConfig/<env>.json` (here `cloud-test.json`, with the placeholder)
3. `BuildConfig/<env>.local.json` (optional overlay, see below)
4. Build process environment `CUVARA_GATEWAY_HOST` and `CUVARA_NAKAMA_HOST`. These are the names
   the player reads at run time. They win over every file.

`SglIdentityBuildCheck` merges the same local overlay, so a key set there gates the build too.

**Local overlay.** Create `BuildConfig/cloud-test.local.json` on your machine. The pattern
`/BuildConfig/*.local.json` is in `.gitignore`. **Never commit it.** It takes the same `backend.*`
keys as the tracked file, and the same rules apply; secrets stay forbidden. Example, with a fake host:

```json
{
  "metadata": {
    "backend.gatewayHost": "cloud-test.example.com",
    "backend.nakamaHost": "cloud-test.example.com"
  }
}
```

**CI variables.** The owner creates two **repository** variables (Settings, Secrets and variables,
Actions, Variables tab):

- `CLOUD_TEST_GATEWAY_HOST`
- `CLOUD_TEST_NAKAMA_HOST`

They must be repository variables, not variables of a GitHub Environment: the job in
`10-build-development.yml` calls a reusable workflow, and a job that calls a reusable workflow cannot
declare `environment:`, so it cannot read Environment variables.

With `environment: cloud-test`, `10-build-development.yml` passes the toolkit input `build-env`
(`unity-pipeline.yml@v7.5.0`) with three lines: `BUILD_BACKEND_PROFILE=cloud-test` (read by
`PlayerBuilder` when no `-backendProfile` flag is given), `CUVARA_GATEWAY_HOST` and
`CUVARA_NAKAMA_HOST` (they override the host in `BuildConfig/cloud-test.json` in
`BackendProfileBaker`). The toolkit exports them to the Unity build step. On `development` and
`staging` the three lines are commented out, so those builds get no variables.

If a host variable is not set, the build receives an empty host, and `BackendProfileBaker` refuses it
and fails the build with a message, as it does for the placeholder `CLOUD_TEST_HOST`. Set both
variables before dispatching a `cloud-test` build. On that workflow, platform `All` resolves to the
release platform list for a non-development, non-staging environment, so name a platform.

The two pins `gateway.pem` and `nakama.pem` are **not committed**. On this VM both hops present
one self-signed **public** certificate, `tls.crt`, generated by
`rpg-mmo-server/backend/deploy/tls/make-self-signed.sh` (`RUNBOOK-CLOUD-VM.md` section 13, step 5).
The owner keeps a copy outside git. To prepare a device or machine:

1. Get `tls.crt` from the owner or from the VM. Never copy `tls.key`.
2. Save it twice, as `gateway.pem` and `nakama.pem`.
3. Put both files in the player's `Application.persistentDataPath` (on Android, next to
   `backend.env`). No build step reads them; the baker bakes only the file **names**.

Inject the Nakama server key as a build secret. The baker reads it only from the build process
environment variable `CUVARA_BUILD_NAKAMA_KEY` (see "Secrets"); it is never in the repo. This repo
defines no CI secret name for it, so map your CI secret to that variable. Do the same with
`CUVARA_BUILD_TRANSPORT_KEY` when the VM sets a transport key.

```bash
CUVARA_BUILD_NAKAMA_KEY=<from secret> Unity.exe -quit -batchmode -nographics \
  -projectPath <path> -buildTarget Android -executeMethod PlayerBuilder.Build \
  -backendProfile cloud-test
```

When the VM certificate rotates (`RUNBOOK-CLOUD-VM.md` section 13, step 6), re-inject **both**
pins: replace `gateway.pem` and `nakama.pem` on every device. A player holding the old pin
refuses the new certificate, by design.

## Build-time SGL id gate (`backend.expectedSglId`)

A player compiled against a Shared.GameLogic (SGL) that the target stack does not run builds fine
and then fails every join with `sgl_version_mismatch`. `SglIdentityBuildCheck` moves that failure
to build time: it compares the id this build compiles in (`Shared.GameLogic.SglIdentity.Id`) with
the id the stack runs.

| Input | Where | Notes |
|---|---|---|
| `backend.expectedSglId` | `metadata` of a `BuildConfig` overlay (merged over `base.json`) | Optional. Format `sgl1-sha256:` plus 64 lowercase hex characters. Empty or absent means no check. |
| `-expectedSglId <id>` | Unity command line | Overrides the profile key, so CI can pass the target stack's id without editing JSON. Same format. |

The flag wins over the profile key. The profile is selected the same way as for baking:
`-backendProfile <environment>`, else `BUILD_BACKEND_PROFILE`.

**Not baked into the runtime profile.** `BackendProfileBaker` accepts and validates the key (so an
unknown-key error does not fire and a malformed id fails `Compose` and `Bake` too), but it never
reaches `BackendProfile`. The player already compiles its own `SglIdentity.Id` in and the gateway
and game server compare it at join. The expected id is only an input to the build gate, so baking
it would ship a value no runtime code reads.

**When it runs.** `PlayerBuilder.Build` calls `SglIdentityBuildCheck.Run` before
`BuildPipeline.BuildPlayer`, so the message precedes the expensive part. The same class implements
`IPreprocessBuildWithReport`, which covers builds started any other way. Both resolve the profile
through `PlayerBuilder.ResolveBackendEnvironment`.

**Outcomes.**

- **Skip.** No `-expectedSglId`, and either no profile is selected or the key is empty or absent.
  One log line, for example `[SglIdentityBuildCheck] skipped: backend.expectedSglId is not set for
  build profile 'cloud-test' (BuildConfig/cloud-test.json merged over BuildConfig/base.json).`
  The build goes on.
- **Match.** One log line naming `SglIdentity.Id` and the `Shared.GameLogic` version.
- **Malformed id** (flag or profile key): `BuildFailedException` naming the key and the expected
  shape.
- **Mismatch:** `BuildFailedException` that names the expected id and where it came from (the
  flag, or the key and the profile file), the actual id with `SglIdentity.Version`, and the fix.

**Fix for a mismatch.** Move the `com.rpgmmo.shared-gamelogic` pin in `Packages/manifest.json`
**and** `Packages/packages-lock.json` to the pin line of the stack release shown in StudioHub (see
"Package pins" in `CLAUDE.md`: only the lock resolves). If the build targets a different stack on
purpose, update `backend.expectedSglId` in the profile, or pass the right `-expectedSglId`.
Where the pin line comes from, its tag and SHA forms, and the join-time and stack-side checks
behind the same id: [SGL-PIN.md](SGL-PIN.md).

**`cloud-test` sets the key.** `BuildConfig/cloud-test.json` carries
`backend.expectedSglId` = `sgl1-sha256:b76e7df61d1159f30d765a11718b7c23d07c168a806a4b401ca056251f07ef9d`,
the `SglIdentity.Id` of the pinned tag `sgl-v0.14.0`. When the pin in `Packages/manifest.json` and
`Packages/packages-lock.json` moves, refresh this value in the same change. `-expectedSglId`
still overrides it.

## Certificate pins

`gatewayTlsCertFile` and `nakamaTlsCertFile` are file names, not certificate contents. At run
time a relative name resolves against `Application.persistentDataPath`; an absolute path is used
as is. Put the PEM files there (for Android, push them next to `backend.env`). The file is read by
the existing pinning code (`PinnedCertificateHandler`), unchanged.

## Security properties

- The profile can only turn TLS and sealing **on**. `gatewayTls: false` and `sealed: false`
  produce no value, so the lower default applies. Higher layers can still set them either way.
- There is **no accept-any-certificate mode**: not in the profile, not in a flag, not in the
  environment. Pinning stays stricter than the trust store; an empty pin is refused.
- Pinning with `nakamaScheme` `http` is an error at startup and the pin is ignored (unchanged).
- A malformed profile is ignored, with `[Backend] baked profile from <source> ignored: <reason>`
  logged at error level; the player continues on the lower layers. The log never echoes the JSON.
- Startup logs `[Backend] baked profile '<name>' ... fields set: <names>`. Field names only.

## Tests

`Assets/Tests/Editor/BackendCommandLineTests.cs` and `BackendProfileTests.cs` cover each precedence
step, a missing profile, a malformed profile, the absence of an accept-any mode and the
`cloud-test` values (placeholder host rejected, local overlay over the tracked file, environment over
the overlay, `https`, TLS and sealed on). They cannot run
over the Unity MCP when the Editor is closed; run them in batch mode (CI `01-ci.yml` does the same):

```bash
"C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe" -batchmode -nographics \
  -projectPath <path> -runTests -testPlatform EditMode \
  -assemblyNames NDC.Tests.Editor -testResults <file>
```
