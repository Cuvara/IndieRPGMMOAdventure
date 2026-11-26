namespace Scripts.UI.Shop
{
    using System.Collections.Generic;
    public sealed class ShopRow
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public IReadOnlyList<ShopAmount> Cost { get; set; }
        public IReadOnlyList<ShopAmount> Give { get; set; }
    }
}
