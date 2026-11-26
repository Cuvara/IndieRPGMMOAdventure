namespace Scripts.Gameplay.Economy.AssetCache
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Shared.GameLogic.Content;
    using UnityEngine;

    // Get and entry notifications must be used on the Unity main thread.
    public sealed class AssetCache : IAssetCache
    {
        private readonly IAssetDownloader downloader;
        private readonly Texture2D placeholder;
        private readonly string root;
        private readonly int maxAttempts;
        private readonly TimeSpan retryDelay;
        private readonly Dictionary<string, AssetCacheEntry> entries = new Dictionary<string, AssetCacheEntry>(StringComparer.Ordinal);

        public AssetCache(IAssetDownloader downloader, Texture2D placeholder, string root = null,
            int maxAttempts = 3, TimeSpan? retryDelay = null)
        {
            this.downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
            this.placeholder = placeholder != null ? placeholder : throw new ArgumentNullException(nameof(placeholder));
            this.root = root ?? Path.Combine(Application.persistentDataPath, "asset-cache");
            if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            this.maxAttempts = maxAttempts;
            this.retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(250);
            if (this.retryDelay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(retryDelay));
        }

        public AssetCacheEntry Get(AssetRef asset)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            if (!IsHash(asset.Sha256)) throw new ArgumentException("Expected a lowercase SHA-256 hash.", nameof(asset));
            if (this.entries.TryGetValue(asset.Sha256, out var existing)) return existing;
            var entry = new AssetCacheEntry(this.placeholder);
            this.entries.Add(asset.Sha256, entry);
            this.LoadAsync(asset, entry).Forget();
            return entry;
        }

        private async UniTaskVoid LoadAsync(AssetRef asset, AssetCacheEntry entry)
        {
            // Allow callers to subscribe before any completion, even for an immediate cache hit.
            await UniTask.Yield();
            try
            {
                entry.Set(AssetCacheState.Loading);
                Directory.CreateDirectory(this.root);
                var path = Path.Combine(this.root, asset.Sha256);
                if (File.Exists(path))
                {
                    var cached = File.ReadAllBytes(path);
                    if (Matches(cached, asset.Sha256) && TryDecode(cached, out var cachedTexture))
                    {
                        entry.Set(AssetCacheState.Ready, cachedTexture);
                        return;
                    }
                    File.Delete(path);
                }

                for (var attempt = 0; attempt < this.maxAttempts; attempt++)
                {
                    try
                    {
                        var bytes = await this.downloader.DownloadAsync(asset.Url, CancellationToken.None);
                        await UniTask.SwitchToMainThread();
                        if (!Matches(bytes, asset.Sha256)) throw new InvalidDataException("Downloaded asset hash mismatch.");
                        if (!TryDecode(bytes, out var texture)) throw new InvalidDataException("Asset image could not be decoded.");
                        try { File.WriteAllBytes(path, bytes); }
                        catch { UnityEngine.Object.Destroy(texture); throw; }
                        entry.Set(AssetCacheState.Ready, texture);
                        return;
                    }
                    catch (Exception)
                    {
                        await UniTask.SwitchToMainThread();
                        if (attempt + 1 == this.maxAttempts) break;
                        if (this.retryDelay > TimeSpan.Zero)
                            await UniTask.Delay(TimeSpan.FromTicks(this.retryDelay.Ticks * (1L << Math.Min(attempt, 10))));
                    }
                }
            }
            catch (Exception)
            {
                // I/O errors are surfaced through the entry state, preserving its placeholder.
            }
            await UniTask.SwitchToMainThread();
            entry.Set(AssetCacheState.Failed);
        }

        private static bool TryDecode(byte[] bytes, out Texture2D texture)
        {
            texture = new Texture2D(2, 2);
            if (texture.LoadImage(bytes)) return true;
            UnityEngine.Object.Destroy(texture);
            texture = null;
            return false;
        }

        private static bool Matches(byte[] bytes, string expected)
        {
            if (bytes == null) return false;
            using var sha = SHA256.Create();
            var digest = sha.ComputeHash(bytes);
            var hex = new StringBuilder(64);
            foreach (var value in digest) hex.Append(value.ToString("x2"));
            return string.Equals(hex.ToString(), expected, StringComparison.Ordinal);
        }

        private static bool IsHash(string hash)
        {
            if (hash == null || hash.Length != 64) return false;
            foreach (var c in hash)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }
    }
}
