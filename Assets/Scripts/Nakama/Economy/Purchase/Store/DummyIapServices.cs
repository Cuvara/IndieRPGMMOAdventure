namespace Scripts.Nakama.Economy.Purchase.Store
{
    using System;
    using System.Collections.Generic;
    using UnityEngine.Scripting;

    /// <summary>
    /// Store adapter that completes every purchase at once, without a store. It replaces the <c>DummyIapServices</c>
    /// of the removed ThirdPartyServices package (<c>3rd.IAP</c> adapter). It is the only implementation that validates
    /// against Nakama (store <c>fake</c>). Its methods are not virtual on purpose: tests re-implement
    /// <see cref="IIapServices"/> with <c>new</c> to count calls.
    /// </summary>
    [Preserve]
    public class DummyIapServices : IIapServices
    {
        public void InitIapServices(Dictionary<string, IAPModel> iapPack, string environment = "production")
        {
        }

        public void BuyProductID(string productId, Action<string, int> onComplete = null, Action<string> onFailed = null)
        {
            onComplete?.Invoke(productId, 1);
        }

        public string GetPriceById(string productId, string defaultPrice) => defaultPrice;

        public void RestorePurchases(Action onComplete, Action onFail = null)
        {
            onComplete?.Invoke();
        }

        public bool IsProductOwned(string productId) => true;

        public ProductData GetProductData(string productId) => new();
    }
}
