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
screen backend and back navigation are orphaned and must stay that way. None of it is a
second MVVM base: screens use the package's ViewModel and View types below.

So:

- **Do not call `RegisterScreenManager()`**, or otherwise install GameFoundation's screen flow,
  in this project. It would be a perfectly reasonable thing to do — the code is right there in
  `Packages/` and it works — which is exactly why it is written down here. Doing it makes the
  count two, and this section is the only thing standing between a contributor and that.
- New screens are a package `BaseScreenViewModel` plus a `BaseBindableView`, are registered with
  `RegisterScreen<TViewModel, TView>(key)`, and are opened through `IScreenNavigator`
  (`PushAsync<TViewModel, TModel>(model)`). The package's earlier presenter bases were
  deprecated in 0.12 and removed in 0.13 (see its `MIGRATION-0.13.md`); MVVM is the only screen
  pattern and the client has no screen left on the old one.
- Nothing in the package may reference GameFoundation. `check_standalone.py` enforces that
  direction in CI; nothing enforces the direction described here, so it is a review
  responsibility.

**Why the asymmetry matters:** the package cannot depend on GameFoundation and a gate proves it.
The reverse — this project quietly acquiring a second navigation system — has no gate at all,
because it is a fact about what the game *registers* at runtime rather than about what any file
references. A grep for `RegisterScreenManager` in `Assets/` returning nothing is the check, and
it is a human one.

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
