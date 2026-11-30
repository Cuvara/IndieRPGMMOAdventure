namespace Scripts.UI.Hud.Currency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Scripts.Gameplay.Economy.AssetCache;
    using UnityEngine.UIElements;

    /// <summary>Owns a child container of the supplied host and detaches cache listeners on clear.</summary>
    public sealed class CurrencyHudView : ICurrencyHudView, IDisposable
    {
        private readonly VisualElement root = new VisualElement();
        private readonly Dictionary<string, Label> balances = new Dictionary<string, Label>(StringComparer.Ordinal);
        private readonly List<Action> unsubscribe = new List<Action>();

        public CurrencyHudView(VisualElement host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            this.root.name = "currency-hud";
            host.Add(this.root);
        }

        public void AddCurrency(string id, string name, long balance, AssetCacheEntry icon)
        {
            var row = new VisualElement { name = "currency-" + id };
            row.style.flexDirection = FlexDirection.Row;
            var image = new Image { name = "icon" };
            image.style.width = 24;
            image.style.height = 24;
            if (icon != null)
            {
                image.image = icon.Texture;
                Action<AssetCacheEntry> update = entry => image.image = entry.Texture;
                icon.Updated += update;
                this.unsubscribe.Add(() => icon.Updated -= update);
            }
            row.Add(image);
            row.Add(new Label(name) { name = "name" });
            var amount = new Label(balance.ToString(CultureInfo.InvariantCulture)) { name = "balance" };
            row.Add(amount);
            this.balances.Add(id, amount);
            this.root.Add(row);
        }

        public void SetBalance(string id, long balance)
        {
            if (this.balances.TryGetValue(id, out var label)) label.text = balance.ToString(CultureInfo.InvariantCulture);
        }

        public void Clear()
        {
            foreach (var remove in this.unsubscribe) remove();
            this.unsubscribe.Clear();
            this.balances.Clear();
            this.root.Clear();
        }

        public void Dispose()
        {
            this.Clear();
            this.root.RemoveFromHierarchy();
        }
    }
}
