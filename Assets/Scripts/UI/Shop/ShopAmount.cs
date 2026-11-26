namespace Scripts.UI.Shop
{
    using Scripts.Gameplay.Economy.AssetCache;
    public sealed class ShopAmount
    {
        public string Name { get; set; }
        public long Amount { get; set; }
        public AssetCacheEntry Icon { get; set; }
    }
}
