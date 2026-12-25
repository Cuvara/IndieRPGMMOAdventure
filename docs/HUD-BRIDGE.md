# DOTS → UI Toolkit HUD bridge

How ECS world data reaches the UI Toolkit HUD. Wired 2026-09-04, on top of the dots wiring
(`docs/DOTS-WIRING.md`). The two packages stay mutually unaware — `com.cuvara.dots` and
`com.cuvara.uitoolkit` never reference each other; the game composes them, which is why
everything here lives under `Assets/Scripts/UI/Hud/` and nothing was added to either package.

## The data path

```
netcode mirrors                Assets/Scripts/UI/Hud/Ecs/            Assets/Scripts/UI/Hud/
NetworkEntity      ─┐
NetworkEntityState ─┼─► HudStateSystem ─► HudState ─► HudBridgeSystem ─► HudSnapshot
LocalTransform     ─┘   (SimulationGroup)  (singleton)  (PresentationGroup)     │
                                                                         HudSink (sink)
                                                                                │
                                                              HudViewModel (BindableViewModel)
                                                                                │  runtime data binding
                                                                    HudView ─► HudView.uxml
```

Every arrow is one-way and each layer knows only the one below it. ECS code never touches a
`VisualElement` (the contract in `docs/UI-ARCHITECTURE.md`); the View binds the ViewModel
with the uitoolkit package's MVVM bindings (`Documentation~/MVVM.md`), and the whole shape is the
package's `Samples~/EcsHud` productionized against the real netcode world.

## What is actually bridged

| Source (on every netcode mirror entity) | `HudState` field | `HudViewModel` property |
|---|---|---|
| `NetworkEntityState.Hp`/`MaxHp` of the `IsLocal` mirror | `Hp`, `MaxHp` | `HealthCaption` ("57/100"), `HealthFraction` (0..1) |
| `LocalTransform.Position` of the `IsLocal` mirror, quantized to 0.1 | `PosX`, `PosZ` | `PositionCaption` ("(12.3, 45.7)") |
| count of mirrors with kind `"player"` (or `IsLocal`) | `PlayersVisible` | `PlayersVisible` |
| count of all mirrors | `EntitiesVisible` | `EntitiesVisible` |
| presence of an `IsLocal` mirror | `HasLocalPlayer` | drives the "—" placeholders |

Nothing speculative: every field has a writer today (`NetworkViewCommandSystem` puts all three
components on every mirror it spawns). Connection state is deliberately **absent** — it lives on
the managed `NetworkClient`, not in ECS, so it belongs to a ViewModel subscribing to client
events, not to this bridge; adding it here would mean polling managed state per frame.

Hp reads `NetworkEntityState`, never `Cuvara.DOTS.Simulation.Health` — `Health` means "destroy
at zero" and `writeHealth` stays off (see DOTS-WIRING's trap list).

## Why a singleton `HudState`, not bridging `NetworkEntityState` directly

`EcsViewModelBridge` converts and pushes **every** entity its query matches, keeping one
`lastPushed` — it is shaped for "one component instance feeds one screen". Bridged directly,
every replicated entity's hp would be pushed in arbitrary order and the HUD would show whichever
came last. So a game-side aggregation system (`HudStateSystem`, `SimulationSystemGroup`) finds
the local player and counts the rest into one `HudState` singleton, and the bridge stays the
pure converter the package wants (`HudBridgeSystem` is a `Convert` override and nothing else).

**The change contract, end to end.** The bridge's chunk change filter reports any write, equal
or not — so `HudStateSystem` compares before it writes (`HudState : IEquatable`), and quantizes
position to the 0.1 the HUD can display. A frame in which nothing shown changed therefore costs
one query walk in the aggregator and *zero* work in the bridge, sink, ViewModel, and
binding system. There is no per-frame UI work anywhere in this path.

## Lifecycle

`HudWorldBridge` (MonoBehaviour, `[RequireComponent(UIDocument)]`, sibling of `DotsWorldBridge`
in spirit) composes everything:

1. `Update` polls only until `World.DefaultGameObjectInjectionWorld` exists (same lazy pattern
   as `DotsWorldBridge`), then installs once and sets `enabled = false` — no per-frame cost after.
2. Install: `HudView` from the serialized `VisualTreeAsset` into the `UIDocument`;
   `view.Bind(viewModel)` and `new HudSink(viewModel)` on one `HudViewModel`; `HudEcsBootstrap.Install(world)` puts
   `HudStateSystem` into `SimulationSystemGroup` and `HudBridgeSystem` into
   `PresentationSystemGroup` (both `[DisableAutoCreation]` — explicit install, same world
   `DotsWorldBridge` uses, and tests install into a throwaway one); then
   `EcsSinkRegistration.Bind(bridge, sink)` — registering is what enables the bridge and
   arms its one-shot catch-up push.
3. Teardown (`OnDestroy`), in reverse: **sink first** (a registered sink keeps
   sink → ViewModel → visual tree alive — the standard silent UI leak), then
   `HudEcsBootstrap.Uninstall` (removes each system from its group's update list and re-sorts the group,
   then destroys both systems — `World.DestroySystem` alone leaves the destroyed handle in the group's list,
   and the next `SortSystems` throws a `NullReferenceException` in `GenerateMasterUpdateList`;
   `HudStateSystem.OnDestroy` takes its singleton with it, so a reinstall catches up from fresh data, not stale),
   then the view (`DestroySelf` also unbinds it).
   Unlike the dots view systems, these are destroyed on scene teardown: they exist only for
   the HUD and the default world outlives the scene.

Ordering guarantee: netcode drain and prediction run under `InitializationSystemGroup`, the
aggregator in `SimulationSystemGroup`, the bridge in `PresentationSystemGroup` — the HUD never
renders a frame behind the world, with no explicit ordering attributes against package systems.

## Host decision: UIDocument component, not a uitoolkit screen flow

The project registers no `ScreenManager`/screen flow anywhere (`GameLifetimeScope` wires
networking, Nakama, dots — no uitoolkit registration), so there is no screen host to enroll a
HUD ViewModel into. `HudWorldBridge` is therefore a lightweight `UIDocument` host, and it is
not VContainer-injected because it has no managed dependency to inject. When the screen flow
stands up, the ViewModel, sink + `EcsSinkRegistration` move into a screen's child scope (the
registration snippet is in `EcsSinkRegistration`'s remarks) and this component reduces to the
`UIDocument`. Nothing about the data path changes.

**Disk layout divergence, on purpose:** `docs/UI-ARCHITECTURE.md` sketches
`Assets/UI/Screens/<Name>/`. That tree does not exist yet, and the project's one UI assembly
(`NDC.Scripts.UI`) roots at `Assets/Scripts/UI/` — so the HUD lives at
`Assets/Scripts/UI/Hud/` (the per-screen file split is the contract's exactly: uxml, uss,
`HudView`, `HudViewModel`). If/when screens move to `Assets/UI/`, the HUD moves
with them. A `.uxml-namespace` file pins the codegen namespace to `Scripts.UI.Hud` (folder
convention) rather than the asmdef root `Scripts.UI`.

## Assemblies and defines

| Assembly | Where | Gated by | References |
|---|---|---|---|
| `NDC.Scripts.UI` (existing) | `Assets/Scripts/UI/Hud/*` — ViewModel, View, UXML/USS, generated bindings | nothing — compiles with no ECS installed | `Cuvara.UIToolkit`, UniTask |
| `NDC.Scripts.UI.Hud.Ecs` (new) | `Assets/Scripts/UI/Hud/Ecs/` — state, systems, snapshot, sink, bootstrap, host | `CUVARA_DOTS` + `CUVARA_NETCODE` (≥0.19.0) + `CUVARA_UITOOLKIT_ENTITIES` (com.unity.entities), each from its own `versionDefines` | both packages' assemblies + Entities |

Game assemblies reference both packages; neither package references the other — the one-way
arrows `docs/UI-ARCHITECTURE.md` and the vendor split require. `HudStateSystem` spells the
server kind `"player"` itself rather than referencing `DotsViewArchetypes.ServerKindPlayer`:
that constant lives in `NDC.Scripts.Integration.Dots`, and the HUD bridge must not depend on the DI wiring
layer (the constant's own doc names the wire as the source of truth for the string).

## UXML codegen

`HudView.uxml` is enrolled: `Generated/HudView.uxml.g.cs` is committed (byte-exact to the
generator — verified against the codegen algorithm), the Editor regenerates it on every save of
the UXML, and the package's drift-check CLI covers `Assets/` in CI. A renamed element fails
compilation in `HudView.OnBind`/`AssignQueries`, not silently at runtime.

## Tests

- `Assets/Tests/Editor` (EditMode): `HudViewModelTests` (notify-on-change, plain C#),
  `HudSnapshotTests` (the pure conversion: formatting, clamping, invariant culture,
  placeholders), `HudSinkTests` (sink translation onto the ViewModel; identical push is
  silent), `HudEcsLifecycleTests` (throwaway world: install/idempotence, aggregation from
  synthetic mirror entities, catch-up push, the quiet-frame-pushes-nothing guarantee, teardown
  leaves no system and no singleton).
- `Assets/Tests/Runtime` (new, PlayMode): `HudViewBindingTests` — the real `HudView` over the
  committed UXML on a live `UIDocument`, following the package's
  `BindableViewModelBindingTests`: property writes reach the bound elements through the binding
  system with no render call, converters included.

## Using it in a scene

Add a GameObject with `UIDocument` (any `PanelSettings`) + `HudWorldBridge`, assign
`HudView.uxml` to the `hudAsset` field. No DI registration is required. The netcode sample
scene draws its own IMGUI HUD; this component is for the game's own scenes as they grow.

## Currency HUD (ADR-34)

Currencies are **not** bridged through ECS. Balances are server-owned economy state delivered on
the command channel (push 101 `ResourcesChanged`) and the Nakama account wallet, and no netcode
mirror carries them. They take a managed path that runs beside the ECS bridge and never touches
`HudState`:

```
push 101 / Nakama wallet ─► ResourceService ─(Pump, main thread)─► Changed
                                                                       │
                       catalog HudCurrencies + CatalogText + AssetCache ─► CurrencyHudViewModel (Rows)
                                                                       │ (bound once)
                                                       CurrencyHudView ─► "currency-hud" element
```

- **Catalog-driven, no hard-coded currency.** `CurrencyHudViewModel` (`Assets/Scripts/UI/Hud/Currency/`)
  holds one `CurrencyRowViewModel` per `EconomyCatalogView.HudCurrencies` entry, which means every currency with
  `hud_visible` that is not `deprecated`, in catalog order. Each row shows the icon, the name
  localized by device locale with default-locale fallback, and the balance. A new catalog instance
  replaces the rows (one list change). Any other `Changed` only writes each row's `Balance`, which
  notifies only when the value changed. Gold has no special case: before
  a catalog arrives the HUD is empty.
- **The same change contract as the ECS path.** `ResourceService` raises `Changed` only from
  `Pump()`, and `EconomySceneDriver.Tick` calls that on the main thread. A push arriving on a
  network thread marks the service dirty and reaches the view on the next frame. A frame with no
  push costs one flag check.
- **Icons** come from the hash-keyed asset cache: the gray placeholder first, swapped for the
  verified texture when the entry's `Updated` fires. `CurrencyHudView` detaches those
  listeners when it rebuilds the rows or unbinds, so a catalog rebuild or teardown leaks no row.
- **Attachment, without touching `HudView.uxml`.** `EconomyUiHost` (`Assets/Scripts/DI/`) adds its
  `economy-currencies` container under the `game-hud` element of whichever `UIDocument` has one.
  It rescans every 0.25 s, so a HUD document that appears or is rebuilt later is picked up. When
  there is no `game-hud`, it puts the container in a fallback element at the top left of its own
  `UIDocument`, built on `Resources/GameplayPanelSettings` with sorting order 20. In batch mode
  nothing is attached. `HudView.uxml`, its generated bindings and `HudViewModel` are unchanged,
  and the codegen drift check is unaffected.
- **Composition.** It runs in the MainScene scope, not in `HudWorldBridge`. `CurrencyHudViewModel`,
  `CurrencyHudView` and `EconomyUiHost` are scene singletons, and `EconomySceneDriver` (entry
  point) takes the ViewModel and the view and binds one to the other when it is built, so the rows
  exist from scope build. The driver unbinds the view when disposed. Disposing the scope disposes the
  ViewModel (unsubscribe, clear the rows), the view (remove its container) and the host.
- **MVVM, not a presenter.** The ViewModel is plain C# with no `VisualElement`. The view is a
  `BaseBindableView<CurrencyHudViewModel>` over a handful of plain row elements (not a virtualized
  `ListView`): it rebuilds them on a `Rows` change and observes each row's `Balance` with
  `ViewBindings.Observe`, which applies at once, so the text is right before the element has a panel.
- **Tests.** `Economy/Hud/CurrencyHudTests` cover visible currencies in catalog order, a push
  updating the balance in place, a new catalog replacing the rows, dispose and unbind releasing
  everything, and the icon placeholder replaced on cache completion.
  `ContainerResolutionTests.SceneFramePump_DeliversResourcePushesToTheHudAndShopErrorsOnTheCallingThread`
  drives a fake transport push through `ResourceService` and the frame driver into the view.

The whole economy client (catalog sources, shop, purchase, asset cache, Addressables visuals) is
documented in `docs/ECONOMY.md`.
