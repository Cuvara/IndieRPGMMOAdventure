namespace Scripts.UI.Hud.Currency
{
    using System;
    using System.Collections.Generic;
    using Cuvara.UIToolkit.ViewModel;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;

    /// <summary>
    /// The currency HUD's state (MVVM, com.cuvara.uitoolkit): one <see cref="CurrencyRowViewModel"/>
    /// per catalog HUD currency, kept in step with <see cref="IResourceService"/>.
    /// Dispose when the scene closes.
    /// </summary>
    /// <remarks>
    /// <para>Rows are rebuilt when the catalog instance changes (the localized name and the icon
    /// come from the catalog); every other change only writes the balances in place, so the
    /// View refreshes no list for a balance push.</para>
    /// <para>Rows exist from construction, before any View binds. Plain C#: no
    /// <c>VisualElement</c>, testable with NUnit alone.</para>
    /// </remarks>
    public sealed class CurrencyHudViewModel : BindableViewModel, IDisposable
    {
        private readonly IResourceService resources;
        private readonly ILocaleProvider locale;
        private readonly IAssetCache assets;
        private readonly Dictionary<string, CurrencyRowViewModel> byId = new Dictionary<string, CurrencyRowViewModel>(StringComparer.Ordinal);
        private EconomyCatalogView catalog;
        private bool disposed;

        public CurrencyHudViewModel(IResourceService resources, ILocaleProvider locale, IAssetCache assets)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.locale = locale ?? throw new ArgumentNullException(nameof(locale));
            this.assets = assets ?? throw new ArgumentNullException(nameof(assets));
            this.resources.Changed += this.OnChanged;
            this.OnChanged();
        }

        /// <summary>The visible currencies, in catalog order. Swapped with <c>ReplaceAll</c>, never replaced.</summary>
        public BindableList<CurrencyRowViewModel> Rows { get; } = new BindableList<CurrencyRowViewModel>();

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.resources.Changed -= this.OnChanged;
            this.byId.Clear();
            this.Rows.Clear();
        }

        private void OnChanged()
        {
            var current = this.resources.Catalog;
            if (!ReferenceEquals(this.catalog, current))
            {
                this.catalog = current;
                this.byId.Clear();
                var rows = new List<CurrencyRowViewModel>(current.HudCurrencies.Count);
                foreach (var currency in current.HudCurrencies)
                {
                    var row = new CurrencyRowViewModel(currency.Id,
                        CatalogText.Resolve(currency.Name, this.locale.Locale, current.DefaultLocale),
                        this.resources.GetBalance(currency.Id),
                        currency.Icon == null ? null : this.assets.Get(currency.Icon));
                    this.byId.Add(currency.Id, row);
                    rows.Add(row);
                }

                this.Rows.ReplaceAll(rows);
                return;
            }

            foreach (var currency in current.HudCurrencies)
            {
                if (this.byId.TryGetValue(currency.Id, out var row)) row.Balance = this.resources.GetBalance(currency.Id);
            }
        }
    }
}
