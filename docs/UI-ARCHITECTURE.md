# UI architecture contract

Authoritative for all UI work in this client. Set by the project owner on 2026-08-21.
Where this file and a habit disagree, this file wins.

## The rule in one line

**Use the correct UI technology for each responsibility** — not "UXML everywhere".

| Kind of UI | Technology |
|---|---|
| Screen / application UI | UI Toolkit — UXML + USS + MVP + VContainer |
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

**View** — the adapter between UI Toolkit and the ViewModel (MVVM, com.cuvara.uitoolkit 0.12,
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

This needs saying explicitly, because the reading depends on a fact that is true today and is
written in no file: **GameFoundation's screen flow is never wired in this project.** `Assets/`
has zero references to `GameFoundationVContainer`, `RegisterGameFoundation`,
`RegisterScreenManager` or `IScreenManager` — measured on 2026-08-21, not assumed. The fork
`Packages/com.gdk.core` is frozen and read-only to us; its `ScreenManager`,
`BaseUIToolkitScreenPresenter`, `UIToolkitScreenViewBackend` and `UIToolkitBackNavigation` are
orphaned and must stay that way.

So:

- **Do not call `RegisterScreenManager()`**, or otherwise install GameFoundation's screen flow,
  in this project. It would be a perfectly reasonable thing to do — the code is right there in
  `Packages/` and it works — which is exactly why it is written down here. Doing it makes the
  count two, and this section is the only thing standing between a contributor and that.
- New screens are a package `BaseScreenViewModel` plus a `BaseBindableView`, are registered with
  `RegisterScreen<TViewModel, TView>(key)`, and are opened through `IScreenNavigator`
  (`PushAsync<TViewModel, TModel>(model)`). The package's MVP presenter bases are obsolete
  since 0.12 and removed in 0.13; the client has no screen left on them.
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

Figma is the design source: Figma → UXML + USS → View → MVP. Generated UXML/USS is a
starting point only — normalise names, drop dead elements, extract reusable components,
clean the USS, and keep the MVP boundaries intact. Do not trust a generated tree as shipped.
