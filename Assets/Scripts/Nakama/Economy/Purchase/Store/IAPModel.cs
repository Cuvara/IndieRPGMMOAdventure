namespace Scripts.Nakama.Economy.Purchase.Store
{
    /// <summary>One sellable product registered with <see cref="IIapServices"/>.</summary>
    public class IAPModel
    {
        public string Id { get; set; }
        public ProductType ProductType { get; set; }
    }

    /// <summary>The kind of a store product.</summary>
    public enum ProductType
    {
        Consumable,
        NonConsumable,
        Subscription,
    }
}
