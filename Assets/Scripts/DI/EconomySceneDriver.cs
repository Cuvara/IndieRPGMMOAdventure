namespace Scripts.DI
{
    using System;
    using Cuvara.Netcode.Client;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.UI.Hud.Currency;
    using Scripts.UI.Shop;
    using UnityEngine;
    using VContainer.Unity;

    /// <summary>Main-thread notifications and proximity-driven shop navigation for one scene.</summary>
    public sealed class EconomySceneDriver : IStartable, ITickable, IDisposable
    {
        private readonly NetworkClient client;
        private readonly IResourceService resources;
        private readonly IShopService shop;
        private readonly VendorProximity vendors;
        private readonly ScreenNavigator navigator;
        private readonly EconomyUiHost host;
        private readonly CurrencyHudView currencyView;
        private string handledVendor;
        private bool navigating;
        private bool disposed;

        public EconomySceneDriver(NetworkClient client, IResourceService resources, IShopService shop,
            VendorProximity vendors, ScreenNavigator navigator, EconomyUiHost host,
            CurrencyHudViewModel currencies, CurrencyHudView currencyView)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.shop = shop ?? throw new ArgumentNullException(nameof(shop));
            this.vendors = vendors ?? throw new ArgumentNullException(nameof(vendors));
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.currencyView = currencyView ?? throw new ArgumentNullException(nameof(currencyView));
            if (currencies == null) throw new ArgumentNullException(nameof(currencies));

            // Bound at construction, not in Start: the rows exist from the first frame the driver does.
            this.currencyView.Bind(currencies);
        }

        public void Start() => this.host.Start();

        public void Tick()
        {
            if (this.disposed) return;
            this.resources.Pump();
            this.shop.Pump();
            this.host.Pump();
            if (!this.host.CanShowScreens || this.navigating || this.navigator.IsBusy) return;

            // Both the replicated position and configured points use wire axes (x/y ground,
            // z up). Do not convert only one of them to Unity's axes before testing distance.
            var vendor = this.client.State == NetworkClientState.InWorld &&
                         this.client.World.TryGet(this.client.UserId, out var self)
                ? this.vendors.VendorAt(new Vector3(self.X, self.Y, self.Z)) : null;
            if (string.Equals(vendor, this.handledVendor, StringComparison.Ordinal)) return;
            this.handledVendor = vendor;
            this.ChangeVendorAsync(vendor).Forget();
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.currencyView.Unbind();
            // Cancels a binding shop before the scene's resource services are torn down.
            this.navigator.Dispose();
        }

        private async UniTask ChangeVendorAsync(string vendor)
        {
            this.navigating = true;
            try
            {
                if (this.navigator.Top is ShopViewModel) await this.navigator.PopAsync();
                if (!this.disposed && vendor != null)
                    await this.navigator.PushAsync<ShopViewModel, string>(vendor);
            }
            catch (Exception exception)
            {
                if (!this.disposed) Debug.LogWarning("[Economy] shop screen could not open: " + exception.Message);
            }
            finally { this.navigating = false; }
        }
    }
}
