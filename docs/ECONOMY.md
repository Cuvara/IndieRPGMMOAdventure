# Client economy (ADR-34)

The Unity client's half of the economy in ADR-34. The server owns all of it: catalogs, balances, bag rows,
prices, grants and purchase validation. The client reads catalog data for display and sends **intents**.
It never computes a price, never changes a balance or bag row locally, and never decides a grant.

Server contract (read the server docs, not this page, for the wire details):

- `rpg-mmo-server` `backend/nakama/docs/API.md` §"Economy v1 (ADR-34)": `catalog_get`, `purchase_validate`,
  refusal reasons and the catalog document shape.
- `rpg-mmo-server` `backend/gameserver-dotnet/docs/API.md`: command-channel opcodes 6 `ShopList`, 7 `Buy` and
  8 `Sell`; pushes 100 (inventory), 101 `ResourcesChanged` and 102 `CatalogVersionChanged`; `/content` (the
  `economy`, `catalog_version` and `vendor_points` keys, `?hash=`, ETag).
- Message and catalog types come from `Shared.GameLogic` at the client pin (`sgl-v0.8.0`): `GameplayMessages`,
  `GameplayOpcodes`, `Content/EconomyCatalog` (`CurrencyDefinition`, `ItemDefinition`, `AssetRef`,
  `OfferDefinition`, `VendorDefinition`, `BundleDefinition`, `LocalizedText`). The client reuses them and
  defines none of its own.

## Where the code lives

| Folder | Assembly | Holds |
|---|---|---|
| `Assets/Scripts/Gameplay/Economy/Core/` | `NDC.Scripts.Gameplay` | `EconomyCatalogView`, `EconomyCatalogParser`, `CatalogText`, `DeviceLocaleProvider`, `GameServerCatalogSource`, `ResourceService` and their interfaces |
| `Assets/Scripts/Gameplay/Content/` | `NDC.Scripts.Gameplay` | `GameContentService` (the one shared `/content` download), `GameContentCatalog` (content definitions and `VendorPoints`) |
| `Assets/Scripts/Gameplay/Economy/AssetCache/` | `NDC.Scripts.Gameplay` | `AssetCache`, `AssetCacheEntry`, `IAssetDownloader`, `UnityWebRequestAssetDownloader` |
| `Assets/Scripts/Gameplay/Economy/Shop/` | `NDC.Scripts.Gameplay` | `IShopService`, `ShopService` |
| `Assets/Scripts/Nakama/Economy/` | `NDC.Scripts.Nakama.Economy` (new) | `NakamaCatalogSource`, `NakamaWalletSource`, `EconomyRpcException`, `Purchase/` (`PurchaseService`, `PurchaseResult`, `PurchaseStatus`) |
| `Assets/Scripts/UI/Hud/Currency/` | `NDC.Scripts.UI` | `CurrencyHudViewModel`, `CurrencyRowViewModel`, `CurrencyHudView` |
| `Assets/Scripts/UI/Shop/`, `Assets/UI/Shop/` | `NDC.Scripts.UI` | `ShopViewModel`, `ShopView`, `ShopRowView`, `VendorProximity`, `Shop.uxml`, `Shop.uss` |
| `Assets/Scripts/UI/AddressableAssetLoader.cs` | `NDC.Scripts.UI` | UXML loading and catalog visuals by visual key |
| `Assets/Scripts/DI/` | `NDC.Scripts.DI` | registrations, `EconomySceneDriver`, `EconomyUiHost`, `ConfiguredVendorPointSource` |

## The catalog: two sources and a refetch on push 102

`EconomyCatalogView` is the immutable client view of one live catalog: `Version`, `Hash`, `DefaultLocale`,
`Currencies`, `HudCurrencies` (currencies with `hud_visible` set and not `deprecated`, in catalog order),
`Items` (by id), `Vendors`, `Offers` and `Bundles`. `EconomyCatalogView.Empty` holds no currencies.
`EconomyCatalogParser.TryParse` reads the snake_case catalog object, which is the same object in both sources.
It refuses an unknown `schema`, a missing `default_locale`, wrong field types, unknown enum values and
duplicate ids. Rewards, loot and progression stay on the server and are not projected.

Two `ICatalogSource` implementations exist:

| Source | Request | Not modified | Notes |
|---|---|---|---|
| `GameServerCatalogSource` | `GET <origin>/content?hash=<current hash>` | HTTP 304, returns `null` | Registered as `ICatalogSource` when `GameContentService.ResolveOrigin` finds an origin from `-cuvara-content-url` or `-cuvara-status-url`. The hash comes from `X-Content-Hash`, otherwise the ETag. `catalog_version` is the version. Reads the document through `GameContentService`, so it never downloads `/content` on its own. |
| `NakamaCatalogSource` | Nakama RPC `catalog_get` with `{"if_hash": ...}` | `not_modified: true`, returns `null` | Registered as `ICatalogSource` when no content origin is available; also available as a concrete type. An unpublished catalog returns `EconomyCatalogView.Empty`. |

`/content` is preferred because the game server's version-0 seed already carries the built-in currencies
before any catalog is published to Nakama. `catalog_get` on an unpublished catalog has no built-in default
(no hard-coded gold anywhere in the client).

**One `/content` download is shared.** `GameContentService` (content definitions and vendor points) and
`GameServerCatalogSource` (the economy catalog) read the same document through
`GameContentService.GetDocumentAsync(origin, ifHash, ct)`, the single fetch seam (`IFetcher`, production
`UnityWebRequest`). A request without a hash returns the held document, or joins the download already in
flight, so the first load fetches `/content` once for both consumers. A request with the held hash sends
`GET <origin>/content?hash=<hash>`. A 304 returns `null` and changes nothing. A 200 is parsed, adopted as the
new held document and raised through `GameContentService.Loaded`, so content, catalog and vendor points move
together. A request whose hash differs from the held document's gets the held document without a request.

The root installer selects the source once and logs its choice. If neither URL yields an origin, the
MainScene resource service uses Nakama instead of constructing a game-server source without an origin.

Refresh triggers:

1. **Join.** `MainSessionDriver.Tick` starts one catalog refresh and one account-wallet refresh each time a
   new `GameSessionClient` reaches `InWorld` (first join, reconnect, map transfer). Both run outside the join
   await chain, and each failure is caught and logged as `[Economy] initial catalog|wallet load failed: ...`
   without delaying a playable session. A held catalog hash does not skip this refresh: it is sent as
   `?hash=`, so a catalog published while the client was disconnected is fetched and an unchanged one costs a
   304.
2. **Push 102 `CatalogVersionChanged`.** `ResourceService` compares the pushed `content_hash` (or `version`
   when the hash is empty) against the current catalog. A differing token is queued. The next `Pump()` starts
   a single refetch through the same `ICatalogSource`, sending the current hash. A push that repeats the token
   already queued or being fetched is ignored. A failed refetch logs `[Economy] catalog refresh failed: ...`
   and keeps the old catalog.

## Resource service and push 101

`IResourceService` / `ResourceService` (MainScene singleton) holds the server's resource state:

- `GetBalance(id)` returns the account-wallet balance for currencies whose catalog `holder` is `Account`. It
  returns the push-101 balance for `Character` currencies, and 0 for an id the catalog does not define.
- `BagRows` is a sorted, detached copy of the bag rows from push 101. Quantity 0, or a row moved out of the
  bag container, removes the row.
- **Push 101 `ResourcesChanged`** applies balances and rows. A non-empty `operation_id` is applied once (a
  repeated id is dropped), and an empty one is applied every time. Account-held changes, kill rewards
  included, arrive on this same push.
- `RefreshAccountBalancesAsync` reads the Nakama account wallet through `IAccountWalletSource`
  (`NakamaWalletSource`: `GetAccountAsync`, unscoped ids only, so `<game>.<id>` keys of other games are
  skipped). The read is a complete snapshot, but a push or purchase result that lands while the read is in
  flight wins over it.
- `ApplyAccountBalances` merges the partial after-balances that `purchase_validate` returns.
- `Changed` is raised **only from `Pump()`** on the main thread (lock + dirty flag, the same pattern as
  `InventoryService`). `EconomySceneDriver.Tick` pumps the resource and shop services every frame.

All push handling goes through the scene's single `NetworkClientCommandChannel`, which `InventoryService`,
`ResourceService` and `ShopService` share. It is registered before the session starts, so the join-time
pushes are not lost.

## Currency HUD

The currency HUD is MVVM on `com.cuvara.uitoolkit` (`docs/UI-ARCHITECTURE.md`). `CurrencyHudViewModel` exposes
`Rows`, a `BindableList<CurrencyRowViewModel>` with one row per `Catalog.HudCurrencies` entry, each carrying the
id, the localized name, the icon's asset-cache entry and a notifying `Balance`. On `Changed` it replaces the rows
(one list change) when the catalog instance changed and otherwise only writes the balances in place. `CurrencyHudView`
(`BaseBindableView<CurrencyHudViewModel>`) shows the rows and is bound once by `EconomySceneDriver`; the ViewModel
has no UI Toolkit type and is tested with NUnit alone. The client has no currency list of its own, so a currency added to
the catalog with `hud_visible` appears without a client change. How it attaches to the existing HUD is in
`docs/HUD-BRIDGE.md` §"Currency HUD".

## Shop service and screen

`IShopService` / `ShopService` (MainScene singleton) sits beside `InventoryService` on the same command
channel:

| Call | Opcode | Payload | Result |
|---|---|---|---|
| `ListAsync(vendorId)` | 6 `ShopList` | `ShopListRequest { VendorId }` | the server's `ShopView`, or `null` with `LastError` |
| `BuyAsync(vendorId, offerId)` | 7 `Buy` | `BuyRequest { VendorId, OfferId }` | `true` when accepted, else `false` with `LastError` |
| `SellAsync(vendorId, instanceId)` | 8 `Sell` | `SellRequest { VendorId, InstanceId }` | same |

**Intents only.** No request carries an amount or a price, and nothing is changed locally. Balances arrive
through push 101 (`ResourceService`) and the bag through push 100 (`InventoryService`). A refusal sets
`LastError` to the server's error code (`command_failed` when empty, `invalid_payload` for an unreadable
list), and `Changed` announces it on the next `Pump()`.

The screen is a UI Toolkit modal:

- `ShopViewModel` (`BaseScreenViewModel<string>`, model = vendor id; MVVM, com.cuvara.uitoolkit) lists
  the vendor once in `OnInitializeAsync`, fills `Offers` with their localized cost and give amounts and `Bag`
  with bag items that have a catalog `sell_value` (both `BindableList<ShopRow>`), and shows the last refusal
  in `Error`. Its `Buy` / `Sell` commands send intents by id only; it re-renders on inventory and resource
  `Changed`, subscribed on the screen's `ScreenSubscriptions`. Opened with
  `PushAsync<ShopViewModel, string>(vendorId)`.
- `ShopView` loads `Assets/UI/Shop/Shop.uxml` through Addressables key **`Shop`**
  (`ShopView.AssetKey`), with two `ListView`s (`offers`, `bag`), an `error` label and a `close` button,
  bound in `OnBind`; each list row is a `ShopRowView` with a Buy or Sell button bound to the command.
- `EconomyUiHost` supplies the screen layers on the existing gameplay panel settings
  (`Resources/GameplayPanelSettings`). In batch mode it shows nothing; the services still run.

### Vendor points from `/content`, and `-cuvara-vendor-point`

`EconomySceneDriver` asks `VendorProximity` each frame for the closest vendor point within its interaction
radius (measured in three dimensions) of the local player's replicated position. Entering a vendor's range
pushes the shop for that vendor. Leaving the range, or moving to another vendor, pops or replaces it. A shop
closed with its button stays closed until the vendor under the player changes.

**Vendor points come from the game server's `/content`.** The document's last key, `vendor_points`, lists the
loaded map's points, each `{ map_id, id, vendor_id, position: { x, y, z }, interaction_radius }` (contract:
`rpg-mmo-server` `backend/gameserver-dotnet/docs/API.md`, "`/content` - the content document").
`GameContentCatalog` parses them into `VendorPoints`. An entry with a blank id, a missing or non-finite
coordinate, or a radius that is not positive is skipped with `[Content] skipping malformed vendor_points[i]`,
and the rest still load. `ConfiguredVendorPointSource` serves the points of `NetworkClient.CurrentMapId`, so
a map transfer switches the set. The list is cached per catalog and map, not allocated per frame. A content
point uses its own `interaction_radius` (the server's `PickupRange`, 3.0 units today) through
`IVendorPointRadiusSource`. The points are covered by the content hash, so moving one is picked up like any
other content change. A map whose document has no points has no vendor.

**`-cuvara-vendor-point` is a dev override.** The repeatable flag still exists:

```
-cuvara-vendor-point map_id,point_id,vendor_id,x,y,z
```

Coordinates are in wire axes (x/y ground, z up), parsed with the invariant culture. For each map named by a
valid flag, the flag points **replace all** content points of that map and use the 3-unit pickup range. Maps
the flags do not name keep their content points. A malformed value (a missing value, the wrong field count, a
non-finite coordinate) or a duplicate `(map_id, point_id)` is logged as an error and ignored. The remaining
valid flags still apply, and the player keeps running. Example for the dev arena:

```
-cuvara-vendor-point "dev_arena,dev_vendor,general_store,1,-10,0"
```

The points only decide when the client opens the screen. The server checks every `ShopList`/`Buy`/`Sell`
against its own map vendor points and the live catalog. A point outside 3.0 units of the caller is
`out_of_range`, and an unknown vendor is `not_found`. A flag override must therefore match a vendor point the
server holds for that map, or the screen opens and only shows the refusal. Content points match by
construction.

Limitation: **the `/content` origin is fixed per process.** It is resolved once from `-cuvara-content-url` or
`-cuvara-status-url`. After a portal transfer to another game server, vendor points and the catalog still
come from that configured origin, not from the new server. Points for a map the configured server has not
loaded are therefore absent, unless a flag supplies them.

## Localization: device locale with default-locale fallback

`ILocaleProvider` / `DeviceLocaleProvider` turns `Application.systemLanguage` plus the OS culture into a
lowercase BCP-47-style code (`en`, `vi`, `pt-br`, `zh-tw`). It keeps the OS region when the culture's language
matches Unity's and falls back to `en`. `CatalogText.Resolve(text, locale, defaultLocale)` picks, in order:

1. the exact locale (`pt-br`)
2. its language prefix (`pt`)
3. the catalog's `default_locale`
4. any non-blank value
5. `""`

Keys are compared trimmed, lower-case, with `_` read as `-`. The HUD, the shop offers, the cost and give
amounts and bag rows all resolve through it.

## Hash-keyed on-device asset cache

`IAssetCache.Get(AssetRef)` returns an `AssetCacheEntry` keyed by the asset's `sha256`, trimmed and
lowercased, so an uppercase hash from a catalog is accepted and shares the entry of its lowercase form. One
entry is shared by every caller of the same hash.

- The entry starts in `Placeholder` with the placeholder texture (`Texture2D.grayTexture` in production),
  moves to `Loading`, then to `Ready` with the decoded texture or to `Failed`, keeping the placeholder.
  `Updated` fires on every change, after a frame yield, so callers can subscribe first. The HUD and the shop
  view swap the image in on `Updated`.
- Files live at `<Application.persistentDataPath>/asset-cache/<sha256>`. A cached file is used only when its
  SHA-256 matches and it decodes; a corrupt file is **deleted and downloaded again**.
- A download (`UnityWebRequestAssetDownloader`) is verified before it is decoded and before it is written. A
  wrong hash or an undecodable image is never written. A failed attempt retries with exponential backoff
  (3 attempts, 250 ms base).
- An invalid `sha256` (not 64 hex characters after normalisation) does not throw. `Get` logs one warning
  per distinct value and returns a new entry already in `Failed`, holding the placeholder, which is not cached.
  A HUD or shop handler that renders a bad catalog row therefore keeps running.
- **A `Failed` entry is retried later in the session.** The next `Get` for that hash after a cooldown reloads
  it on the **same** entry (`Loading`, then `Ready` or `Failed`), so existing subscribers see the image arrive.
  The cooldown starts at 5 s and doubles on each consecutive failure, capped at 5 minutes. A success resets it.
  A `Get` inside the cooldown, or while a load is running, returns the entry without a new attempt.
- Textures are destroyed with `Object.Destroy` in Play Mode and `Object.DestroyImmediate` outside it, so the
  decode-failure path does not log an error in EditMode.

Limitation: **the retry is lazy.** Nothing schedules it. A failed image reloads only when something calls
`Get` again after the cooldown, which today means a HUD rebuild (catalog change) or the shop screen rebuilding
its rows. An icon that failed on a HUD that never rebuilds stays on the placeholder until then.

## Purchase flow on `IIapServices` and `purchase_validate`

`IPurchaseService` / `PurchaseService` runs a store purchase through `IIapServices` (the client-owned `Scripts.Nakama.Economy.Purchase.Store` adapter that replaced the `3rd.IAP` adapter of the removed `com.gdk.3rd`)
and validates it with Nakama:

1. `BuyAsync(bundleId)` looks the bundle up in `Catalog.Bundles` and takes its product id for the active
   store. A new **transaction id** (GUID) is created.
2. The store purchase runs through `IIapServices.BuyProductID`. On success the receipt is
   `{"transaction_id", "product_id"}`.
3. `purchase_validate` is called with `{"store":"fake","receipt":...}`. The response must echo the
   transaction id and store and carry integer `balances`. These are applied with `ApplyAccountBalances`, then
   the full wallet is re-read with `RefreshAccountBalancesAsync`.

**`purchase_validate` runs exactly once per transaction id once it is accepted:**

- Concurrent calls for the same bundle share one in-flight attempt. Cancelling one waiter cancels neither the
  other waiter nor the validation.
- A timeout or transport failure keeps the transaction and its exact receipt. `RetryAsync(transactionId)`,
  or `BuyAsync` for the same bundle, resends the same receipt and does not start a new store purchase. The
  server answers a replay with `replayed: true`, which counts as success.
- The transaction is marked accepted **before** the wallet refresh, so a failed refresh never causes another
  validation. Retrying then only re-reads the wallet.
- A completed purchase frees the bundle, and the next `BuyAsync` gets a fresh transaction id.
- **A definitive refusal also frees the bundle**: `fake_purchases_disabled`, `unknown_product` and
  `purchase_owned_by_other_user` end the transaction, so the next `BuyAsync` starts a new store purchase.
  `invalid_receipt`, `store_unavailable`, `cap_exceeded`, `rate limited` and an unrecognised refusal keep it
  pending, and buying again resends the same receipt. `invalid_receipt` stays pending because the server
  contract (`purchase_validate`) says it also covers a store outage, so the same receipt may be resubmitted.
- A logout or a different user between steps yields `SessionChanged`, and no balance is applied.

Refusals map to `PurchaseStatus` by reason prefix: `fake_purchases_disabled`, `unknown_product`,
`cap_exceeded`, `rate limited`, `purchase_owned_by_other_user`, `invalid_receipt`, `store_unavailable`,
otherwise `Refused`. Receipts are never logged.

What this does **not** do yet:

- **Only `DummyIapServices` supplies a receipt.** `IIapServices` exposes no native receipt, so
  `ActiveStore` is `fake` only for `DummyIapServices` (the registered implementation). With any other
  implementation `BuyAsync` returns `StoreUnavailable`. `com.unity.purchasing` stays absent from the
  manifest. The server must allow fake purchases (`fake_purchases_disabled` otherwise).
- **Purchase state lives for the MainScene scope.** `PurchaseService` is a MainScene singleton, because it
  writes to that scene's `IResourceService` and a root singleton cannot depend on a child-scope service.
  `IIapServices` and the Nakama session stay root-owned. Pending transactions are in memory only, so they do
  not survive scene disposal or a restart.

`NakamaCatalogSource`, `NakamaWalletSource` and `PurchaseService` read JSON with Newtonsoft (`JObject`).
`com.unity.nuget.newtonsoft-json` is a direct dependency, pinned at **3.2.2** in both `manifest.json` and
`packages-lock.json` (lock `depth: 0`). 3.2.2 is the version the lock already resolved transitively (its
dependents request 3.2.1), so pinning it changed no resolution.

## Remote Addressables: visual keys and the placeholder

Drop models, effects and world visuals are addressed by the catalog's `visual_key`.
`AddressableAssetLoader.LoadVisualAsync(visualKey)`:

1. checks that `visualKey` has a `GameObject` location and loads it;
2. otherwise (blank key, no location, failed load) loads the generic placeholder at address
   **`visual-placeholder`** (`AddressableAssetLoader.PlaceholderVisualKey`);
3. returns `null` only when the placeholder is missing too. It never throws.

The code path is covered by `AddressableVisualTests` through the `IVisualAddressables` seam. The **assets are
not configured yet**: `AddressableAssetSettings` still has `m_BuildRemoteCatalog: 0`, and only
`Default Local Group` exists.

### HUMAN_REQUIRED Editor steps (gate `unity-asset-edit`)

These are Addressables and asset edits. Make them in the Unity Editor or through the Unity MCP tools, never by
hand-editing the YAML under `Assets/AddressableAssetsData/`. Each needs the owner's approval under the
`unity-asset-edit` gate.

1. **Remote catalog.** Open *Window > Asset Management > Addressables > Groups*. In *Addressable Asset
   Settings*, turn **Build Remote Catalog** on. In the active profile, set `RemoteBuildPath` to the published
   build output directory and `RemoteLoadPath` to its HTTP base URL.
2. **`RemoteVisuals` group.** Create a packed group named `RemoteVisuals` that uses the remote build and load
   paths. Its addresses are the catalog `visual_key` values (drop models, effects, world visuals).
3. **`visual-placeholder` prefab.** Add a generic `GameObject` prefab at address `visual-placeholder`. Until
   it exists, a missing visual key loads nothing.
4. **`Shop` UXML.** Enroll `Assets/UI/Shop/Shop.uxml` at address `Shop`. Until then the shop screen fails to
   open and logs `[Economy] shop screen could not open: Addressables failed for key 'Shop' ...`.
5. Build the Addressables content and publish the remote content to the `RemoteLoadPath` host.

## Composition (VContainer)

| Scope | Registration |
|---|---|
| root (`ClientRootInstaller`) | `GameServerCatalogSource` or `NakamaCatalogSource` as `ICatalogSource` according to the content origin; `NakamaCatalogSource`; `NakamaWalletSource` as `IAccountWalletSource`; `DeviceLocaleProvider` as `ILocaleProvider`; `UnityWebRequestAssetDownloader` as `IAssetDownloader`; `AssetCache` (gray placeholder) as `IAssetCache`; `DummyIapServices` as `IIapServices`; `AddressableAssetLoader` (production constructor) as `IVisualTreeAssetLoader`; `GameContentService` (shared by `GameServerCatalogSource` for the one `/content` download); `ConfiguredVendorPointSource` (content points of the current map plus the flag overrides) as `IVendorPointSource` |
| MainScene (`MainSceneInstaller`) | one `NetworkClientCommandChannel`; `InventoryService`, `ResourceService`, `ShopService`, `PurchaseService`; `EconomyUiHost`, `CurrencyHudViewModel`, `CurrencyHudView`, `VendorProximity`; the uitoolkit `ScreenRegistry`, `UIToolkitViewFactory`, `VContainerScreenScopeFactory`, `ScreenNavigator`; `ShopViewModel`/`ShopView` under key `Shop` (modal); entry point `EconomySceneDriver` |

`GameplayPanelDriver` now uses the container's `IInventoryService` and no longer builds its own adapter.

## Tests

EditMode, `Assets/Tests/Editor` (`NDC.Tests.Editor`), with `FakeNakamaHttp` standing in for Nakama:

| File | Covers |
|---|---|
| `Economy/Core/EconomyCatalogParserTests` | HUD currencies by flag and catalog order with no assumed id; shared definitions and localized metadata; empty and malformed catalogs; type, enum and duplicate-id refusals |
| `Economy/Core/CatalogTextTests` | exact, then language, then default locale; any-value and empty fallback; key normalization |
| `Economy/Core/ResourceServiceTests` | holder-based balances; `Changed` only from `Pump`; `operation_id` de-duplication; bag rows; partial purchase balances against a complete wallet read; in-flight wallet reads; not-modified catalog and malformed pushes; dispose |
| `Economy/AssetCache/AssetCacheTests` | placeholder until loaded and a shared entry; cache hit without download; wrong hash rejected and not written; corrupt file deleted and refetched; retry then success; exhausted retries fail; uppercase hash uses the lowercase key; invalid hash returns a `Failed` placeholder and warns once; a failed entry retries after its cooldown on the same entry; an undecodable image fails without an unexpected log |
| `Economy/Shop/ShopServiceTests` | list encoding and parsing; buy/sell send identifiers only and change nothing locally; refusals announced by `Pump`; malformed list |
| `Economy/ShopScreen/ShopScreenTests` | offers and bag send identifiers only; proximity opens the nearest vendor and closes outside the 3D range |
| `Economy/Hud/CurrencyHudTests` | visible currencies in catalog order (view and ViewModel rows), balance updated in place from a push, a new catalog replaces the rows in one list change, dispose unsubscribes and clears (idempotent), unbind and dispose tear the rows down; icon placeholder then cache completion |
| `Economy/Nakama/NakamaEconomySourceTests` | `catalog_get` with `if_hash`; not-modified vs unpublished; refusal reason; fractional wallet balance refused |
| `Economy/Purchase/PurchaseServiceTests` | one `purchase_validate` per transaction id then a wallet refresh; in-flight coalescing and cancellation; timeout retry with the exact receipt and replay; refusal mapping; a definitive refusal starts a new transaction while a retryable or unknown one keeps the receipt; fresh ids per completed purchase; failed refresh retains success; session changes; malformed response; local guards send no RPC |
| `Economy/Visuals/AddressableVisualTests` | a missing visual key loads `visual-placeholder` |
| `Economy/Content/GameContentDocumentTests` | one `/content` fetch serves `GameContentService` and `GameServerCatalogSource`; a session refresh with the current hash requests once and returns `null` on 304; vendor points cached until the map or catalog changes; `vendor_points` parsing skips malformed entries |
| `Economy/Di/ConfiguredVendorPointSourceTests` | no flag and no content means no vendors; current-map filtering and wire axes; invariant culture; content points filtered by map and replaced per map by flags; a malformed flag is logged and valid flags still apply |
| `ContainerResolutionTests` (economy cases) | root and scene economy services resolve to production implementations; `Shop` screen registration; a push reaching the HUD through the frame driver; shop errors on the calling thread |

### What stays HUMAN_REQUIRED

- **The Editor steps above** (remote catalog, `RemoteVisuals`, `visual-placeholder`, `Shop` key) under gate
  `unity-asset-edit`. No test proves the real Addressables content.
- **Play Mode against a local backend** (acceptance AC8). Start the stack (`rpg-mmo-server/backend/deploy/stack.sh up`)
  with a published catalog that has a vendor and HUD-visible currencies, then run MainScene with
  `-cuvara-status-url` (or `-cuvara-content-url`) pointing at the game server of that map. The vendor points
  come from its `/content`, so no `-cuvara-vendor-point` is needed. Walk into range,
  buy and sell, and confirm the HUD balances change from push 101 and the bag from push 100. Record it as
  owner evidence. EditMode tests cannot show a live server round trip.
- **A real store.** Only `DummyIapServices` validates. A native store adapter that exposes receipts is
  separate work.
