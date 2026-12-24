# Account recovery

## The problem this exists to solve

A player who has only ever been authenticated by device id owns a character that exists
nowhere else. `SystemInfo.deviceUniqueIdentifier` is the sole credential pointing at that
Nakama account. Reinstall the app, wipe the phone, or buy a new one, and the character is
unreachable — not deleted, but with no way for the player or for support to prove it is
theirs.

That was the client's state until this document existed: `NakamaAuthProvider` restores a
session or falls back to `AuthenticateDeviceAsync`, and nothing ever attached a second
credential. Every account was one lost phone away from gone.

## The shape of the fix

Recovery is two operations separated in time, and the order is not negotiable:

1. **Link, on the device the player already has.** `LinkEmailAsync` attaches an email and
   password to the *current* account. This is additive — the device id keeps working, the
   session does not change, and the player is not signed out.
2. **Recover, on the new device.** `RecoverWithEmailAsync` signs in to that same account.

An account that was never linked cannot be recovered by any means. Linking has to happen
*before* the loss, which makes it a product problem as much as a technical one: a player
who is never asked to add a recovery email does not have account recovery, however complete
this API is.

## API

All on `NakamaSessionService` (`Assets/Scripts/Nakama/NakamaSessionService.cs`).

| Call | Purpose |
|------|---------|
| `LinkEmailAsync(email, password, ct)` | Attach a recovery credential to the current account |
| `RecoverWithEmailAsync(email, password, ct)` | Sign in to a linked account from anywhere |
| `GetRecoveryEmailAsync(ct)` | The linked address, or `null` if the account is device-only |
| `IsRecoverableAsync(ct)` | Convenience boolean over the above |
| `UnlinkEmailAsync(email, password, ct)` | Detach it. Destructive — see below |
| `AuthenticateEmailAsync(email, password, create, ct)` | Low level. Prefer the two above |

`LinkEmailAsync`, `UnlinkEmailAsync` and `GetRecoveryEmailAsync` all act on the account the
current session identifies, so they throw `InvalidOperationException` when there is no valid
session. Authenticate first.

## The trap in `create: true`

`AuthenticateEmailAsync` takes `create` with **no default value**, deliberately. It used to
default to `true`, which is the dangerous value for the recovery case:

> With `create: true`, an email Nakama does not recognise produces a brand-new empty account
> and a completely successful-looking login.

A player who mistypes their address while recovering lands in a fresh character with no
items and no progress, and *nothing reports an error*. The client authenticated. The gateway
resolved an identity. The session is valid. It is simply the wrong account — and by the time
anyone notices, the player believes their character was deleted.

`RecoverWithEmailAsync` exists so that the recovery path cannot get this wrong: it pins
`create` to `false`, turning an unknown email into a loud `ApiResponseException` instead of a
silent new account. Use it. `AuthenticateEmailAsync` is for a deliberate sign-up flow, where
`create: true` is what you actually mean.

## Failure modes worth handling in UI

| Situation | What happens | What the player should see |
|---|---|---|
| Unknown email during recovery | `ApiResponseException` | "No account found for that email" — never silently create one |
| Wrong password | `ApiResponseException` | "Wrong email or password." |
| Email already on another account, during link | `ApiResponseException` | "That email is already in use." Nakama refuses to merge, which is correct — merging two characters is not a decision a client can make |
| Link attempted with no session | `InvalidOperationException` | A bug, not a player error. Authenticate first |
| Empty email or password | `ArgumentException` | Validate in the form before calling |

## What ships

Both halves of recovery are player-facing in MainScene. All three pieces are MVVM on
`com.cuvara.uitoolkit` 0.12, pushed on the scene's one `IScreenNavigator`, and talk to Nakama
only through the `IAccountService` seam (`Assets/Scripts/UI/Account/IAccountService.cs`), so
the ViewModels never see a Nakama type and the EditMode tests drive them with a fake
(`Assets/Tests/Editor/Account/FakeAccountService.cs`).

| Piece | Files | Registration (`MainSceneInstaller`) |
|---|---|---|
| Account seam | `MainSceneInstaller.NakamaAccountService` over `NakamaSessionService` | `Register<NakamaAccountService>(Lifetime.Singleton).As<IAccountService>()` |
| "Secure your account" popup | `SecureAccountViewModel`, `SecureAccountView`, `Assets/UI/Account/SecureAccount.uxml` (Addressables key `SecureAccount`) | `RegisterPopup<SecureAccountViewModel, SecureAccountView>(SecureAccountView.AssetKey)` (modal, dims below) |
| HUD entry button | `AccountEntryViewModel`, `AccountEntryView`, `Assets/UI/Account/AccountEntry.uxml` (key `AccountEntry`), hosted by `MainSceneInstaller.AccountEntryPoint` | `RegisterEntryPoint<AccountEntryPoint>()` |
| "Recover your account" screen | `RecoverAccountViewModel`, `RecoverAccountView`, `Assets/UI/Account/RecoverAccount.uxml` (key `RecoverAccount`) | `RegisterScreen<RecoverAccountViewModel, RecoverAccountView>(RecoverAccountView.AssetKey, ScreenOptions.None)` |

### Link: the "Secure account" button and popup

While a valid session exists, a "Secure account" button shows at the bottom-right of the
screen (the gameplay panel occupies the top-right). It opens the "Secure your account" popup;
a second click while the navigator is busy, or while the popup is already on top, does
nothing.

The popup loads `GetRecoveryEmailAsync` when it opens, showing "Please wait..." meanwhile:

- **Linked:** "Secured with `<address>`", the fields and Link disabled. The address shown
  is the one Nakama returns for the player's own account.
- **Device-only:** "Your account is not secured yet…", the email and password fields and
  Link enabled. A successful `LinkEmailAsync(email, password)` shows "Account secured. You
  can recover it on any device with `<address>`.", clears the password and disables Link.
- **No session** (or a 401 on the read): "Sign in before securing your account."
- **Read failed:** the failure's wording, Link stays disabled; reopening the popup retries.

Closing the popup cancels a pending request, and a cancelled request shows no error. Linking
is additive: the device id keeps working and the session does not change.

**The entry button is its own UIDocument.** `GameplayPanelDriver` belongs to other work, so
the button is not part of the gameplay panel: `AccountEntryPoint` creates a separate
`UIDocument` on the same `Resources/GameplayPanelSettings` at sorting order 10, below the
navigator's layers (`EconomyUiHost`, 20), so the popup always draws over the button. In
batchmode nothing is created; missing panel settings or a layout that does not load is one
`[Account] secure account entry not shown: …` warning and no button, like the gameplay
panel. Folding the button into the gameplay panel is a follow-up for whoever owns that
driver.

### Recover: the Login screen's "Forgot password / recover account"

The Login screen's `Recover` command is live: while the Login screen is idle it pushes the
"Recover your account" screen over it (`ScreenOptions.None`, the Login screen's options, so
it lands in the same layer and covers it). The screen calls `RecoverWithEmailAsync` only,
which pins `create` to `false`: an unknown email is "No account found for that email.",
never a new account.

On success the screen completes the Login screen's `LoginGate` with `LoginMethod.Email` and
the recovered user id, then pops itself and the Login screen. `MainSessionDriver` is already
waiting on that gate, so it continues with the recovered session and never runs a device
login after it. Any failure shows on the screen and leaves the gate open, so the player can
retry or go Back. Back cancels a pending request and completes nothing.

## Validation

`CredentialRules` (`Assets/Scripts/UI/Account/CredentialRules.cs`) checks the form before
any request, so a malformed form never reaches Nakama. The email is trimmed; the password is
checked as typed.

| Rule | Bound | Message | Where |
|---|---|---|---|
| Email shape | one `@`, a non-empty local part, a `.` inside the domain with text on both sides, no whitespace | "Enter a valid email address." | link and recover |
| Email length | 10 to 255 characters (Nakama's bounds) | "Email must be 10 to 255 characters." | link and recover |
| Password minimum | at least 8 characters (Nakama's minimum) | "Password must be at least 8 characters." | link and recover |
| Password maximum | at most 128 characters (this client's rule) | "Password must be at most 128 characters." | link only |

The 128-character cap applies to new links only: an account linked elsewhere may carry a
longer password, and the lower bounds cannot lock anyone out because Nakama itself rejects
an email sign-in outside them. Both password fields are masked in the UXML and again in the
View's constructor (`isPasswordField = true`), so a layout edit cannot unmask them.

## Error mapping

`MainSceneInstaller.NakamaAccountService.MapFailure(exception, operation)` turns every
failure except a cancellation into an `AccountException` carrying an `AccountFailure`; the
screens word it with `AccountMessages`. `OperationCanceledException` passes through unchanged.

| Source | Failure | Player sees |
|---|---|---|
| `ApiResponseException` 400 | `InvalidInput` | "Check your email and password." |
| `ApiResponseException` 401 on a recovery sign-in | `WrongPassword` | "Wrong email or password." |
| `ApiResponseException` 401 on the read or the link (the session token was refused) | `NoSession` | "Sign in before securing your account." |
| `ApiResponseException` 404 | `UnknownAccount` | "No account found for that email." |
| `ApiResponseException` 409 | `EmailInUse` | "That email is already in use." |
| `ApiResponseException` 408, 5xx, or status 0 or below (transport failure) | `Network` | "Could not reach the server. Try again." |
| `InvalidOperationException` (no valid session) | `NoSession` | "Sign in before securing your account." |
| `ArgumentException` (empty email or password) | `InvalidInput` | "Check your email and password." |
| `TimeoutException`, `HttpRequestException`, `WebException` | `Network` | "Could not reach the server. Try again." |
| Anything else | `Unknown` | "Something went wrong. Try again." |

The 401 split is the reason `MapFailure` takes the operation: only the recovery sign-in
sends a password Nakama checks, so a 401 anywhere else means the session expired, not that
the player typed something wrong. Tests: `Assets/Tests/Editor/Account/NakamaAccountServiceTests.cs`.

## No credential reaches a log

The email and password live in two ViewModel properties and are passed on to Nakama, nothing
else:

- No account type writes either to `Debug.Log` (or `LogWarning` / `LogError`). The entry
  point's warnings name the reason and the exception type only.
- `AccountException`'s message names the operation, the failure and the HTTP status only.
  It never includes the email, the password or the original exception's message, because an
  unobserved-exception reporter may log it (asserted by
  `MapFailure_Message_NeverContainsTheEmailOrPassword`). The original exception stays
  available as `InnerException` for a debugger.
- The ViewModels never copy either value into `Error` or `Status`. The only address ever
  shown is the linked one Nakama returns for the player's own account.
- `NakamaSessionService.LinkEmailAsync` logs the user id on success, not the address.

Prompting for the link at a natural milestone rather than at first launch is still the
better pattern: a player who has invested nothing will decline, and a player who has
invested something has a reason to say yes. Today the button is always visible while signed
in; a milestone prompt is a product follow-up.
