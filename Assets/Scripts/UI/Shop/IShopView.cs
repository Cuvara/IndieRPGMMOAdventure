namespace Scripts.UI.Shop
{
    using System;
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Core;
    public interface IShopView : IUIToolkitView
    {
        event Action<string> BuyClicked;
        event Action<string> SellClicked;
        event Action CloseClicked;
        void ShowOffers(IReadOnlyList<ShopRow> rows);
        void ShowBag(IReadOnlyList<ShopRow> rows);
        void ShowError(string error);
    }
}
