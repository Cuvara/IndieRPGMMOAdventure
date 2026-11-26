namespace Scripts.UI
{
    using System;
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Core;
    using Cysharp.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.AddressableAssets;
    using UnityEngine.ResourceManagement.AsyncOperations;
    using UnityEngine.UIElements;

    /// <summary>Addressables operations used to resolve catalog visuals.</summary>
    public interface IVisualAddressables
    {
        UniTask<bool> HasLocationAsync(string key);
        UniTask<GameObject> LoadAsync(string key);
    }

    /// <summary>Loads UXML assets and catalog visuals via Addressables.</summary>
    public sealed class AddressableAssetLoader : IVisualTreeAssetLoader
    {
        public const string PlaceholderVisualKey = "visual-placeholder";
        private readonly IVisualAddressables visuals;

        public AddressableAssetLoader() : this(new VisualAddressables()) { }

        public AddressableAssetLoader(IVisualAddressables visuals)
        {
            this.visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
        }

        // Existing screen loading deliberately retains its error behavior.
        public async UniTask<VisualTreeAsset> LoadAsync(string key)
        {
            var handle = Addressables.LoadAssetAsync<VisualTreeAsset>(key);
            await handle.Task;
            if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                throw new KeyNotFoundException(
                    $"Addressables failed for key '{key}'. Status: {handle.Status}. Check the address is set on the UXML asset.");
            return handle.Result;
        }

        /// <summary>Loads a catalog visual or the generic placeholder; returns null if neither is available.</summary>
        public async UniTask<GameObject> LoadVisualAsync(string visualKey)
        {
            var result = await TryLoadVisualAsync(visualKey);
            if (result != null || visualKey == PlaceholderVisualKey)
                return result;
            return await TryLoadVisualAsync(PlaceholderVisualKey);
        }

        private async UniTask<GameObject> TryLoadVisualAsync(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            try
            {
                if (!await visuals.HasLocationAsync(key)) return null;
                return await visuals.LoadAsync(key);
            }
            catch (Exception)
            {
                // Invalid keys, failed operations and a missing placeholder all resolve safely.
                return null;
            }
        }

        private sealed class VisualAddressables : IVisualAddressables
        {
            public async UniTask<bool> HasLocationAsync(string key)
            {
                var handle = Addressables.LoadResourceLocationsAsync(key, typeof(GameObject));
                try
                {
                    await handle.Task;
                    return handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null && handle.Result.Count > 0;
                }
                finally
                {
                    Addressables.Release(handle);
                }
            }

            public async UniTask<GameObject> LoadAsync(string key)
            {
                var handle = Addressables.LoadAssetAsync<GameObject>(key);
                try
                {
                    await handle.Task;
                    if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null)
                        return handle.Result;
                }
                catch (Exception)
                {
                    Addressables.Release(handle);
                    throw;
                }
                Addressables.Release(handle);
                return null;
            }
        }
    }
}
