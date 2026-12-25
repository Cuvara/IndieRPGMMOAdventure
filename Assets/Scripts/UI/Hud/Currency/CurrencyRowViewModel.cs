namespace Scripts.UI.Hud.Currency
{
    using System;
    using Cuvara.UIToolkit.ViewModel;
    using Scripts.Gameplay.Economy.AssetCache;
    using Unity.Properties;

    /// <summary>
    /// One currency line of the HUD: the catalog identity (id, resolved name, icon) is fixed for the
    /// row's life, and the balance is the one notifying property.
    /// </summary>
    /// <remarks>
    /// Plain C#, no <c>VisualElement</c>. A new catalog produces new rows (the
    /// <see cref="CurrencyHudViewModel"/> replaces the whole list); a balance push only writes
    /// <see cref="Balance"/>, and the <c>Set</c> guard turns an unchanged balance into no work.
    /// </remarks>
    public sealed class CurrencyRowViewModel : BindableViewModel
    {
        private long balance;

        public CurrencyRowViewModel(string id, string name, long balance, AssetCacheEntry icon)
        {
            this.Id = id ?? throw new ArgumentNullException(nameof(id));
            this.Name = name ?? string.Empty;
            this.balance = balance;
            this.Icon = icon;
        }

        /// <summary>The catalog currency id; the row element is named <c>currency-&lt;id&gt;</c>.</summary>
        public string Id { get; }

        /// <summary>The display name, resolved for the locale when the row was built.</summary>
        public string Name { get; }

        /// <summary>The icon's cache entry, or null when the currency has none. Its texture can change.</summary>
        public AssetCacheEntry Icon { get; }

        /// <summary>The current balance.</summary>
        [CreateProperty]
        public long Balance
        {
            get => this.balance;
            set => this.Set(ref this.balance, value);
        }
    }
}
