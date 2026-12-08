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
5. Loopback defaults (`127.0.0.1`, Nakama port 7350, key `defaultkey`)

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
It rejects unknown `backend.*` keys, a non-`http`/`https` scheme, ports outside 1..65535 and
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

### `cloud-test.json` placeholders

`BuildConfig/cloud-test.json` carries `gateway.cloud-test.invalid` and `nakama.cloud-test.invalid`.
Hosts ending in `.invalid` are reserved placeholders. The baker refuses to bake them and fails the
build until you replace them with the real hosts (in a local edit or a CI-generated overlay).
Ports in that file (7777, 443) are examples as well.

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
step, a missing profile, a malformed profile and the absence of an accept-any mode. They cannot run
over the Unity MCP when the Editor is closed; run them in batch mode (CI `01-ci.yml` does the same):

```bash
"C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe" -batchmode -nographics \
  -projectPath <path> -runTests -testPlatform EditMode \
  -assemblyNames NDC.Tests.Editor -testResults <file>
```
