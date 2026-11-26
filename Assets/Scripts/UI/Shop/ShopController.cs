namespace Scripts.UI.Shop
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Gameplay;
    /// <summary>Projects server snapshots into rows and sends identifier-only intents.</summary>
    public sealed class ShopController : IDisposable
    {
        private readonly IShopView view; private readonly IShopService shop; private readonly IInventoryService inventory;
        private readonly IResourceService resources; private readonly ILocaleProvider locale; private readonly IAssetCache assets;
        private readonly CancellationToken ct; private readonly string vendor; private Shared.GameLogic.Gameplay.ShopView snapshot;
        private bool disposed;
        public ShopController(IShopView view, IShopService shop, IInventoryService inventory, IResourceService resources, ILocaleProvider locale, IAssetCache assets, string vendor, CancellationToken ct)
        {
            this.view = view; this.shop = shop; this.inventory = inventory; this.resources = resources; this.locale = locale; this.assets = assets; this.vendor = vendor; this.ct = ct;
            view.BuyClicked += this.Buy; view.SellClicked += this.Sell; shop.Changed += this.Error; inventory.Changed += this.Render; resources.Changed += this.Render;
        }
        public async UniTask LoadAsync()
        {
            var result = await this.shop.ListAsync(this.vendor, this.ct);
            if (this.disposed || this.ct.IsCancellationRequested) return;
            this.snapshot = result; this.Render(); this.Error();
        }
        public void Dispose()
        {
            if (this.disposed) return; this.disposed = true;
            this.view.BuyClicked -= this.Buy; this.view.SellClicked -= this.Sell; this.shop.Changed -= this.Error; this.inventory.Changed -= this.Render; this.resources.Changed -= this.Render;
        }
        private void Buy(string id) { this.shop.BuyAsync(this.vendor, id, this.ct).Forget(); }
        private void Sell(string id) { this.shop.SellAsync(this.vendor, id, this.ct).Forget(); }
        private void Error() { this.view.ShowError(this.shop.LastError); }
        private ShopAmount Amount(string id, long amount)
        {
            var catalog = this.resources.Catalog;
            foreach (var currency in catalog.Currencies)
                if (currency.Id == id) return new ShopAmount { Name = CatalogText.Resolve(currency.Name, this.locale.Locale, catalog.DefaultLocale), Amount = amount, Icon = currency.Icon == null ? null : this.assets.Get(currency.Icon) };
            if (catalog.Items.TryGetValue(id, out var item)) return new ShopAmount { Name = CatalogText.Resolve(item.LocalizedName, this.locale.Locale, catalog.DefaultLocale), Amount = amount, Icon = item.Icon == null ? null : this.assets.Get(item.Icon) };
            return new ShopAmount { Name = id, Amount = amount };
        }
        private void Render()
        {
            var catalog = this.resources.Catalog; var offers = new List<ShopRow>(); var bag = new List<ShopRow>();
            if (this.snapshot != null) foreach (var offer in this.snapshot.Offers)
            {
                var name = offer.OfferId;
                foreach (var definition in catalog.Offers) if (definition.Id == offer.OfferId) { name = CatalogText.Resolve(definition.Name, this.locale.Locale, catalog.DefaultLocale); break; }
                var cost = new List<ShopAmount>(); var give = new List<ShopAmount>();
                foreach (var entry in offer.Cost) cost.Add(this.Amount(entry.ResourceId, entry.Delta));
                foreach (var entry in offer.Give) give.Add(this.Amount(entry.ResourceId, entry.Delta));
                offers.Add(new ShopRow { Id = offer.OfferId, Name = name, Cost = cost, Give = give });
            }
            if (this.inventory.Current != null) foreach (var stack in this.inventory.Current.Items)
            {
                if (stack == null || stack.Container != ItemContainers.Bag || stack.Quantity == 0 || !catalog.Items.TryGetValue(stack.ItemId, out var item) || item.SellValue.Count == 0) continue;
                var give = new List<ShopAmount>(); foreach (var entry in item.SellValue) give.Add(this.Amount(entry.ResourceId, entry.Delta));
                bag.Add(new ShopRow { Id = stack.InstanceId, Name = CatalogText.Resolve(item.LocalizedName, this.locale.Locale, catalog.DefaultLocale) + " x" + stack.Quantity, Give = give });
            }
            this.view.ShowOffers(offers); this.view.ShowBag(bag);
        }
    }
}
