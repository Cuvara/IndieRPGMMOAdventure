namespace Scripts.Gameplay.Economy.AssetCache
{
    using Shared.GameLogic.Content;

    public interface IAssetCache
    {
        AssetCacheEntry Get(AssetRef asset);
    }
}
