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

    /// <summary>Sources used to resolve UXML assets without coupling callers to Unity operations.</summary>
    public interface IVisualTreeAssetSources
    {
        UniTask<bool> HasAddressableLocationAsync(string key);
        UniTask<VisualTreeAsset> LoadAddressableAsync(string key);
        UniTask<VisualTreeAsset> LoadResourceAsync(string key);
    }

    /// <summary>Loads UXML from Addressables or Resources, and catalog visuals from Addressables.</summary>
    public sealed class AddressableAssetLoader : IVisualTreeAssetLoader
    {
        public const string PlaceholderVisualKey = "visual-placeholder";
        private readonly IVisualAddressables visuals;
        private readonly IVisualTreeAssetSources layouts;

        public AddressableAssetLoader() : this(new VisualAddressables()) { }

        public AddressableAssetLoader(IVisualAddressables visuals) : this(visuals, new VisualTreeAssetSources()) { }

        public AddressableAssetLoader(IVisualAddressables visuals, IVisualTreeAssetSources layouts)
        {
            this.visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
            this.layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
        }

        public async UniTask<VisualTreeAsset> LoadAsync(string key)
        {
            // Probe first: missing Addressables keys must not log InvalidKeyException before
            // their Resources layout (for example Social/Matchmaking) can be loaded.
            Exception locationException = null;
            var hasLocation = false;
            try
            {
                hasLocation = await layouts.HasAddressableLocationAsync(key);
            }
            catch (Exception exception) when (!(exception is OperationCanceledException))
            {
                // A catalog failure must not prevent a Resources fallback, but keep its cause
                // so a missing fallback does not hide the original Addressables error.
                locationException = exception;
            }
            if (hasLocation)
                return await layouts.LoadAddressableAsync(key);

            var resource = await layouts.LoadResourceAsync(key);
            if (resource != null) return resource;
            throw new KeyNotFoundException(
                $"No UXML asset for key '{key}' in Addressables or Resources. Check its address or Resources path.",
                locationException);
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

        private sealed class VisualTreeAssetSources : IVisualTreeAssetSources
        {
            public async UniTask<bool> HasAddressableLocationAsync(string key)
            {
                var handle = Addressables.LoadResourceLocationsAsync(key, typeof(VisualTreeAsset));
                try
                {
                    await handle.Task;
                    if (handle.Status != AsyncOperationStatus.Succeeded)
                        throw handle.OperationException ?? new InvalidOperationException(
                            $"Addressables location lookup failed for key '{key}'. Status: {handle.Status}.");
                    return handle.Result != null && handle.Result.Count > 0;
                }
                finally
                {
                    Addressables.Release(handle);
                }
            }

            public async UniTask<VisualTreeAsset> LoadAddressableAsync(string key)
            {
                var handle = Addressables.LoadAssetAsync<VisualTreeAsset>(key);
                try
                {
                    await handle.Task;
                    if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                        throw new KeyNotFoundException(
                            $"Addressables failed for key '{key}'. Status: {handle.Status}. Check the address is set on the UXML asset.");
                    // Retain successful asset handles, as before, while views use their layouts.
                    return handle.Result;
                }
                catch
                {
                    Addressables.Release(handle);
                    throw;
                }
            }

            public async UniTask<VisualTreeAsset> LoadResourceAsync(string key)
            {
                var request = Resources.LoadAsync<VisualTreeAsset>(key);
                await request;
                return request.asset as VisualTreeAsset;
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
