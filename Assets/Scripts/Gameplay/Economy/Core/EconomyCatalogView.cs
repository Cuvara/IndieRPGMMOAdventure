namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using Shared.GameLogic.Content;

    /// <summary>Immutable presentation snapshot of one live economy catalog.</summary>
    public sealed class EconomyCatalogView
    {
        public static EconomyCatalogView Empty { get; } = new EconomyCatalogView(
            new EconomyCatalog(EconomyCatalog.SchemaV1, "en"), 0, string.Empty);

        public EconomyCatalogView(EconomyCatalog catalog, long version, string hash)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            this.Version = version;
            this.Hash = hash ?? string.Empty;
            this.DefaultLocale = catalog.DefaultLocale;
            this.Currencies = catalog.Currencies;
            var visible = new List<CurrencyDefinition>();
            foreach (var currency in this.Currencies)
                if (currency.HudVisible && !currency.Deprecated) visible.Add(currency);
            this.HudCurrencies = visible.AsReadOnly();
            var items = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
            foreach (var item in catalog.Items) items.Add(item.Id, item);
            this.Items = new ReadOnlyDictionary<string, ItemDefinition>(items);
            this.Vendors = catalog.Vendors;
            this.Offers = catalog.Offers;
            this.Bundles = catalog.Bundles;
        }

        public long Version { get; }
        public string Hash { get; }
        public string DefaultLocale { get; }
        public IReadOnlyList<CurrencyDefinition> Currencies { get; }
        public IReadOnlyList<CurrencyDefinition> HudCurrencies { get; }

        /// <summary>Shared items; LocalizedName is the locale map, Name the legacy default string.</summary>
        public IReadOnlyDictionary<string, ItemDefinition> Items { get; }
        public IReadOnlyList<VendorDefinition> Vendors { get; }
        public IReadOnlyList<OfferDefinition> Offers { get; }
        public IReadOnlyList<BundleDefinition> Bundles { get; }
    }
}
