namespace Scripts.UI.Hud.Currency
{
    using Scripts.Gameplay.Economy.AssetCache;

    public interface ICurrencyHudView
    {
        void Clear();
        void AddCurrency(string id, string name, long balance, AssetCacheEntry icon);
        void SetBalance(string id, long balance);
    }
}
