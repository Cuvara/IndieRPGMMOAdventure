namespace Scripts.UI.Shop
{
    using System;
    using System.Collections.Generic;
    using Cuvara.UIToolkit.View;
    using Scripts.Gameplay.Economy.AssetCache;
    using UnityEngine.UIElements;
    public sealed class ShopView : BaseUIToolkitView, IShopView
    {
        public const string AssetKey = "Shop";
        private readonly List<ShopRow> offers = new List<ShopRow>(); private readonly List<ShopRow> bag = new List<ShopRow>();
        private readonly ListView offerList; private readonly ListView bagList; private readonly Label error;
        public ShopView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent(); this.offerList = this.Root.Q<ListView>("offers"); this.bagList = this.Root.Q<ListView>("bag"); this.error = this.Root.Q<Label>("error");
            this.Setup(this.offerList, this.offers, true); this.Setup(this.bagList, this.bag, false);
            this.Root.Q<Button>("close").clicked += () => this.CloseClicked?.Invoke();
        }
        public event Action<string> BuyClicked; public event Action<string> SellClicked; public event Action CloseClicked;
        public void ShowOffers(IReadOnlyList<ShopRow> rows) { this.offers.Clear(); this.offers.AddRange(rows); this.offerList.RefreshItems(); }
        public void ShowBag(IReadOnlyList<ShopRow> rows) { this.bag.Clear(); this.bag.AddRange(rows); this.bagList.RefreshItems(); }
        public void ShowError(string value) { this.error.text = value ?? string.Empty; }
        protected override void OnDestroySelf()
        {
            this.offerList.Query<VisualElement>("amounts").ForEach(ClearAmounts);
            this.bagList.Query<VisualElement>("amounts").ForEach(ClearAmounts);
            base.OnDestroySelf();
        }
        private void Setup(ListView list, List<ShopRow> rows, bool buy)
        {
            list.itemsSource = rows; list.selectionType = SelectionType.None;
            list.makeItem = () => { var row = new VisualElement(); row.AddToClassList("shop-row"); var name = new Label { name = "name" }; row.Add(name); var amounts = new VisualElement { name = "amounts" }; row.Add(amounts); var button = new Button { text = buy ? "Buy" : "Sell" }; button.clicked += () => { if (row.userData is ShopRow item) { if (buy) this.BuyClicked?.Invoke(item.Id); else this.SellClicked?.Invoke(item.Id); } }; row.Add(button); return row; };
            list.bindItem = (element, index) => { var item = rows[index]; element.userData = item; element.Q<Label>("name").text = item.Name; var amounts = element.Q<VisualElement>("amounts"); ClearAmounts(amounts); AddAmounts(amounts, "Cost", item.Cost); AddAmounts(amounts, "Give", item.Give); };
            list.unbindItem = (element, index) => { element.userData = null; ClearAmounts(element.Q<VisualElement>("amounts")); };
            list.destroyItem = element => ClearAmounts(element.Q<VisualElement>("amounts"));
        }
        private static void AddAmounts(VisualElement parent, string caption, IReadOnlyList<ShopAmount> amounts)
        {
            if (amounts == null || amounts.Count == 0) return;
            parent.Add(new Label(caption + ":"));
            foreach (var amount in amounts)
            {
                var line = new VisualElement(); line.AddToClassList("shop-amount"); var image = new Image(); image.AddToClassList("shop-icon");
                if (amount.Icon != null) { var entry = amount.Icon; image.image = entry.Texture; Action<AssetCacheEntry> update = current => image.image = current.Texture; entry.Updated += update; line.userData = new ShopSubscription(() => entry.Updated -= update); }
                line.Add(image); line.Add(new Label(amount.Amount + " " + amount.Name)); parent.Add(line);
            }
        }
        private static void ClearAmounts(VisualElement parent) { foreach (var child in parent.Children()) (child.userData as IDisposable)?.Dispose(); parent.Clear(); }
    }
}
