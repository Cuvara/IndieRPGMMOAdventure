namespace Scripts.UI.Hud.Currency
{
    using System;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;

    /// <summary>Projects resource snapshots into a currency view. Dispose when the host closes.</summary>
    public sealed class CurrencyHudPresenter : IDisposable
    {
        private readonly IResourceService resources;
        private readonly ILocaleProvider locale;
        private readonly IAssetCache assets;
        private readonly ICurrencyHudView view;
        private EconomyCatalogView catalog;
        private bool disposed;

        public CurrencyHudPresenter(IResourceService resources, ILocaleProvider locale, IAssetCache assets, ICurrencyHudView view)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.locale = locale ?? throw new ArgumentNullException(nameof(locale));
            this.assets = assets ?? throw new ArgumentNullException(nameof(assets));
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            this.resources.Changed += this.OnChanged;
            this.OnChanged();
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.resources.Changed -= this.OnChanged;
            this.view.Clear();
        }

        private void OnChanged()
        {
            var current = this.resources.Catalog;
            if (!ReferenceEquals(this.catalog, current))
            {
                this.catalog = current;
                this.view.Clear();
                foreach (var currency in current.HudCurrencies)
                    this.view.AddCurrency(currency.Id, CatalogText.Resolve(currency.Name, this.locale.Locale, current.DefaultLocale),
                        this.resources.GetBalance(currency.Id), currency.Icon == null ? null : this.assets.Get(currency.Icon));
                return;
            }
            foreach (var currency in current.HudCurrencies)
                this.view.SetBalance(currency.Id, this.resources.GetBalance(currency.Id));
        }
    }
}
