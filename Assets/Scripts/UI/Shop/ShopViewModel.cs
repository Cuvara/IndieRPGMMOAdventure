namespace Scripts.UI.Shop
{
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Gameplay;
    using Unity.Properties;
    using WireShopView = Shared.GameLogic.Gameplay.ShopView;

    /// <summary>
    /// The vendor shop screen's ViewModel (MVVM, com.cuvara.uitoolkit 0.12): projects the
    /// server's shop and inventory snapshots into rows and sends identifier-only intents.
    /// The model is the vendor id (<c>PushAsync&lt;ShopViewModel, string&gt;(vendorId)</c>).
    /// </summary>
    /// <remarks>
    /// <para><b>The server is the only truth.</b> Buy and sell send the offer id or the stack's
    /// instance id and change nothing locally; the rows redraw when the inventory or resource
    /// service reports the server's new view, and a refusal shows in <see cref="Error"/>.</para>
    /// <para>Service subscriptions live on the screen's <see cref="ScreenSubscriptions"/>, so
    /// they end when the screen closes; pending requests use the screen's lifetime token.</para>
    /// </remarks>
    public sealed class ShopViewModel : BaseScreenViewModel<string>
    {
        private readonly IShopService shop;
        private readonly IInventoryService inventory;
        private readonly IResourceService resources;
        private readonly ILocaleProvider locale;
        private readonly IAssetCache assets;
        private string vendor;
        private WireShopView snapshot;
        private string error = string.Empty;

        public ShopViewModel(IShopService shop, IInventoryService inventory, IResourceService resources, ILocaleProvider locale, IAssetCache assets)
        {
            this.shop = shop;
            this.inventory = inventory;
            this.resources = resources;
            this.locale = locale;
            this.assets = assets;

            this.Buy = new UICommand<string>(this.OnBuy);
            this.Sell = new UICommand<string>(this.OnSell);
            this.Close = new UICommand(() => this.Nav.PopAsync().Forget());
        }

        /// <summary>The vendor's offers.</summary>
        public BindableList<ShopRow> Offers { get; } = new BindableList<ShopRow>();

        /// <summary>The bag stacks this vendor would buy.</summary>
        public BindableList<ShopRow> Bag { get; } = new BindableList<ShopRow>();

        /// <summary>The shop service's last refusal, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>Buys an offer by id.</summary>
        public UICommand<string> Buy { get; }

        /// <summary>Sells a bag stack by instance id.</summary>
        public UICommand<string> Sell { get; }

        /// <summary>Closes the shop.</summary>
        public UICommand Close { get; }

        protected override UniTask OnInitializeAsync(string vendorId, ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            return this.OpenAsync(vendorId, subscriptions, cancellationToken);
        }

        /// <summary>
        /// The body of <see cref="OnInitializeAsync"/>: subscribe to the services on
        /// <paramref name="subscriptions"/>, then load the vendor's offers. Internal so EditMode
        /// tests drive it without a navigator.
        /// </summary>
        internal async UniTask OpenAsync(string vendorId, ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.vendor = vendorId;
            this.snapshot = null;

            this.shop.Changed += this.UpdateError;
            this.inventory.Changed += this.Render;
            this.resources.Changed += this.Render;
            subscriptions.AddAction(() =>
            {
                this.shop.Changed -= this.UpdateError;
                this.inventory.Changed -= this.Render;
                this.resources.Changed -= this.Render;
            });

            var result = await this.shop.ListAsync(vendorId, cancellationToken);
            if (cancellationToken.IsCancellationRequested) return;

            this.snapshot = result;
            this.Render();
            this.UpdateError();
        }

        private void OnBuy(string offerId)
        {
            if (string.IsNullOrEmpty(offerId) || this.vendor == null) return;
            this.shop.BuyAsync(this.vendor, offerId, this.Lifetime).Forget();
        }

        private void OnSell(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId) || this.vendor == null) return;
            this.shop.SellAsync(this.vendor, instanceId, this.Lifetime).Forget();
        }

        private void UpdateError() => this.Error = this.shop.LastError;

        private ShopAmount Amount(string id, long amount)
        {
            var catalog = this.resources.Catalog;
            foreach (var currency in catalog.Currencies)
            {
                if (currency.Id == id)
                {
                    return new ShopAmount
                    {
                        Name = CatalogText.Resolve(currency.Name, this.locale.Locale, catalog.DefaultLocale),
                        Amount = amount,
                        Icon = currency.Icon == null ? null : this.assets.Get(currency.Icon),
                    };
                }
            }

            if (catalog.Items.TryGetValue(id, out var item))
            {
                return new ShopAmount
                {
                    Name = CatalogText.Resolve(item.LocalizedName, this.locale.Locale, catalog.DefaultLocale),
                    Amount = amount,
                    Icon = item.Icon == null ? null : this.assets.Get(item.Icon),
                };
            }

            return new ShopAmount { Name = id, Amount = amount };
        }

        private void Render()
        {
            var catalog = this.resources.Catalog;
            var offers = new List<ShopRow>();
            var bag = new List<ShopRow>();

            if (this.snapshot != null)
            {
                foreach (var offer in this.snapshot.Offers)
                {
                    var name = offer.OfferId;
                    foreach (var definition in catalog.Offers)
                    {
                        if (definition.Id == offer.OfferId)
                        {
                            name = CatalogText.Resolve(definition.Name, this.locale.Locale, catalog.DefaultLocale);
                            break;
                        }
                    }

                    var cost = new List<ShopAmount>();
                    var give = new List<ShopAmount>();
                    foreach (var entry in offer.Cost) cost.Add(this.Amount(entry.ResourceId, entry.Delta));
                    foreach (var entry in offer.Give) give.Add(this.Amount(entry.ResourceId, entry.Delta));
                    offers.Add(new ShopRow { Id = offer.OfferId, Name = name, Cost = cost, Give = give });
                }
            }

            if (this.inventory.Current != null)
            {
                foreach (var stack in this.inventory.Current.Items)
                {
                    if (stack == null || stack.Container != ItemContainers.Bag || stack.Quantity == 0 ||
                        !catalog.Items.TryGetValue(stack.ItemId, out var item) || item.SellValue.Count == 0)
                    {
                        continue;
                    }

                    var give = new List<ShopAmount>();
                    foreach (var entry in item.SellValue) give.Add(this.Amount(entry.ResourceId, entry.Delta));
                    bag.Add(new ShopRow
                    {
                        Id = stack.InstanceId,
                        Name = CatalogText.Resolve(item.LocalizedName, this.locale.Locale, catalog.DefaultLocale) + " x" + stack.Quantity,
                        Give = give,
                    });
                }
            }

            this.Offers.ReplaceAll(offers);
            this.Bag.ReplaceAll(bag);
        }
    }
}
