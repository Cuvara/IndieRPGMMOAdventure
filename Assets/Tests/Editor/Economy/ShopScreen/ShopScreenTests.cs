namespace Tests.Editor.Economy.ShopScreen
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Cuvara.UIToolkit.Core;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Scripts.UI.Shop;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using UnityEngine;
    using UnityEngine.UIElements;

    public sealed class ShopScreenTests
    {
        [Test]
        public void OffersAndBag_SendOnlyIdentifiersAndKeepSnapshots()
        {
            var name = new LocalizedText(new Dictionary<string, string> { { "en", "Potion" }, { "vi", "Thuoc" } });
            var item = new ItemDefinition("potion", name, ItemSlot.None, ItemRarity.Common, 99, 0, 0, 0, "en", sellValue: new[] { new ResourceEntry("coin", 2) });
            var offer = new OfferDefinition("offer", name, new[] { new ResourceEntry("coin", 5) }, new[] { new ResourceEntry("potion", 1) });
            var catalog = new EconomyCatalogView(new EconomyCatalog(EconomyCatalog.SchemaV1, "en", items: new[] { item }, offers: new[] { offer }), 1, "hash");
            var resources = new Resources { Catalog = catalog }; var inventory = new Inventory();
            inventory.Current.Items.Add(new ItemStack { InstanceId = "stack", ItemId = "potion", Container = ItemContainers.Bag, Quantity = 3 });
            var shop = new Shop(); var wireOffer = new ShopOffer { OfferId = "offer" };
            wireOffer.Cost.Add(new ResourceDelta { ResourceId = "coin", Delta = 5 }); wireOffer.Give.Add(new ResourceDelta { ResourceId = "potion", Delta = 1 }); shop.Result.Offers.Add(wireOffer);
            var view = new View(); using var controller = new ShopController(view, shop, inventory, resources, new FixedLocale(), new NoAssets(), "vendor", CancellationToken.None);
            controller.LoadAsync().GetAwaiter().GetResult();
            Assert.That(view.Offers.Count, Is.EqualTo(1)); Assert.That(view.Offers[0].Name, Is.EqualTo("Thuoc")); Assert.That(view.Offers[0].Cost[0].Amount, Is.EqualTo(5));
            Assert.That(view.Bag.Count, Is.EqualTo(1)); Assert.That(view.Bag[0].Give[0].Amount, Is.EqualTo(2));
            view.Buy("offer"); view.Sell("stack");
            Assert.That(shop.Bought, Is.EqualTo("vendor/offer")); Assert.That(shop.Sold, Is.EqualTo("vendor/stack"));
            Assert.That(inventory.Current.Items[0].Quantity, Is.EqualTo(3)); Assert.That(shop.Result.Offers.Count, Is.EqualTo(1));
            shop.LastError = "out_of_range"; shop.Notify(); Assert.That(view.Error, Is.EqualTo("out_of_range"));
        }
        [Test]
        public void Proximity_OpensNearestAndClosesOutsideThreeDimensionalRange()
        {
            var proximity = new VendorProximity(new TestPoints());
            Assert.That(proximity.VendorAt(new Vector3(0, 0, 0)), Is.EqualTo("near"));
            Assert.That(proximity.VendorAt(new Vector3(0, 3, 0)), Is.EqualTo("near"));
            Assert.That(proximity.VendorAt(new Vector3(0, 3.01f, 0)), Is.Null);
        }
        private sealed class TestPoints : IVendorPointSource { public IReadOnlyList<VendorPoint> Points => new[] { new VendorPoint("a", "near", 0, 0, 0), new VendorPoint("b", "far", 2, 0, 0) }; }
        private sealed class FixedLocale : ILocaleProvider { public string Locale => "vi-vn"; }
        private sealed class NoAssets : IAssetCache { public AssetCacheEntry Get(AssetRef asset) => throw new InvalidOperationException(); }
        private sealed class Resources : IResourceService
        {
            public EconomyCatalogView Catalog { get; set; } public event Action Changed;
            public long GetBalance(string id) => 0; public IReadOnlyList<ItemStack> BagRows => Array.Empty<ItemStack>();
            public UniTask RefreshCatalogAsync(CancellationToken ct) => UniTask.CompletedTask; public UniTask RefreshAccountBalancesAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void ApplyAccountBalances(IReadOnlyDictionary<string, long> balances) { } public void Pump() { }
        }
        private sealed class Inventory : IInventoryService
        {
            public InventoryView Current { get; } = new InventoryView(); public string LastError => ""; public event Action Changed;
            public UniTask<bool> RefreshAsync(CancellationToken ct) => UniTask.FromResult(true); public UniTask<bool> PickupAsync(string id, CancellationToken ct) => UniTask.FromResult(true);
            public UniTask<bool> EquipAsync(string id, string slot, CancellationToken ct) => UniTask.FromResult(true); public UniTask<bool> UnequipAsync(string slot, CancellationToken ct) => UniTask.FromResult(true); public UniTask<bool> UseAsync(string id, CancellationToken ct) => UniTask.FromResult(true); public void Pump() { }
        }
        private sealed class Shop : IShopService
        {
            public readonly Shared.GameLogic.Gameplay.ShopView Result = new Shared.GameLogic.Gameplay.ShopView(); public string LastError { get; set; } public string Bought; public string Sold; public event Action Changed;
            public UniTask<Shared.GameLogic.Gameplay.ShopView> ListAsync(string id, CancellationToken ct) => UniTask.FromResult(this.Result);
            public UniTask<bool> BuyAsync(string vendor, string id, CancellationToken ct) { this.Bought = vendor + "/" + id; return UniTask.FromResult(true); }
            public UniTask<bool> SellAsync(string vendor, string id, CancellationToken ct) { this.Sold = vendor + "/" + id; return UniTask.FromResult(true); }
            public void Pump() { } public void Notify() => this.Changed?.Invoke();
        }
        private sealed class View : IShopView
        {
            public event Action<string> BuyClicked; public event Action<string> SellClicked; public event Action CloseClicked;
            public event Action ViewDidOpen; public event Action ViewDidClose; public event Action ViewDidDestroy;
            public VisualElement Root => null; public IViewSurface ViewSurface => null;
            public IReadOnlyList<ShopRow> Offers; public IReadOnlyList<ShopRow> Bag; public string Error;
            public void ShowOffers(IReadOnlyList<ShopRow> rows) => this.Offers = rows; public void ShowBag(IReadOnlyList<ShopRow> rows) => this.Bag = rows; public void ShowError(string error) => this.Error = error;
            public void Buy(string id) => this.BuyClicked?.Invoke(id); public void Sell(string id) => this.SellClicked?.Invoke(id);
            public UniTask Open() => UniTask.CompletedTask; public UniTask Close() => UniTask.CompletedTask; public void Hide() { } public void Show() { } public void DestroySelf() { }
        }
    }
}
