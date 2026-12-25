#if UNITY_EDITOR
namespace Tests.Runtime
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Managers;
    using Cuvara.UIToolkit.TestSupport;
    using Cuvara.UIToolkit.View;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Scripts.UI.Shop;
    using UiShopView = Scripts.UI.Shop.ShopView;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;

    /// <summary>
    /// The real <c>ShopView</c> over the real <c>Assets/UI/Shop/Shop.uxml</c> and the real
    /// <see cref="ShopViewModel"/> over fakes of the shop, inventory, resource, locale and
    /// asset-cache services — opened through the real <see cref="ScreenNavigator"/>, the way the
    /// game opens it, under the real binding system: a live <see cref="UIDocument"/>,
    /// <c>SetBinding</c> paths and the virtualized offer and bag <see cref="ListView"/>s.
    /// </summary>
    /// <remarks>
    /// <para>Editor-only (<c>#if UNITY_EDITOR</c>) because the UXML is loaded through
    /// <c>AssetDatabase</c>, like <see cref="HudViewBindingTests"/>.</para>
    /// <para>The navigator is what drives the ViewModel's open (it subscribes to the services
    /// and loads the vendor) and what the close command pops, so the test reaches both through
    /// the public flow API instead of the ViewModel's internal <c>OpenAsync</c>. The
    /// navigator's own seams — <see cref="FakeScopeFactory"/> and
    /// <see cref="FakeVisualTreeAssetLoader"/> from the package's test-support assembly — stand
    /// in for the container and for the asset loader.</para>
    /// </remarks>
    public class ShopViewBindingTests
    {
        private const string UxmlPath = "Assets/UI/Shop/Shop.uxml";
        private const string VendorId = "vendor";
        private const int MaxSettleFrames = 60;

        private GameObject documentObject;
        private PanelSettings panelSettings;
        private ScreenNavigator navigator;
        private FakeScopeFactory scopes;
        private ShopViewModel viewModel;
        private VisualElement root;
        private FakeShop shop;
        private FakeInventory inventory;

        [TearDown]
        public void TearDown()
        {
            this.navigator?.Dispose();
            if (this.documentObject != null) UnityEngine.Object.DestroyImmediate(this.documentObject);
            if (this.panelSettings != null) UnityEngine.Object.DestroyImmediate(this.panelSettings);

            this.navigator = null;
            this.scopes = null;
            this.viewModel = null;
            this.root = null;
            this.shop = null;
            this.inventory = null;
            this.documentObject = null;
            this.panelSettings = null;
            LogAssert.ignoreFailingMessages = false;
        }

        private VisualElement BuildPanelRoot()
        {
            // A runtime panel with no theme style sheet logs about it; not what these tests are
            // about. Asserted here rather than in [SetUp] because [UnityTest] resets LogAssert
            // state after SetUp has already run.
            LogAssert.ignoreFailingMessages = true;

            this.panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            this.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;

            this.documentObject = new GameObject(nameof(ShopViewBindingTests));
            this.documentObject.SetActive(false);

            var uiDocument = this.documentObject.AddComponent<UIDocument>();
            uiDocument.panelSettings = this.panelSettings;

            this.documentObject.SetActive(true);

            var panelRoot = uiDocument.rootVisualElement;
            Assert.That(panelRoot, Is.Not.Null, "The UIDocument produced no root element.");

            // The shop stretches to its layer, and a virtualized list only builds rows once it
            // has a size: give the panel one.
            panelRoot.style.width = 600;
            panelRoot.style.height = 900;
            return panelRoot;
        }

        /// <summary>Opens the shop for <see cref="VendorId"/> through the navigator and returns its (bound) ViewModel.</summary>
        private async UniTask<ShopViewModel> OpenShopAsync()
        {
            this.root = this.BuildPanelRoot();

            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            Assert.That(asset, Is.Not.Null, $"missing {UxmlPath} — did the shop UXML move without this test following?");

            this.shop = new FakeShop();
            this.inventory = new FakeInventory();
            this.inventory.Current.Items.Add(new ItemStack { InstanceId = "stack", ItemId = "potion", Container = ItemContainers.Bag, Quantity = 3 });

            var name = new LocalizedText(new Dictionary<string, string> { { "en", "Potion" } });
            var item = new ItemDefinition("potion", name, ItemSlot.None, ItemRarity.Common, 99, 0, 0, 0, "en", sellValue: new[] { new ResourceEntry("coin", 2) });
            var offer = new OfferDefinition("offer", name, new[] { new ResourceEntry("coin", 5) }, new[] { new ResourceEntry("potion", 1) });
            var catalog = new EconomyCatalogView(new EconomyCatalog(EconomyCatalog.SchemaV1, "en", items: new[] { item }, offers: new[] { offer }), 1, "hash");

            var wireOffer = new ShopOffer { OfferId = "offer" };
            wireOffer.Cost.Add(new ResourceDelta { ResourceId = "coin", Delta = 5 });
            wireOffer.Give.Add(new ResourceDelta { ResourceId = "potion", Delta = 1 });
            this.shop.Result.Offers.Add(wireOffer);

            this.viewModel = new ShopViewModel(this.shop, this.inventory, new FakeResources { Catalog = catalog }, new FixedLocale(), new NoAssets());

            var loader = new FakeVisualTreeAssetLoader();
            loader.Add(UiShopView.AssetKey, asset);

            this.scopes = new FakeScopeFactory();
            this.scopes.Bind<ShopViewModel>(() => this.viewModel);

            var registry = new ScreenRegistry();
            registry.Register(typeof(ShopViewModel), typeof(UiShopView), UiShopView.AssetKey);

            var showLayer = new VisualElement();
            showLayer.style.flexGrow = 1;
            var hiddenLayer = new VisualElement();
            var overlayLayer = new VisualElement();
            this.root.Add(showLayer);
            this.root.Add(hiddenLayer);
            this.root.Add(overlayLayer);

            this.navigator = new ScreenNavigator(
                registry,
                this.scopes,
                new UIToolkitViewFactory(loader),
                new ViewLayers(new VisualElementViewLayer(showLayer), new VisualElementViewLayer(hiddenLayer), new VisualElementViewLayer(overlayLayer)));

            await this.navigator.PushAsync<ShopViewModel, string>(VendorId);
            Assert.That(this.navigator.Depth, Is.EqualTo(1), "the shop did not open");
            return this.viewModel;
        }

        private ListView Offers => this.root.Q<ListView>("offers");

        private ListView Bag => this.root.Q<ListView>("bag");

        private Label ErrorLabel => this.root.Q<Label>("error");

        private Button CloseButton => this.root.Q<Button>("close");

        private static List<string> RowNames(ListView list) =>
            list.Query<Label>("name").ToList().Select(label => label.text).ToList();

        private static bool ShowsText(ListView list, string text) =>
            list.Query<Label>().ToList().Exists(label => label.text == text);

        /// <summary>Yields frames until <paramref name="condition"/> holds, so the panel's binding updater and the lists' layout have run.</summary>
        private static async UniTask SettleUntil(Func<bool> condition)
        {
            for (var i = 0; i < 3; ++i) await UniTask.Yield();
            for (var i = 0; i < MaxSettleFrames && !condition(); ++i) await UniTask.Yield();
        }

        private static void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTest]
        public IEnumerator OffersAndBag_PopulateTheirLists() => UniTask.ToCoroutine(async () =>
        {
            var vm = await this.OpenShopAsync();
            await SettleUntil(() => RowNames(this.Offers).Count > 0 && RowNames(this.Bag).Count > 0);

            Assert.That(this.Offers.itemsSource, Is.SameAs(vm.Offers), "the list is handed over as-is, not copied");
            Assert.That(this.Bag.itemsSource, Is.SameAs(vm.Bag));
            Assert.That(vm.Offers.Count, Is.EqualTo(1));
            Assert.That(vm.Bag.Count, Is.EqualTo(1));

            Assert.That(RowNames(this.Offers), Is.EqualTo(new[] { "Potion" }));
            Assert.That(ShowsText(this.Offers, "5 coin"), Is.True, "the offer's cost");
            Assert.That(ShowsText(this.Offers, "1 Potion"), Is.True, "what the offer gives");

            Assert.That(RowNames(this.Bag), Is.EqualTo(new[] { "Potion x3" }));
            Assert.That(ShowsText(this.Bag, "2 coin"), Is.True, "what the vendor pays for the stack");
        });

        [UnityTest]
        public IEnumerator TheBagList_FollowsTheInventory() => UniTask.ToCoroutine(async () =>
        {
            var vm = await this.OpenShopAsync();
            await SettleUntil(() => RowNames(this.Bag).Count > 0);

            this.inventory.Current.Items.Add(new ItemStack { InstanceId = "stack-2", ItemId = "potion", Container = ItemContainers.Bag, Quantity = 5 });
            this.inventory.RaiseChanged();
            await SettleUntil(() => RowNames(this.Bag).Contains("Potion x5"));

            Assert.That(vm.Bag.Count, Is.EqualTo(2));
            Assert.That(this.Bag.itemsSource, Is.SameAs(vm.Bag), "new contents, same list instance");
            Assert.That(RowNames(this.Bag), Is.EquivalentTo(new[] { "Potion x3", "Potion x5" }));
        });

        [UnityTest]
        public IEnumerator ARowButton_RunsTheViewModelCommand_WithThatRowsId() => UniTask.ToCoroutine(async () =>
        {
            await this.OpenShopAsync();
            await SettleUntil(() => RowNames(this.Offers).Count > 0 && RowNames(this.Bag).Count > 0);

            Click(this.Offers.Query<Button>().First());
            Assert.That(this.shop.Bought, Is.EqualTo(VendorId + "/offer"), "the offer id, nothing else, goes to the service");
            Assert.That(this.shop.Sold, Is.Null);

            Click(this.Bag.Query<Button>().First());
            Assert.That(this.shop.Sold, Is.EqualTo(VendorId + "/stack"), "the stack's instance id goes to the service");
        });

        [UnityTest]
        public IEnumerator ErrorText_FollowsTheShopService() => UniTask.ToCoroutine(async () =>
        {
            await this.OpenShopAsync();
            await SettleUntil(() => true);
            Assert.That(this.ErrorLabel.text, Is.Empty);

            this.shop.LastError = "out_of_range";
            this.shop.RaiseChanged();
            await SettleUntil(() => this.ErrorLabel.text == "out_of_range");

            Assert.That(this.ErrorLabel.text, Is.EqualTo("out_of_range"), "a refusal reaches the error line through the binding");

            this.shop.LastError = string.Empty;
            this.shop.RaiseChanged();
            await SettleUntil(() => this.ErrorLabel.text.Length == 0);

            Assert.That(this.ErrorLabel.text, Is.Empty);
        });

        [UnityTest]
        public IEnumerator TheCloseButton_RunsTheCloseCommand_AndTheScreenGoes() => UniTask.ToCoroutine(async () =>
        {
            await this.OpenShopAsync();
            await SettleUntil(() => true);
            Assert.That(this.navigator.Depth, Is.EqualTo(1));

            Click(this.CloseButton);
            await SettleUntil(() => this.navigator.Depth == 0);

            Assert.That(this.navigator.Depth, Is.Zero, "the close command pops the shop off the stack");
            Assert.That(this.scopes.Disposed, Is.EqualTo(1), "closing releases the screen's scope");
        });

        [UnityTest]
        public IEnumerator ClosingTheScreen_ReleasesTheViewBindings_AndTheServiceSubscriptions() => UniTask.ToCoroutine(async () =>
        {
            var vm = await this.OpenShopAsync();
            await SettleUntil(() => RowNames(this.Offers).Count > 0);

            var view = (BaseBindableView<ShopViewModel>)((IUIToolkitScreen)vm).View;
            var bindings = view.Bindings;
            var offers = this.Offers;
            Assert.That(view.IsBound, Is.True);
            Assert.That(bindings.LiveCount, Is.GreaterThan(0), "the view registered bindings to release");

            await this.navigator.PopAsync();

            Assert.That(view.IsBound, Is.False);
            Assert.That(bindings.LiveCount, Is.Zero);
            Assert.That(offers.itemsSource, Is.Null, "a closed shop's list no longer shows the ViewModel's rows");

            // The service subscriptions went with the screen: a later refusal reaches nothing.
            this.shop.LastError = "later";
            this.shop.RaiseChanged();
            await SettleUntil(() => true);
            Assert.That(vm.Error, Is.Empty);
        });

        private sealed class FixedLocale : ILocaleProvider
        {
            public string Locale => "en";
        }

        private sealed class NoAssets : IAssetCache
        {
            public AssetCacheEntry Get(AssetRef asset) => throw new InvalidOperationException("no asset is requested: every amount in these tests is icon-less");
        }

        private sealed class FakeResources : IResourceService
        {
            public EconomyCatalogView Catalog { get; set; }

            public IReadOnlyList<ItemStack> BagRows => Array.Empty<ItemStack>();

            public event Action Changed;

            public long GetBalance(string resourceId) => 0;

            public UniTask RefreshCatalogAsync(CancellationToken ct) => UniTask.CompletedTask;

            public UniTask RefreshAccountBalancesAsync(CancellationToken ct) => UniTask.CompletedTask;

            public void ApplyAccountBalances(IReadOnlyDictionary<string, long> balances)
            {
            }

            public void Pump() => this.Changed?.Invoke();
        }

        private sealed class FakeInventory : IInventoryService
        {
            public InventoryView Current { get; } = new InventoryView();

            public string LastError => string.Empty;

            public event Action Changed;

            public void RaiseChanged() => this.Changed?.Invoke();

            public UniTask<bool> RefreshAsync(CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> PickupAsync(string entityId, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> EquipAsync(string instanceId, string slot, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> UnequipAsync(string slot, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public UniTask<bool> UseAsync(string instanceId, CancellationToken cancellationToken) => UniTask.FromResult(true);

            public void Pump()
            {
            }
        }

        private sealed class FakeShop : IShopService
        {
            public readonly Shared.GameLogic.Gameplay.ShopView Result = new Shared.GameLogic.Gameplay.ShopView();

            public string Bought;
            public string Sold;

            public string LastError { get; set; } = string.Empty;

            public event Action Changed;

            public void RaiseChanged() => this.Changed?.Invoke();

            public UniTask<Shared.GameLogic.Gameplay.ShopView> ListAsync(string vendorId, CancellationToken cancellationToken) => UniTask.FromResult(this.Result);

            public UniTask<bool> BuyAsync(string vendorId, string offerId, CancellationToken cancellationToken)
            {
                this.Bought = vendorId + "/" + offerId;
                return UniTask.FromResult(true);
            }

            public UniTask<bool> SellAsync(string vendorId, string instanceId, CancellationToken cancellationToken)
            {
                this.Sold = vendorId + "/" + instanceId;
                return UniTask.FromResult(true);
            }

            public void Pump()
            {
            }
        }
    }
}
#endif
