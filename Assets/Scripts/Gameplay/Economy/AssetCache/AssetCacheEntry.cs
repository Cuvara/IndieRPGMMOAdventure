namespace Scripts.Gameplay.Economy.AssetCache
{
    using System;
    using UnityEngine;

    public enum AssetCacheState { Placeholder, Loading, Ready, Failed }

    public sealed class AssetCacheEntry
    {
        internal AssetCacheEntry(Texture2D placeholder)
        {
            this.Texture = placeholder;
            this.State = AssetCacheState.Placeholder;
        }

        public AssetCacheState State { get; private set; }
        public Texture2D Texture { get; private set; }
        public event Action<AssetCacheEntry> Updated;

        internal void Set(AssetCacheState state, Texture2D texture = null)
        {
            this.State = state;
            if (texture != null) this.Texture = texture;
            this.Updated?.Invoke(this);
        }
    }
}
