namespace Scripts.UI.Shop
{
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    public sealed class ShopPresenter : BaseUIToolkitScreenPresenter<IShopView, string>
    {
        private readonly IShopService shop; private readonly IInventoryService inventory; private readonly IResourceService resources; private readonly ILocaleProvider locale; private readonly IAssetCache assets;
        public ShopPresenter(IShopService shop, IInventoryService inventory, IResourceService resources, ILocaleProvider locale, IAssetCache assets)
        { this.shop = shop; this.inventory = inventory; this.resources = resources; this.locale = locale; this.assets = assets; }
        protected override async UniTask OnBindAsync(string vendorId, ScreenSubscriptions subscriptions, CancellationToken ct)
        {
            var controller = new ShopController(this.View, this.shop, this.inventory, this.resources, this.locale, this.assets, vendorId, ct);
            subscriptions.Add(controller);
            System.Action close = () => this.Nav.PopAsync().Forget();
            this.View.CloseClicked += close;
            subscriptions.Add(new ShopSubscription(() => this.View.CloseClicked -= close));
            await controller.LoadAsync();
        }
    }
}
