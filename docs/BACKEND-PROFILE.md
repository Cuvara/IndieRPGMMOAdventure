# Baked backend profile

A build can ship default backend addresses and TLS settings, so a player (for example an Android
APK, which has no command line and no settable environment) starts already aimed at a cloud test
backend. A cloud-test player with pins enabled needs a certificate pin to connect. A pin baked into the
build (`CUVARA_BUILD_TLS_PIN_PEM_B64`, see "Certificate pins") needs no file on the device; without a
baked pin, the PEM files must be in `Application.persistentDataPath`. The DOTS Sample and Reconnect Policy Demo players carry their own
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
| `gatewayTlsCertFile` | `CUVARA_GATEWAY_TLS_CERT` | `backend.gatewayTlsCertFile` (dropped when a TLS pin is baked) |
| `nakamaTlsCertFile` | `CUVARA_NAKAMA_TLS_CERT` | `backend.nakamaTlsCertFile` (dropped when a TLS pin is baked) |
| `gatewayTlsPinPem` | none (profile only) | env `CUVARA_BUILD_TLS_PIN_PEM_B64` only |
| `nakamaTlsPinPem` | none (profile only) | env `CUVARA_BUILD_TLS_PIN_PEM_B64` only |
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

The baker logs the names of the fields it set and whether each key was supplied, never values. The
build-time `CUVARA_STATUS_URL` override is validated as an absolute `https` URL with a non-empty,
non-placeholder host; its value is never logged. The bake log reports whether the URL came from the
environment and whether the status URL check passed.
It accepts `backend.expectedSglId` as a build input only (see "Build-time SGL id gate"). It
rejects other unknown `backend.*` keys, a non-`http`/`https` scheme, ports outside 1..65535 and
unparseable booleans.

### Secrets

The Nakama server key, the transport key and the TLS pin are **never** in git. The baker reads
them only from the build process environment:

- `CUVARA_BUILD_NAKAMA_KEY`
- `CUVARA_BUILD_TRANSPORT_KEY`
- `CUVARA_BUILD_TLS_PIN_PEM_B64`: base64 of the server's **public** certificate PEM (see
  "Certificate pins")

An unset or empty variable means "not supplied". It is never a failure. A key left unset stays a
runtime input (flag, env or `backend.env`); the loopback default key `defaultkey` then applies.
A malformed `CUVARA_BUILD_TLS_PIN_PEM_B64` fails the build with a message that names the variable,
never its content. `backend.nakamaServerKey`, `backend.transportKey` and the pin PEM fields in a
BuildConfig JSON fail the build.

The baker logs one boolean per variable (`server key supplied`, `transport key supplied`,
`TLS pin supplied`), never a value.

Values end up **inside the player by design**. A player is recoverable by anyone who holds the
build, and the artifacts of a public repository are downloadable by any signed-in user. The Nakama
server key and the transport key are client-side values, not server credentials. They protect
nothing against a person holding the build; use them only for test builds shared with trusted
testers. The pin is a public certificate and is not secret.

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
4. Build process environment `CUVARA_GATEWAY_HOST`, `CUVARA_NAKAMA_HOST` and `CUVARA_STATUS_URL`.
   These are the names the player reads at run time. They win over every file. `CUVARA_STATUS_URL`
   must be an absolute `https` URL with a non-empty, non-placeholder host; the baker refuses other
   values without logging the URL. It selects the content origin used for status and content requests.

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

**CI variables.** The owner creates three **repository** variables (Settings, Secrets and variables,
Actions, Variables tab):

- `CLOUD_TEST_GATEWAY_HOST`
- `CLOUD_TEST_NAKAMA_HOST`
- `CLOUD_TEST_CONTENT_HOST`

They must be repository variables, not variables of a GitHub Environment: the job in
`10-build-development.yml` calls a reusable workflow, and a job that calls a reusable workflow cannot
declare `environment:`, so it cannot read Environment variables.

With `environment: cloud-test`, `10-build-development.yml` passes the toolkit input `build-env`
(`unity-pipeline.yml@v7.6.0`) with four lines: `BUILD_BACKEND_PROFILE=cloud-test` (read by
`PlayerBuilder` when no `-backendProfile` flag is given), `CUVARA_GATEWAY_HOST` and
`CUVARA_NAKAMA_HOST` (they override the hosts in `BuildConfig/cloud-test.json` in
`BackendProfileBaker`), and `CUVARA_STATUS_URL`, composed from `CLOUD_TEST_CONTENT_HOST` as an
absolute `https` URL ending in `/status`. The status URL sets the content origin; content and
`/status` are served from the same origin. The baker requires a non-empty, non-placeholder host and
never logs the value. If `CLOUD_TEST_CONTENT_HOST` is unset, the URL has an empty host and the build
fails.
The toolkit exports them to the Unity build step. On `development` and `staging` the four lines are
commented out, so those builds get no variables.

If a host variable is not set, the build receives an empty host, and `BackendProfileBaker` refuses it
and fails the build with a message, as it does for the placeholder `CLOUD_TEST_HOST`. Set all three
variables before dispatching a `cloud-test` build. On that workflow, platform `All` resolves to the
release platform list for a non-development, non-staging environment, so name a platform.

On this VM both hops present one self-signed **public** certificate, `tls.crt`, generated by
`rpg-mmo-server/backend/deploy/tls/make-self-signed.sh` (`RUNBOOK-CLOUD-VM.md` section 13, step 5).
The owner keeps a copy outside git. It is not committed. Pin it in one of two ways:

- **Baked (preferred).** Export `CUVARA_BUILD_TLS_PIN_PEM_B64` for the build. The player then needs
  no file on the device. See "Certificate pins".
- **Device files.** Save `tls.crt` twice, as `gateway.pem` and `nakama.pem`, and put both in the
  player's `Application.persistentDataPath` (on Android, next to `backend.env`). Never copy `tls.key`.
  No build step reads them; the baker bakes only the file **names**.

Supply the Nakama server key and the transport key as build secrets too, through
`CUVARA_BUILD_NAKAMA_KEY` and `CUVARA_BUILD_TRANSPORT_KEY` (see "Secrets").

```bash
CUVARA_BUILD_NAKAMA_KEY=<from secret> \
CUVARA_BUILD_TRANSPORT_KEY=<from secret> \
CUVARA_BUILD_TLS_PIN_PEM_B64=<from secret> \
Unity.exe -quit -batchmode -nographics \
  -projectPath <path> -buildTarget Android -executeMethod PlayerBuilder.Build \
  -backendProfile cloud-test
```

**CI secrets.** With `environment: cloud-test`, `.github/workflows/10-build-development.yml`
uses toolkit v7.6.0's `build-env-secrets` input to map repository secrets by name:

| Build environment variable | Repository secret |
|---|---|
| `CUVARA_BUILD_NAKAMA_KEY` | `CLOUD_TEST_NAKAMA_SERVER_KEY` |
| `CUVARA_BUILD_TRANSPORT_KEY` | `CLOUD_TEST_TRANSPORT_KEY` |
| `CUVARA_BUILD_TLS_PIN_PEM_B64` | `CLOUD_TEST_TLS_PIN_PEM_B64` |

The input contains names only, and the caller keeps `secrets: inherit` so the toolkit can resolve
them. On `development` and `staging`, the same `# ` prefix comments out every mapping, so those
environments read no secret. An unset or empty secret exports an empty variable: "not supplied".
The toolkit masks non-empty values before other output, logs names and supplied/not supplied only,
and deletes `.toolkit-build-env` in an `always()` step before artifact uploads. The file and secret
values are not included in toolkit log summaries. See the toolkit's `docs/BUILD_ENV.md`,
"Secrets in the build env".

In the baker log, look for `server key supplied: True; transport key supplied: True; TLS pin supplied: True`
when all three are configured. On the cloud test stack, `transport key supplied: False` is expected;
the server key and TLS pin should still be `True`. The baker logs only these booleans, never values.
The decoded public certificate is baked into both gateway and Nakama pins, so no PEM file is needed
on the device. These values end up in the player by design. Set repository variable
`ARTIFACT_RETENTION_DAYS` to 7 or less for cloud-test builds; this caller does not set retention.

**Rotation.** When the VM certificate rotates (`RUNBOOK-CLOUD-VM.md` section 13, step 6), set a new
`CUVARA_BUILD_TLS_PIN_PEM_B64` value and rebuild. A player holding the old pin refuses the new
certificate, by design. With device files instead, replace `gateway.pem` and `nakama.pem` on every
device.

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

A hop can be pinned in three ways. The first that has a value wins, per hop:

1. **Explicit path.** `-cuvara-gateway-tls-cert` / `-cuvara-nakama-tls-cert`, the `CUVARA_*` variable,
   `backend.env`, or the baked `gatewayTlsCertFile` / `nakamaTlsCertFile`. These are file names, not
   certificate contents. A relative name resolves against `Application.persistentDataPath`; an
   absolute path is used as is. The existing pinning code (`PinnedCertificateHandler`) reads the file,
   unchanged.
2. **Baked inline PEM.** `gatewayTlsPinPem` / `nakamaTlsPinPem` in the baked profile. Only the baked
   profile can set them: no flag, environment variable or `backend.env` key does.
3. **Platform trust store.** No pin. Right for a CA-issued certificate; it refuses a self-signed one.

So an explicit path beats a baked inline PEM, and a baked inline PEM beats the trust store.

The Nakama social WebSocket uses the same resolved Nakama pin as HTTP. Unity's `ClientWebSocket` cannot carry it:
in both the Mono and IL2CPP class libraries (IL checked on 6000.6.7f1), `WebSocketHandle.ConnectAsyncCore` builds
`new SslStream(stream)` with no callback, and nothing reads `ClientWebSocketOptions.RemoteCertificateValidationCallback`.
A pinned self-signed Nakama was therefore refused with `UNITYTLS_X509VERIFY_FLAG_NOT_TRUSTED`.

`PinnedSocketAdapter` implements `ISocketAdapter` directly and owns the whole connection. It resolves the host and
connects TCP with one socket per resolved address (IPv4 and IPv6), runs TLS 1.2 through an `SslStream` whose own
callback is the leaf pin, performs the RFC 6455 upgrade itself (it checks the 101 status, `Upgrade`, `Connection` and
`Sec-WebSocket-Accept`), then wraps the stream with `WebSocket.CreateFromStream`. It owns the receive loop and uses the
SDK's 10-second send timeout. It enforces the connect deadline and a close during connect itself by disposing the TCP,
TLS and WebSocket objects, so a stalled handshake cannot leave the adapter "connecting" and refuse later reconnects.

Rules:

- The pin accepts only a byte-for-byte match of the presented leaf certificate and refuses every other one.
- No global `ServicePointManager` callback is used, on purpose: no process-wide TLS validation changes.
- The pinned socket is `wss` only. Any other scheme is refused before network I/O. A Nakama pin is only loaded for
  `https`, so production always reaches it with `wss`.
- Error messages never contain the socket URI, because its query carries the session token.
- With no pin, the SDK default socket and system trust remain in use. WebGL uses the browser adapter, requires
  browser-trusted TLS and cannot pin this hop.

EditMode loopback tests drive the real handshake: the pinned self-signed leaf is accepted, a same-subject impostor is
refused by TLS, and bad upgrade responses are refused. Android IL2CPP behaviour is confirmed only by the device rerun.

**Producing the pin value.** Encode the server's public certificate (never the key). One certificate
serves both hops:

```bash
base64 -w0 tls.crt
```

Put the output in `CUVARA_BUILD_TLS_PIN_PEM_B64`. The baker decodes it (strict base64, UTF-8), rejects
any input containing `PRIVATE KEY`, checks for a parseable X.509 certificate, and bakes only the
first certificate block with LF line endings and one trailing newline into **both**
`gatewayTlsPinPem` and `nakamaTlsPinPem`; surrounding text and additional certificates are discarded.

**A baked pin replaces the device file names.** When the pin is supplied, the baker clears
`gatewayTlsCertFile` and `nakamaTlsCertFile`, so the player no longer looks for `gateway.pem` and
`nakama.pem`. Nothing has to be on the device. Diagnostics name the source of a pin (inline or file),
never the PEM. Pinning Nakama still requires `nakamaScheme` `https`.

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
the overlay, `https`, TLS and sealed on), and the inline TLS pin: decode, compose into both hops,
malformed input naming the variable only, and precedence over the file name. They cannot run
over the Unity MCP when the Editor is closed; run them in batch mode (CI `01-ci.yml` does the same):

```bash
"C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe" -batchmode -nographics \
  -projectPath <path> -runTests -testPlatform EditMode \
  -assemblyNames NDC.Tests.Editor -testResults <file>
```
