# UI architecture contract

Authoritative for all UI work in this client. Set by the project owner on 2026-08-21.
Where this file and a habit disagree, this file wins.

## The rule in one line

**Use the correct UI technology for each responsibility** — not "UXML everywhere".

| Kind of UI | Technology |
|---|---|
| Screen / application UI | UI Toolkit — UXML + USS + MVVM + VContainer |
| World-space and combat UI | Prefab / uGUI |

UI Toolkit is the **default** for screens. Do not create a Canvas + GameObject + prefab
screen without a technical reason.

## uGUI is not legacy

This is the half that gets misread, so it is stated first. The prefab/uGUI path is
**permanent and preferred** for:

world-space UI · combat UI attached to entities · HP bars above characters and enemies ·
damage numbers · heal numbers · floating text · target indicators · NPC interaction
indicators · boss world-space UI · anything needing a `Transform` or world position ·
anything driven by `Animator` · anything driven by DOTween · anything needing
`ParticleSystem`/VFX · anything pooled and spawned/despawned frequently in the world.

Do not convert these to UXML to satisfy a default. Architecture serves technical
requirements, not ideology. Nothing in any document should describe uGUI here as legacy.

## Layers, and what each may know

```
UI Toolkit  ->  View  ->  ViewModel  ->  Service  ->  Repository / ECS / Network
```

Dependencies run one way, down that list. Never reverse one without written justification.

**UXML** — structure only: element hierarchy, labels, buttons, images, ListView,
ScrollView, containers, and the names/classes the View queries. No business logic, no
network calls, no ECS queries, no state mutation, no domain rules.

**USS** — presentation only: layout, spacing, sizing, typography, colour, borders,
backgrounds, states, shared component and theme styles. Prefer reusable classes over
duplicated blocks. No logic of any kind.

**View** — the adapter between UI Toolkit and the ViewModel (MVVM, com.cuvara.uitoolkit,
`Documentation~/MVVM.md`). It derives `BaseBindableView<TViewModel>`, knows `VisualElement`,
`Button`, `Label`, `ListView`, the UXML structure and the USS classes, and declares its
bindings once in `OnBind(vm, b)`: `b.Text`, `b.Visible`, `b.OneWay` (with converters for UI
types), `b.Value` (TwoWay, input fields only), `b.Command` for buttons and `b.List` for
`ListView`s. Paths are always `nameof(...)`; there is no `<Bindings>` block in UXML. It holds
**no** business rules, network logic or gameplay logic, and it raises no C# events.

**ViewModel** — presentation and application logic. Owns the screen's state as notifying
`[CreateProperty]` properties (`BindableViewModel.Set` raises only on change), its lists as
`BindableList<T>`, and its actions as `UICommand` / `AsyncUICommand`. Asks services for data
and sends them requests. A navigator screen derives `BaseScreenViewModel[<TModel>]` and loads
in `OnInitializeAsync`, subscribing to services on the screen's `ScreenSubscriptions`; a panel
hosted outside the navigator derives `BindableViewModel` and its host calls `view.Bind(vm)`.
It must **not** depend on `UIDocument`, `VisualElement`, `Button`, `Label`, UXML or USS, and it
has no reference to its view. Never inject a `UIDocument` into a ViewModel; that type belongs
to the View boundary.

The client pins `com.cuvara.uitoolkit` v0.14.0, which adds the opt-in `[ObservableProperty]` /
`[UICommand]` source generator. The client's ViewModels do not use it: their properties and
commands are hand-written.

**Service** — application and gameplay logic. Knows nothing about UI Toolkit. May talk to
ECS, repositories, the network layer and persistence.

**ECS/DOTS** — simulation and data. **ECS must never manipulate UI Toolkit.** Not
`VisualElement`, not `Button`, not `Label`. The path is:

```
ECS -> bridge system -> sink (writes the ViewModel) -> ViewModel <- View bindings -> UI Toolkit
```

There is also a hard technical reason reinforcing that boundary, verified against the
installed 6000.6.7f1 assembly rather than assumed (first on the previous 6000.3 editor; re-checked on
2026-11-30 by walking the base-type chain in the metadata of
`Editor/Data/Managed/UnityEngine/UnityEngine.UIElementsModule.dll`, which gives
`VisualElement` → `Focusable` → `CallbackEventHandler` → `System.Object`; as a control,
`PanelSettings` in the same assembly resolves to `UnityEngine.Object`, so the check can
detect one): `VisualElement` is plain managed C#, not
a `UnityEngine.Object`, so it cannot be touched from `ISystem`, `IJobEntity`, Burst or any
worker thread at all. The adapter therefore runs on the main thread and hands over a plain
ViewModel — no `VisualElement`, no `VisualTreeAsset`, no `UIDocument` in it.

## Screen layout loading and safe areas

`AddressableAssetLoader` resolves UXML layouts in this order: an Addressables location for the key, then
`Resources.LoadAsync` using that key. A missing asset in both places throws `KeyNotFoundException`. Catalog visuals
remain Addressables-only. This lets layouts such as `Social/Matchmaking` and `Social/ReportPlayer` live under
`Resources` without requiring Addressables entries.

In-game UI Toolkit documents call `DocumentSafeArea.Attach` after their views are added. The helper applies
`Screen.safeArea` padding and, on Android, stable system-bar and display-cutout insets so controls remain inside the
safe content box even while system bars are revealed. It refreshes on geometry changes and polls for safe-area or
orientation changes. Current attachments are the HUD/gameplay document, the account entry document (hosting the
"Secure account" button), the session-status overlay, and the economy document (with its fallback document covered
by the same host).

**Always-on views mount through `EntryDocument.Mount`.** An always-on view in its own `UIDocument` (HUD entries,
gameplay panel) must be mounted with `Scripts.UI.Hud.EntryDocument.Mount`, never by calling `view.Show()` last.
`Show()` makes the view root pickable (`pickingMode` `Position`), and a full-screen pickable root swallows taps
aimed at another document on the same panel. `Mount` re-applies `Ignore` after `Show`, so only the controls
(Buttons) take picks. Screens on the navigator are unaffected because the navigator owns picking.
`EntryDocumentPointerTests` sends real pointer events through the shared panel in both document orders.

## Dependency injection

VContainer is the composition root. Constructor injection for plain C# classes:

```csharp
public sealed class InventoryViewModel : BaseScreenViewModel
{
    private readonly IInventoryService service;

    public InventoryViewModel(IInventoryService service)
    {
        this.service = service;
        this.Use = new UICommand<string>(id => this.service.UseAsync(id, this.Lifetime).Forget());
    }

    public BindableList<InventoryRow> Rows { get; } = new();

    public UICommand<string> Use { get; }
}
```

No service locators. No static globals beyond what the existing architecture already
requires.

## Screen layout on disk

```
Assets/UI/Screens/Inventory/
    Inventory.uxml
    Inventory.uss
    InventoryView.cs           (BaseBindableView<InventoryViewModel>)
    InventoryViewModel.cs      (BaseScreenViewModel)
    InventoryRowView.cs        (BaseBindableItemView, if the screen has a list)
    IInventoryService.cs       (if screen-specific)
    InventoryService.cs
```

Unrelated gameplay logic does not live in the UI folder.

## Reusable components

```
UI/Core/         UIManager, UIScreen, UIContext, UIEvents
UI/Components/   ItemSlot, TabButton, StatRow, CurrencyDisplay, Tooltip,
                 CharacterCard, ProgressBar, Notification
```

A component is `Component.uxml` + `Component.uss` + `ComponentView.cs` (+ `ComponentViewModel.cs` when it has state).
Screens compose components; they do not re-implement them.

## Lists and data-heavy UI

Inventory, quests, guild members, friends, mail, leaderboard, shop — use `ListView`
virtualization. Never instantiate hundreds of GameObjects to represent data, and never do
this per frame:

```
Clear() -> create 100 elements -> destroy 100 -> recreate 100
```

Update only what changed, or recycle. Bind lists with `b.List(listView, vm.Rows, () => new RowView(...))`:
rows are made once per visible slot, and a `BindableList` change refreshes the list. Swap
contents with `ReplaceAll` on the same instance, and only when a row actually changed.

## Performance

UXML is a definition format; it does not make UI fast by itself. Cost comes from tree size,
layout complexity, style resolution, rebuild frequency, rendering, textures, fonts, element
count and update frequency.

Keep trees small. Reuse components. Virtualize long lists. Update on data change, not per
frame. Cache element references instead of re-querying the tree. Profile before optimising,
and do not optimise prematurely.

## Navigation

One navigation abstraction, centralised — open, close, replace, push, pop, screen stack,
modals. **Do not scatter `SetActive(true/false)` through gameplay code, and do not introduce
a second navigation system** beside the one that already exists. Follow the existing API.

## The one navigation system is the package's

`com.cuvara.uitoolkit` owns screen navigation. `IScreenNavigator` is the single abstraction;
there is no second one and there must not be.

GameFoundation is not part of this client. `Packages/com.gdk.core` (and `Packages/com.gdk.3rd`)
were removed on 2026-12-25; before that its screen flow was never wired here. No second MVVM
base exists: screens use the package's ViewModel and View types below.

So:

- **Do not bring in a second screen-flow system** (for example GameFoundation's `ScreenManager`
  via `RegisterScreenManager()`). Doing it makes the navigator count two, and this section is
  the only thing standing between a contributor and that.
- New screens are a package `BaseScreenViewModel` plus a `BaseBindableView`, are registered with
  `RegisterScreen<TViewModel, TView>(key)`, and are opened through `IScreenNavigator`
  (`PushAsync<TViewModel, TModel>(model)`). The package's earlier presenter bases were
  deprecated in 0.12 and removed in 0.13 (see its `MIGRATION-0.13.md`); MVVM is the only screen
  pattern and the client has no screen left on the old one.
  The social screens (zone chat, friends, guild) are registered this way in `MainSceneInstaller`;
  see `docs/SOCIAL.md`.
- Nothing in the package may reference GameFoundation. `check_standalone.py` enforces that
  direction in CI; nothing enforces the direction described here, so it is a review
  responsibility.

**Why the asymmetry matters:** the package cannot depend on GameFoundation and a gate proves it.
The reverse — this project quietly acquiring a second navigation system — has no gate at all,
because it is a fact about what the game *registers* at runtime rather than about what any file
references. A grep for `RegisterScreenManager` in `Assets/` returning nothing is the check, and
it is a human one.

## Login screen

The first screen a person sees in MainScene, and the template for a pre-authentication screen.
Files: `Assets/UI/Login/Login.uxml` + `Login.uss` (Addressables key `Login`),
`Assets/Scripts/UI/Login/` (`LoginViewModel`, `LoginView`, `LoginGate`, `ILoginService`,
`LoginResult`, `LoginMethod`), the decision in `Assets/Scripts/Session/LoginPolicy.cs`, the
wiring in `MainSceneInstaller` and `MainSessionDriver`.

**MVVM, no model.** `LoginViewModel : BaseScreenViewModel` holds `Email`, `Password`, `Error`,
`Busy`/`Idle` and three commands: `PlayAsGuest` (device authentication), `SignInWithEmail`
(email and password, existing accounts only: `create: false`) and `Recover`, which pushes the
"Recover your account" screen (`RecoverAccountViewModel`) over the Login screen and is enabled
while no request is in flight (see `docs/ACCOUNT-RECOVERY.md`). `LoginView :
BaseBindableView<LoginViewModel>` is the only login type that knows UI Toolkit. The
ViewModel authenticates through `ILoginService`, which the DI assembly implements over
`NakamaSessionService` (`NakamaLoginService`), so the ViewModel never sees a Nakama type and the
tests drive it with a fake.

**Registration.** `MainSceneInstaller` registers `LoginGate` (scene singleton),
`NakamaLoginService` as `ILoginService`, the error wording as a `Func<Exception, string>`
instance (`MainSceneInstaller.DescribeLoginFailure`, which is `SessionFailureMapper.Describe`
with a fallback for an empty message) and `RegisterScreen<LoginViewModel, LoginView>(LoginView.AssetKey,
ScreenOptions.None)`: a full screen in the show layer of the scene's one `ScreenNavigator`,
below the Shop modal. The `Func` is registered on purpose: VContainer resolves every constructor
parameter and does not honour the ViewModel's optional `describe = null`, so without it the
screen would fail to open. No second navigator, no GameFoundation screen flow.

**The gate.** A successful sign-in completes `LoginGate` with a `LoginResult` (method and user
id) and pops the screen. A failure stays on the screen's `Error` line and leaves the gate open,
so the player can try again. Closing the screen cancels a pending request.

**Who waits, and the auto-login rule.** `MainSessionDriver.Start` asks
`LoginPolicy.ShouldAutoLogin(settings, LoginPolicy.TestLabBuild, Application.isBatchMode)`
once. The first clause that applies decides:

1. an explicit `-cuvara-auto-login` / `-autoLogin` / `CUVARA_AUTO_LOGIN` value, true or false;
2. a testlab build (`CUVARA_TESTLAB`): automatic;
3. a batchmode player: automatic;
4. an explicit device id (`-cuvara-device`, which `run-clients.sh` and `verify-multiclient.sh`
   always pass): automatic;
5. otherwise the Login screen.

Automatic logs `[DOTSNet] login: automatic (<reason>)` and runs exactly the device-auth flow the
driver always ran. The screen path logs `[DOTSNet] login: waiting for the login screen`, waits
for the scene's UI layers (`EconomyUiHost.CanShowScreens`, at most 10 s), pushes `LoginViewModel`,
awaits the gate, logs `[DOTSNet] login: <Guest|Email> chosen`, and then runs the same
`MainSessionFlow`. In that flow, device authentication returns the screen's user id instead of
authenticating again, because `NakamaSessionService` already holds the session and a device
login would replace an email login. The `Authenticating` / `Auth OK` / `IN WORLD` markers are
therefore printed as before, and a Retry from the session overlay reuses the held session. Errors
after the choice (gateway, game server, kicks) surface through the existing SessionStatus
overlay. A Login screen that cannot open (no UI layers, push failed) logs an error and falls back
to the automatic device login rather than leaving the player in an empty scene.

Tests: `Assets/Tests/Editor/Login/` (`LoginPolicyTests`, `LoginViewModelTests`,
`LoginDriverTests`).

## Character picker

The screen between the Login screen and the gateway token: the player picks, creates or deletes
a roster character (ADR-31) and the session plays the one picked. Files:
`Assets/UI/Characters/CharacterPicker.uxml` + `CharacterPicker.uss` (Addressables key
`CharacterPicker`), `Assets/Scripts/UI/Characters/` (`CharacterPickerViewModel`,
`CharacterPickerView`, `CharacterPickerGate`, `ICharacterRosterService`, `CharacterRosterEntry`,
`CharacterRosterSnapshot`, `CharacterPickResult`, `CharacterNameRules`, `CharacterRow`,
`CharacterRowView`), the wiring in `MainSceneInstaller` and `MainSessionDriver`.

**Flow position.** `MainSessionFlow` authenticates (`Auth OK`), then runs its character step,
then asks for the gateway token and connects. On the interactive path the character step is the
picker: the driver logs `[DOTSNet] character picker: waiting for the player`, waits for the
scene's UI layers (at most 10 s, as the Login screen does), pushes `CharacterPickerViewModel`
and awaits `CharacterPickerGate`. The token is minted only after the gate completes, so it
carries the picked `cid`. The flow's own `[DOTSNet] character: ...` marker is printed as before;
the driver adds one line naming the choice, `[DOTSNet] character picker: <picked|created|reusing>
'<name>' (<id>)`.

**The seam.** The ViewModel calls `ICharacterRosterService` (`ListAsync`, `CreateAsync`,
`DeleteAsync`) and never sees a Nakama type. `MainSceneInstaller.NakamaCharacterRosterService`
implements it over `Scripts.Nakama.Characters.CharacterService` on the session the Login screen
authenticated; create takes the lowest free slot. Every failure except a cancellation leaves as
a `CharacterException` whose message is the player-facing line
(`MainSceneInstaller.DescribeRosterFailure`): the character module's refusals (invalid name,
roster full, character not found, rate limited, concurrent change, unauthenticated) are worded
for a player, a transport failure asks to check the connection, and any other refusal keeps the
server's text. The ViewModel's `describe` parameter resolves to the scene's
`Func<Exception, string>` (the Login screen's), which passes that message through.

**Registration.** `MainSceneInstaller` registers `CharacterPickerGate` (scene singleton),
`NakamaCharacterRosterService` as `ICharacterRosterService` and
`RegisterScreen<CharacterPickerViewModel, CharacterPickerView>(CharacterPickerView.AssetKey,
ScreenOptions.None)`: a full screen in the Login screen's layer of the scene's one navigator.

**The gate.** `CharacterPickerGate` has `LoginGate`'s semantics: the screen completes it once
(`Play`, with a `CharacterPickResult`), every waiter sees that result, continuations run
asynchronously, and a cancelled wait ends that wait only. The driver applies the result exactly as
the automatic selection does (`MainSessionDriver.ApplyCharacter`): the same id in
`CharacterSelectionState.CharacterId` (the token's `cid`) and `NetworkClient.CharacterId` (the
enter-world `character_id`), or the gateway answers `character_mismatch`, and the id becomes the
account's last-used character on this device. The driver never calls `Reset`: the completed gate
is the held choice, so a Retry from the session overlay finds it completed, reuses the character
and does not show the picker again. `Reset` on an open gate changes nothing, so no waiter is
orphaned; it exists for returning to the picker later (for example after signing out).

**Skip rules.** The picker shows only when both hold (`MainSessionDriver.ShowsCharacterPicker`):

1. the Login screen authenticated (the interactive path: `LoginPolicy` chose the screen and the
   screen opened);
2. no character was requested explicitly (`-cuvara-character` / `CUVARA_CHARACTER` empty).

The automatic login (testlab, batchmode, the multi-client harness, `-autoLogin`) and the flag
path keep `CharacterSelection.Decide` unchanged and never push the picker; the flag path on the
interactive login logs `[DOTSNet] character picker: skipped (character '<name>' requested
explicitly)`. A Login screen that fell back to the automatic login is the automatic path. A
picker that cannot open (no UI layers, push failed) logs an error and falls back to
`CharacterSelection.Decide`; later Retries stay on that fallback.

**Delete semantics.** Delete asks first (`ConfirmDialog`, through the View) and then removes the
**roster entry only**, per ADR-31: Nakama owns the roster and the game server owns the character,
so the character's state, bag and equipment stay in the game-state database. A failed create or
delete stays on the screen's `Error` line and leaves the gate open.

Tests: `Assets/Tests/Editor/Characters/` (`CharacterPickerViewModelTests`,
`CharacterNameRulesTests`, `CharacterPickerWiringTests`), plus `CharacterSelectionTests` for the
automatic selection.

## Inventory screen

The in-world inventory: the server's inventory view as a list, the selected item's details, and
Use / Equip / Unequip. Files: `Assets/UI/Inventory/Inventory.uxml` + `Inventory.uss`
(Addressables key `Inventory`, `InventoryView.AssetKey`), `Assets/Scripts/UI/Inventory/`
(`InventoryViewModel`, `InventoryView`, `InventoryItemView`, `IInventoryScreenToggle`,
`InventoryScreenToggle`), and the wiring in `MainSceneInstaller` and `GameplayPanelDriver`. The
Penpot test `Assets/UI/PenpotTest/` inventory layout is a test asset and a visual reference
only; nothing loads it.

**MVVM.** `InventoryViewModel : BaseScreenViewModel` holds the rows, the selection, the
empty-state, busy and error lines, and the commands; it knows no UI Toolkit type.
`InventoryView : BaseBindableView<InventoryViewModel>` binds the `ListView` (one
`InventoryItemView` per row), the detail panel and the buttons. Opening the screen subscribes to
`IInventoryService.Changed` and the content download on the screen's `ScreenSubscriptions` and
asks the server for a fresh view (opcode 1) without awaiting it; closing it unsubscribes and
cancels every pending request.

**Server view only (ADR-10).** Rows come from `InventoryRows.Build(service.Current, content)`,
and they change only when the server's new view arrives (the opcode 1 answer, or push 100 after
equip, unequip or use). Every command calls the matching `IInventoryService` method, which sends
it over `IGameplayCommandChannel` (Use opcode 5, Equip 3, Unequip 4, Refresh 1); nothing on the
client changes a count or applies an effect. The row's `Can*` flags only enable buttons; the
server decides whether a request succeeds, and a refusal shows as a short line
(`InventoryViewModel.DescribeError`).

**Use asks first.** Use consumes the stack, so it opens the package's `ConfirmDialog`
("Use <name>?") through the View before it sends anything. Without a bound View the ViewModel
declines every confirmation, so a consume is never sent unconfirmed.

**No Drop.** The gameplay protocol has no drop opcode (`GameplayOpcodes` 1-8: inventory,
pickup, equip, unequip, use, shop list, buy, sell), so the screen has no Drop button and the
client fakes none. A drop needs a server opcode first (wire-contract).

**Registration.** `MainSceneInstaller` registers
`RegisterScreen<InventoryViewModel, InventoryView>(InventoryView.AssetKey, ScreenOptions.Modal)`
next to the Shop (same modal layer of the scene's one navigator) and
`InventoryScreenToggle` as `IInventoryScreenToggle` (scene singleton). The ViewModel resolves
the scene's `IInventoryService` and the root's `GameContentService`.

**The toggle path.** The **I** key (`IGameplayInputSource.InventoryTogglePressed`) is read in
`GameplayPanelDriver.Tick()`. With an `IInventoryScreenToggle` injected, the driver calls
`Toggle()`; `InventoryScreenToggle` pops the screen when `IScreenNavigator.Top` is the
`InventoryViewModel`, and otherwise pushes `InventoryViewModel`. A press while the navigator
`IsBusy`, or while the toggle's own previous push or pop runs, is skipped, not queued. A
cancellation is ignored; any other failure is logged once (`[Inventory] inventory screen did not
open|close (<exception type>)`) and never thrown into the tick. With no toggle injected the driver
keeps the gameplay panel's own inventory section toggle (`GameplayPanelViewModel.ToggleInventory`).
When another screen covers the inventory screen, a press pushes the inventory screen again
rather than reaching under the cover.

Tests: `Assets/Tests/Editor/Inventory/` (`InventoryViewModelTests` for the server view, the
commands, the empty state and refusals; `InventoryScreenToggleTests` for push, pop, busy skip,
logging and the registration), plus `InventoryTests` for the service and the gameplay panel.

## Settings screen

Settings is a modal UI Toolkit screen opened from the lower-left HUD button while signed in.
Its entry document uses `Resources/GameplayPanelSettings` at sorting order 10, below the
navigator document at order 20. The entry attaches `DocumentSafeArea`, and its full-screen
containers ignore picking so only the button receives input. The screen uses the navigator's
safe-area host. Its button, controls and radio rows have a 256-pixel minimum height in the
1920x1080 reference layout; at the 720-pixel phone width this scales to 96 physical pixels.
The screen body scrolls while Back stays outside the scroll content. Device rendering and
landscape behavior have not yet been verified.

**MVVM and persistence.** `SettingsViewModel` and `SettingsView` live in
`Assets/Scripts/UI/Settings/`; the UXML and USS live under
`Assets/UI/Settings/Resources/Settings/`. The screen is registered as
`RegisterScreen<SettingsViewModel, SettingsView>(SettingsView.AssetKey, ScreenOptions.Modal)`
with key `Settings/Settings`. The package's `Cuvara.UIToolkit.Flow.SettingsModel` owns loading
and saving settings through PlayerPrefs; the ViewModel and View do not implement a second
persistence path. Opening Settings only loads and normalizes display values in memory: it
does not save preferences or apply runtime changes. With no saved master-volume or quality
key, the shown value comes from `ISettingsRuntime.CurrentMasterVolume` (`AudioListener.volume`)
or `CurrentQualityLevel` (`QualitySettings.GetQualityLevel()`), respectively. This keeps a
fresh client on its active platform level (Low on Android, PC on Standalone) instead of using the package's default index 2.
Invalid saved values are normalized for display without rewriting them on open. Volume changes
apply only audio live, without saving during a drag. The final volume is saved when Settings
closes (including navigator Back) or a quality/language selection commits. A quality selection
applies only the selected quality level and saves; a language selection only saves. Closing
without pending edits and unchanged input values do not save or apply anything.

At scene startup, `SettingsEntryPoint.Start` restores saved volume and quality once before
creating the HUD entry. If neither key exists it applies nothing; if only one exists, the
other value retains its live runtime value. Startup does not save. The runtime adapter accepts
only master volume and quality, writing `AudioListener.volume` and calling
`QualitySettings.SetQualityLevel(level, true)`. It never calls `SettingsModel.Apply`, never
assigns `Screen.fullScreen`, and never assigns `QualitySettings.vSyncCount`. Quality presets
still take effect through Unity's normal quality-level API. The package's `Save` writes all
seven settings keys, but fullscreen and VSync are not controls on this screen or applied by
this adapter. Batchmode remains headless and skips the HUD entry and startup restore.

- **Master volume** is clamped to 0..1 and applied immediately through
  `ISettingsRuntime.ApplyMasterVolume`. `SettingsModel` saves the final value on screen close
  or when a quality/language selection commits.
- **Graphics quality** shows up to the first four Unity quality levels, preserving Unity's
  index order because `SettingsModel` supports indices 0..3. The project order is Mobile,
  PC, Low: Low is appended after PC to preserve the indices of existing saved preferences.
  Android's `QualitySettings.names` exposes Mobile and Low, with Low the Android default
  (a saved choice still wins; see DEVICE-BENCHMARK.md, "Android frame pacing and default quality").
  Low uses render scale 0.7, shadows off, LOD bias 0.5, half-resolution textures
  (`globalTextureMipmapLimit: 1`) and no MSAA. Selection is saved through the model under
  `settings.graphics_quality` and applied through `ISettingsRuntime.ApplyQualityLevel`, without
  reapplying audio. `ApplySavedPreferences` restores the selection at the next startup;
  loading clamps saved indices to the available platform levels, including a two-level Android build.
- **Language** currently offers English only and stores language code `en` through the model.
  The client has no shipped translation table or localized catalog JSON; OS language detection
  is metadata and does not provide translated client content. Other locale strings in tests
  are fixtures, not shipped choices.
- **Logout** asks for confirmation, then `ISettingsSession` calls the existing Nakama
  `SignOut`, disconnects the network client, and reloads the active scene. The session driver
  shows Login afterwards. Auto-login under batchmode and harness flags remains expected; use
  the existing `-cuvara-auto-login 0` or `CUVARA_AUTO_LOGIN=0` override for a phone check that
  needs to stay on Login. Back first dismisses the confirmation; otherwise it closes Settings,
  and is consumed while logout is running.

**Resources and theme.** Layout keys `Settings/Settings` and `Settings/SettingsEntry`, and
theme sheets `Settings/SettingsLight` and `Settings/SettingsDark`, resolve from Resources.
The layouts use semantic `--cuvara-*` theme tokens. A single `CuvaraThemeService` registers
the light and dark mode sheets. The running client selects dark only; there is no theme
picker or saved theme preference. Switching the shared theme service's mode sheet also
updates a bound Settings screen. Screen theme registrations are released with their ViewBindings on
unbind; the entry host releases its document and remaining roots on disposal. These assets
use Resources rather than requiring Addressables entries because this authoring checkout has
no Unity Editor available to create or validate Addressables configuration; Resources keys
are directly loadable in this workflow.

The HUD entry is open-only: it pushes Settings when another screen is on top, and ignores a
press while the navigator is busy, an open is in flight, or Settings is already on top. A
duplicate delivered click therefore cannot pop the screen; the screen's Back button closes it.
Every opener invocation writes one Info line, `[Settings] entry pressed: opening`,
`[Settings] entry pressed: ignored (opening)`, `[Settings] entry pressed: ignored (busy)`, or
`[Settings] entry pressed: ignored (already open)`. A disabled or unreached button does not
invoke the opener and has no per-press line. The first tap also writes
`[Settings] first tap at (x, y) picked <element> in <document> (entry button hit: <bool>)`
(`SettingsTapDiagnostic`, removable) to show what the pointer reached. Alongside that line,
`[Settings] picked <element> (<pickingMode>)` reports the picked element's name (its type name
when unnamed, `<none>` when null) and its `Position` or `Ignore` picking mode. Null picks use
`Ignore`. Both lines share the existing one-shot first-tap path.

Tests: `Assets/Tests/Editor/UI/Settings/` (`SettingsViewModelTests` covers load-only opening,
the shipped choices, live defaults, normalization without writes, unchanged inputs,
independent runtime apply counters, volume dragging without writes, commit on close/selection,
confirmation, logout and Back; `SettingsScreenOpenerTests` covers open-only and duplicate/busy
presses. A PlayMode binding test clicks the real bound HUD entry twice and checks that only one
push occurs and Back closes Settings. Persistence tests reload `SettingsModel` and cover startup
restore with zero, one or both saved runtime values, plus the private PlayerPrefs key coupling between
the package's `Save` and the runtime adapter). `SettingsViewTests` checks TwoWay bindings on
the three inputs only, the two Android radio choices, and binding release on unbind.
`SettingsAndroidQualityTests` covers Mobile/Low listing, Low apply and PlayerPrefs startup
restore, two-level clamping, global index stability, the real project's Android Low inclusion
and Low default, and named/unnamed/null/Ignore picked-line formatting.
The `SettingsViewTests` shared-theme regression drives the
production activation hook on the real layout, switches dark to light, checks the attached
mode sheet, and verifies unbind stops subsequent theme updates. This proves sheet wiring,
not rendered colors; per-mode screenshots still require a live panel. Unity tests run in PR
CI and were not run in this fix session. Device rendering, touch interaction and the complete
logout-to-Login flow remain unverified on a phone.

## Party screen

The in-world party screen: create a party, join one by its party id, see its members (the
leader marked, the player marked "you"), refresh, and leave. Files: `Assets/UI/Party/Party.uxml` +
`Party.uss` (Addressables key `Party`, `PartyView.AssetKey`), `Assets/Scripts/UI/Party/`
(`PartyViewModel`, `PartyView`, `PartyMemberRow`, `PartyMemberRowView`, `PartySnapshot`,
`IPartyClient`, `PartyClientException`, `IPartyScreenToggle`, `PartyScreenToggle`), and the wiring
in `Assets/Scripts/DI/PartySceneDriver.cs` (`PartySceneDriver`, `NakamaPartyClient`) and
`MainSceneInstaller`.

**MVVM.** `PartyViewModel : BaseScreenViewModel` holds the member rows, the party id, the
"n/4" count, the join field, the busy and error lines, and the Create / Join / Leave / Refresh /
Close commands; it knows no UI Toolkit type. `PartyView : BaseBindableView<PartyViewModel>` binds
the `ListView` (one `PartyMemberRowView` per row), the labels and the buttons. Opening the screen
subscribes to `IPartyClient.Changed` on the screen's `ScreenSubscriptions`, shows
`IPartyClient.Current`, and, when the player is in a party, reads it again once
(`GetAsync`) without awaiting it; closing it unsubscribes and cancels every pending call.

**Server-authoritative.** The rendered party changes only from the server's answer: the
snapshot a create, join or refresh returns, `Current` after a leave, or `Changed`. Nothing on
the client adds, removes or reorders a member. Members appear in server order, which matters:
the server hands leadership to the longest-standing member, the first one.

**Max 4 is a label.** `PartyViewModel.PartyMaxMembers` and `PartyService.MaxMembers` mirror the
server cap for the "n/4" count only. The screen renders every member the server sends and never
refuses a join because a party looks full; the server enforces the cap and refuses the join.
Create and Join are disabled while the player is already in a party (one party per player).

**The seam.** The UI assembly does not reference the Nakama assembly, so the screen talks to
`IPartyClient`. In MainScene that is `NakamaPartyClient` over the root's one `PartyService`: it
maps `PartyInfo` to `PartySnapshot`, and passes `Current`, `UserId` and `Changed` through from the
service. Because there is one `PartyService` per process, the current party is shared with
`MainSessionDriver`: a party the session flow created or joined from `-cuvara-party create|<id>`
(or `CUVARA_PARTY`) before entering the world is the party the screen shows on open.

**Refusal versus unreachable.** `PartyService`'s failures keep two kinds apart, and the screen
shows them differently:

| Failure | Thrown by `PartyService` | `NakamaPartyClient` maps it to | The screen shows |
|---|---|---|---|
| The server answered and refused (party full, no such party, already in a party; a 4xx `ApiResponseException` other than 401, 408 and 429, or a reply that is not a party) | `PartyException` | `PartyClientException(refused: true)` | only the server's own text (`ServerMessage`), shortened to one line; `PartyViewModel.RefusedText` ("The party request was refused.") when there is none |
| No session, or the call never got an answer (network, 5xx, unreachable host), or a 401 (expired session), 408 (timeout) or 429 (rate limit) | `InvalidOperationException` | `PartyClientException(refused: false)` | `PartyViewModel.UnreachableText` |
| Cancelled (the screen closed) | `OperationCanceledException` | unchanged | nothing |

The player never sees the RPC name or a status code. `PartyException.Message` and
`PartyClientException.Message` are diagnostics (`Nakama RPC 'party_join' was refused: ... (HTTP 400,
gRPC 9)`); the server's own text travels separately as `PartyException.ServerMessage` and
`PartyClientException.ServerMessage`, and a refusal detected on the client (a reply that is not
JSON, no `party_id`) has none. `PartyViewModel` writes the diagnostic to the log as a warning
(`PartyViewModel.Log`) and shows only `DescribeError`'s one line.

**Registration.** `MainSceneInstaller` registers, right after the social screens,
`RegisterScreen<PartyViewModel, PartyView>(PartyView.AssetKey, ScreenOptions.Modal)`,
`NakamaPartyClient` as `IPartyClient` (scene singleton), `PartyScreenToggle` as
`IPartyScreenToggle` (scene singleton), and `RegisterEntryPoint<PartySceneDriver>()`. The social
screens and `SocialSceneDriver` are unchanged.

**The P key.** `PartySceneDriver.Tick()` reads `Keyboard.current.pKey.wasPressedThisFrame` and
calls `IPartyScreenToggle.Toggle()`, which pops the party screen when it is `IScreenNavigator.Top`
and otherwise pushes `PartyViewModel`. A press is skipped while a UI Toolkit text field on the
top screen has focus (the same check as the social shortcuts,
`SocialSceneDriver.ShouldIgnoreShortcuts` / `IsTextFieldFocused`, so typing a "p" into the
party-id field or a chat line does not close the screen) and while the navigator `IsBusy`. The
toggle also skips a press while its own previous push or pop runs, ignores a cancellation and
logs any other failure once (`[Party] party screen did not open|close (<exception type>)`). No
other driver binds P.

Tests: `Assets/Tests/Editor/Party/` (assembly `NDC.Tests.Editor.Party`): `PartyServiceTests` and
`NakamaPartyRpcTests` for the service and its RPC seam (the `party_create` / `party_join` /
`party_leave` / `party_get` names and JSON are the nakama-rpc contract, not test data),
`PartyViewModelTests` for the screen, `PartyScreenToggleTests` for the toggle,
`NakamaPartyClientTests` for the adapter's mapping, `PartySceneDriverTests` for the P key, and the
opt-in `PartyServiceCloudTests` below.

### The CloudTest case

`PartyServiceCloudTests` (category `CloudTest`) runs `PartyService` against a live Nakama: two
fresh device accounts; the first creates a party, the second joins it, the first reads it (two
members, leader unchanged), both leave, and reading the deleted party must be a refusal
(`PartyException`), not a transport failure. It reads the server only from the environment,
never from a file:

| Variable | Meaning |
|---|---|
| `CUVARA_CLOUDTEST_NAKAMA_HOST` | Nakama host |
| `CUVARA_CLOUDTEST_NAKAMA_PORT` | Nakama HTTP port |
| `CUVARA_CLOUDTEST_NAKAMA_KEY` | Nakama server key (never logged) |
| `CUVARA_CLOUDTEST_NAKAMA_SCHEME` | optional, `http` (default) or `https` |

With any of the first three unset, every test in the class reports **Ignored** and nothing
touches the network; that is how CI and the normal EditMode suite run it. To run it, export the
variables in the shell that starts Unity (a Windows `Unity.exe` does not inherit a WSL shell's
environment) and filter on the category:

```bash
export CUVARA_CLOUDTEST_NAKAMA_HOST=<host> CUVARA_CLOUDTEST_NAKAMA_PORT=<port> CUVARA_CLOUDTEST_NAKAMA_KEY=<key>
"C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe" -batchmode -nographics \
  -projectPath <project> -runTests -testPlatform EditMode -testCategory CloudTest \
  -testResults <results.xml> -logFile <editmode.log>
```

Do not pass `-quit` with `-runTests`. Never write a real host, address or key into this document,
a script or any tracked file.

## Report-player screen

A modal that files one report about another player for a moderator to review. Files:
`Assets/UI/Social/Report/Resources/Social/ReportPlayer.uxml` + `ReportPlayer.uss` (Resources key
`Social/ReportPlayer`, `ReportPlayerView.AssetKey`; no Addressables entry), `Assets/Scripts/UI/Social/Report/`
(`ReportPlayerViewModel`, `ReportPlayerView`, `ReportPlayerRequest`, `IReportPlayerClient`,
`ReportPlayerException`, `ReportPlayerFailure`, `ReportReason`, `ReportReasons`), the RPC caller in
`Assets/Scripts/Nakama/Moderation/` (`ReportPlayerRpc`, `IModerationRpc`, `NakamaModerationRpc`,
`ModerationRpcException`), the adapter `Assets/Scripts/DI/Moderation/NakamaReportPlayerClient.cs`, and the
wiring in `MainSceneInstaller`.

**Where it opens.** Two places push it, both with `PushAsync<ReportPlayerViewModel, ReportPlayerRequest>`
and a request that names the target but no reason:

| From | Button | Request |
|---|---|---|
| Friends screen, each row (`FriendRowView`) | `report` | `TargetUserId` = the row's user id, `TargetDisplayName` = its username |
| Zone chat, each message row (`ChatMessageRowView`) | `report` | the sender's user id and username, `ChannelId` = the channel's join target (`zone.<game>.<map_id>`), `MessageId` = the message id |

The button is hidden on the player's own friend row and on the player's own chat messages, and on a
row without a user id or sender (`FriendsViewModel.CanReport`, `SocialChatViewModel.CanReport`). Both
ViewModels read the player's id from `IReportPlayerClient.UserId`; the `Report` command checks
`CanReport` again, so executing it on the player's own row pushes nothing. A push that fails shows its
message in the list screen's `Error` line. The rows are built in code, so the `SocialFriends.uxml` and
`SocialChat.uxml` layouts are unchanged.

**MVVM.** `ReportPlayerViewModel : BaseScreenViewModel<ReportPlayerRequest>` holds the target line, the
reason picked from the fixed list (`spam`, `harassment`, `cheating`, `offensive_name`, `other`; the wire
values are these ids, the display text is the screen's), the optional note with its byte counter, and the
Submit / Cancel intents. Submit is disabled while no reason is chosen, a field is over the server's byte
bound (reason 64, note 500, target, channel id and message id 128), the target is the player, a call is in
flight, or the report was accepted. One screen files at most one report.

**The seam.** The UI assembly does not reference the Nakama assembly, so the screen talks to
`IReportPlayerClient`. In MainScene that is `NakamaReportPlayerClient` over `ReportPlayerRpc`: the request
goes to `report_player` unchanged as `{"target_user_id","reason","note","channel_id","message_id"}`, and
the returned `report_id` comes back to the screen. The game is not in the payload; the server takes it
from the session.

**Failures.** The adapter maps the RPC caller's exceptions to the screen's failure kinds
(`NakamaReportPlayerClient.Map`):

| Thrown by `ReportPlayerRpc` | Becomes | The screen shows |
|---|---|---|
| `ModerationRpcException` gRPC 3 (a field blank or too long, or the target is the caller) | `ReportPlayerFailure.InvalidArgument` | `InvalidArgumentText` |
| `ModerationRpcException` gRPC 8 (burst of 3, then one per minute) | `ReportPlayerFailure.RateLimited` | `RateLimitedText` |
| `ModerationRpcException` gRPC 16 (no session user) | `ReportPlayerFailure.Unauthenticated` | `UnauthenticatedText` |
| `ModerationRpcException` with any other code; `InvalidOperationException` (no session, outage, 5xx, reply without `report_id`) | `ReportPlayerFailure.Unavailable` | `UnavailableText` |
| `OperationCanceledException` (the screen closed) | unchanged | nothing |

The player never sees the RPC name, a status code or the server's text; the diagnostic goes to the log.

**Registration.** `MainSceneInstaller` registers, after the party block,
`RegisterScreen<ReportPlayerViewModel, ReportPlayerView>(ReportPlayerView.AssetKey, ScreenOptions.Modal)`,
`ReportPlayerRpc` (scene singleton; its `[Inject]` constructor takes `NakamaSessionService`) and
`NakamaReportPlayerClient` as `IReportPlayerClient` (scene singleton). `FriendsViewModel` and
`SocialChatViewModel` resolve the same `IReportPlayerClient`.

Tests: `Assets/Tests/Editor/UI/Social/Report/` (assembly `NDC.Tests.Editor.UI.Social.Report`)
`ReportPlayerViewModelTests` for the screen; `Assets/Tests/Editor/Social/` (assembly
`NDC.Tests.Editor.Social`) `ReportPlayerRpcTests` for the payload, the reply and the error contract, and
the report cases of `FriendsViewModelTests` and `SocialChatViewModelTests` for the push and the hidden
own-row action. The adapter's mapping (`NakamaReportPlayerClient.Map` / `ToFailure`) is public and static
so it can be tested without a session; `NakamaReportPlayerClientTests` (assembly
`NDC.Tests.Editor.UI.Social.Report`, which references `NDC.Scripts.DI`) covers it.

**Chat channel id.** A chat report sends the chat join target (for example `zone.<game>.<map>`) as
`channel_id`, next to the message id. Netcode's `ChatMessage` carries only that `ChatChannelId` target,
not Nakama's own channel id, so the target is the only channel value the client has.

**Reason bound.** A reason over 64 UTF-8 bytes reports `ReasonTooLongText`, not `NoReasonText`. The fixed
reason list cannot reach it; only `ReportPlayerViewModel.Validate` called directly does.

**Retry.** Starting a submit clears the previous `Error`, so a failure line does not stay up while the
retry is in flight.

## Matchmaking screen

The in-world matchmaking screen: pick a content id, queue for it, watch the ticket state, cancel. Files:
`Assets/UI/Social/Matchmaking/Resources/Social/Matchmaking.uxml` + `Matchmaking.uss` (Resources key
`Social/Matchmaking`, `MatchmakingView.AssetKey`; no Addressables entry), `Assets/Scripts/UI/Social/Matchmaking/`
(`MatchmakingViewModel`, `MatchmakingView`, `IMatchmakingClient`, `IMatchmakingContentCatalog`,
`IMatchmakingScreenToggle`, `MatchmakingScreenToggle`, `MatchmakingClientException`, `MatchmakingFailure`,
`MatchmakingNotice`), and the wiring in `Assets/Scripts/DI/Matchmaking/` (`NakamaMatchmakingClient`,
`ConfiguredMatchmakingContentCatalog`, `MatchmakingSceneDriver`) and `MainSceneInstaller`.

**Flow.** Press **M** to open the screen (press it again, or Close, to leave). The selector contains
only configured catalog content ids and selects the first one by default. **Queue** sends the
selected id; the server answers with a ticket and the status line shows it ("Queued ..."). **Cancel**
is enabled only while queued and drops the ticket; the
status line returns to "Not queued." When the server finds a match the state becomes *Matched*: the screen
can then neither queue nor cancel. A ticket the server times out or cancels ends the search with one notice
line (below) and the player may queue again.

**Server-authoritative.** The screen never decides a ticket's state. The status line, the buttons and the
ticket come from `IMatchmakingClient.State`, `CurrentTicket` and `LastMatch` as the matchmaking service last
saw them, and are read again on every `Changed` and after every call.

**The seam.** The UI assembly does not reference the Nakama assembly, so the screen talks to
`IMatchmakingClient`. In MainScene that is `NakamaMatchmakingClient` over the root's one `ISocialMatchSource`
(`SocialService`) and its `IMatchmakingService`:

- It attaches to the service's `StateChanged`, `MatchFound`, `TicketTimedOut` and `MatchCancelled` when the
  source raises `Connected` (or is connected when the adapter is created) and detaches on `Closed` and on
  `Dispose`, the same shape as `MatchEnterWorldBridge`. Both raise `Changed`. While detached `IsAvailable` is
  false and the screen shows "Matchmaking is offline."
- `LastMatch` is the last `MatchFound`; it is cleared when the state is Idle again and when the connection
  closes.
- **Enter-world stays in `MatchEnterWorldBridge`.** The bridge (root scope) routes a found match into the
  enter-world path. The adapter only mirrors the state for the screen and never enters the world.
- `Notice` is raised for `TicketTimedOut` and `MatchCancelled` only. The player's own cancel raises none, and a
  `MatchCancelled` that arrives while the adapter's own `CancelAsync` is in flight is dropped too.

**Server refusals.** Expected server refusals are returned as `MatchmakingCallResult` values,
not thrown as `MatchmakingClientException`. The screen shows its refusal notice and remains
available to retry; this handled result emits no exception warning. Transport and other
unexpected failures retain their error path.

| `SocialErrorCode` | Becomes | The screen shows |
|---|---|---|
| `Refused`, `InvalidArgument`, `Muted`, `Banned`, `NotFound` | `MatchmakingCallResult` refusal | `RefusedText`: only a party leader or a solo player may queue, and the content must exist; no exception warning |
| `NotConnected`; any call while the social connection is down | `MatchmakingFailure.Unavailable` | `UnavailableText` |
| `RateLimited`, `Timeout`, `Unknown`; any other exception | `MatchmakingFailure.Network` | `NetworkText` |
| `OperationCanceledException` (the screen closed) | unchanged | nothing |

**Server notices.** A search the server ended shows one line, per kind and reason:

| Event | Reason | Line |
|---|---|---|
| `TicketTimedOut` | `expired` | `TimedOutExpiredText` |
| `TicketTimedOut` | `party_changed` | `TimedOutPartyChangedText` |
| `MatchCancelled` | `party_changed`, `ticket_gone`, `conflict` | `CancelledPartyChangedText`, `CancelledTicketGoneText`, `CancelledConflictText` |
| either | any other reason | `TimedOutGenericText` / `CancelledGenericText` |

**Content ids.** No content id is built in. `ConfiguredMatchmakingContentCatalog` reads a comma-separated list
once, from the flag `-cuvara-matchmaking-content` or, when the flag is absent or empty, the variable
`CUVARA_MATCHMAKING_CONTENT` (the flag wins). On Android it also reads the `unity` activity intent string extra,
so a device can pass `-cuvara-matchmaking-content <id>` in that extra. Ids are trimmed, empty entries and
duplicates (ordinal, first kept) are dropped, and an id that does not match `^[A-Za-z0-9_.-]{1,64}$` is dropped
with one warning that gives the count, not the text. With nothing configured the selector is
hidden, Queue is disabled, and the screen says `No matchmaking content is available in this build.`
The server decides which ids exist.

**Device check.** Use an ID actually listed in the target stack's `MATCHMAKING_CONTENT`; no example ID is
universally valid. The cloud-test stack as shipped has `MATCHMAKING_CONTENT` unset, so no ID is valid there and
the expected check is the empty-catalog message, hidden selector and disabled Queue. For a configured stack,
force-stop and launch with one confirmed ID (substitute the exact server ID):

```sh
adb shell am force-stop com.cuvara.indierpgmmo
adb shell "am start -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p com.cuvara.indierpgmmo --es unity '-cuvara-matchmaking-content <id>'"
```

The Android catalog reads that `unity` extra; with multiple configured server IDs, pass a comma-separated list.

**Server prerequisite.** The server's `MATCHMAKING_CONTENT` is **empty by default**, and an empty list means
every ticket is refused as an unknown content id. A client built and run correctly still sees "Matchmaking
refused the request" for every queue until the server names content and the client queues for one of those
ids.

**Key M.** `MatchmakingSceneDriver` (an entry point of `MainSceneScope`) calls `IMatchmakingScreenToggle`
on the M key. Like `PartySceneDriver` it skips the press while a UI Toolkit text field on the top screen has
focus (`SocialSceneDriver.IsTextFieldFocused`, so typing a content id never toggles the screen) and while the
navigator is busy.

**Registration.** `MainSceneInstaller` registers, after the report-player block,
`RegisterScreen<MatchmakingViewModel, MatchmakingView>(MatchmakingView.AssetKey, ScreenOptions.Modal)`,
`NakamaMatchmakingClient` as `IMatchmakingClient`, `ConfiguredMatchmakingContentCatalog` as
`IMatchmakingContentCatalog`, `MatchmakingScreenToggle` as `IMatchmakingScreenToggle` (all scene singletons) and
`RegisterEntryPoint<MatchmakingSceneDriver>()`.

Tests: `Assets/Tests/Editor/UI/Social/Matchmaking/` (assembly `NDC.Tests.Editor.UI.Social.Matchmaking`, which
references `NDC.Scripts.DI` and `NDC.Scripts.Nakama`): `MatchmakingViewModelTests`, `MatchmakingViewTests` and
`MatchmakingScreenToggleTests` for the screen; `NakamaMatchmakingClientTests` (over `FakeSocialMatchSource` and
`FakeMatchmakingService`) for attach, detach, calls, failure mapping and notices;
`ConfiguredMatchmakingContentCatalogTests` for the flag, the variable and the id clean-up;
`MatchmakingSceneDriverTests` for the key and its skips.

## Testability

A ViewModel must be testable as a plain C# class, with no scene, no `UIDocument`, no
`VisualElement`, no UXML and no USS — fake the services, execute its commands and read its
properties and lists. Unity and UI
Toolkit integration is the View's job, and only the View's.

## Before implementing anything

1. Screen UI or world/combat UI?
2. UXML or prefab?
3. Which layer owns the behaviour?
4. Which state, lists and commands does the ViewModel expose?
5. What does the ViewModel coordinate?
6. Which Service owns the business logic?
7. How does VContainer wire it?
8. Where does the data come from?
9. Does it need virtualization?
10. Does a reusable component already solve it?

If an abstraction exists, reuse it rather than building a parallel one.

## Avoid

God views · god ViewModels · UI singletons · static service locators · direct ECS access
from UI · direct network calls from UI · business logic in callbacks · excessive
MonoBehaviours · unnecessary GameObjects · duplicated styling across screens · a second
UI architecture per screen.

## Design workflow

Figma is the design source: Figma → UXML + USS → View → ViewModel. Generated UXML/USS is a
starting point only — normalise names, drop dead elements, extract reusable components,
clean the USS, and keep the MVVM boundaries intact (the View queries elements and binds; the
ViewModel never sees it). Do not trust a generated tree as shipped.
