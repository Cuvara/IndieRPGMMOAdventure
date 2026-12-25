namespace Scripts.Nakama.Economy.Purchase.Store
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Minimal store adapter used by <see cref="PurchaseService"/>. It replaces the <c>3rd.IAP</c> adapter of the
    /// removed ThirdPartyServices package and keeps its type and member signatures. It exposes no native receipt, so
    /// only <see cref="DummyIapServices"/> can supply a purchase that Nakama validates (store <c>fake</c>).
    /// </summary>
    public interface IIapServices
    {
        /// <summary>Registers the products the store can sell.</summary>
        void InitIapServices(Dictionary<string, IAPModel> iapPack, string environment = "production");

        /// <summary>Starts a purchase. <paramref name="onComplete"/> receives the product id and a result code.</summary>
        void BuyProductID(string productId, Action<string, int> onComplete = null, Action<string> onFailed = null);

        /// <summary>Returns the localized store price of the product, or <paramref name="defaultPrice"/> when unknown.</summary>
        string GetPriceById(string productId, string defaultPrice);

        /// <summary>Restores earlier purchases.</summary>
        void RestorePurchases(Action onComplete, Action onFail = null);

        /// <summary>Returns true when the player owns the product.</summary>
        bool IsProductOwned(string productId);

        /// <summary>Returns the store data of the product.</summary>
        ProductData GetProductData(string productId);
    }
}
