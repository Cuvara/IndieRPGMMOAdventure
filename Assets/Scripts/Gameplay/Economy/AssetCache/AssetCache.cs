namespace Scripts.Gameplay.Economy.AssetCache
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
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
        private readonly TimeSpan failureBackoffBase;
        private readonly TimeSpan failureBackoffCap;
        private readonly Dictionary<string, CacheRecord> entries = new Dictionary<string, CacheRecord>(StringComparer.Ordinal);
        private readonly HashSet<string> warnedHashes = new HashSet<string>(StringComparer.Ordinal);

        public AssetCache(IAssetDownloader downloader, Texture2D placeholder, string root = null,
            int maxAttempts = 3, TimeSpan? retryDelay = null,
            TimeSpan? failureBackoffBase = null, TimeSpan? failureBackoffCap = null)
        {
            this.downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
            this.placeholder = placeholder != null ? placeholder : throw new ArgumentNullException(nameof(placeholder));
            this.root = root ?? Path.Combine(Application.persistentDataPath, "asset-cache");
            if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            this.maxAttempts = maxAttempts;
            this.retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(250);
            if (this.retryDelay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(retryDelay));
            this.failureBackoffBase = failureBackoffBase ?? TimeSpan.FromSeconds(5);
            this.failureBackoffCap = failureBackoffCap ?? TimeSpan.FromMinutes(5);
            if (this.failureBackoffBase < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(failureBackoffBase));
            if (this.failureBackoffCap < this.failureBackoffBase) throw new ArgumentOutOfRangeException(nameof(failureBackoffCap));
        }

        public AssetCacheEntry Get(AssetRef asset)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            var hash = (asset.Sha256 ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsHash(hash))
            {
                if (this.warnedHashes.Add(hash)) UnityEngine.Debug.LogWarning($"Invalid asset SHA-256 hash: '{hash}'.");
                var invalid = new AssetCacheEntry(this.placeholder);
                invalid.Set(AssetCacheState.Failed);
                return invalid;
            }

            if (!this.entries.TryGetValue(hash, out var record))
            {
                record = new CacheRecord(new AssetCacheEntry(this.placeholder));
                this.entries.Add(hash, record);
            }
            if (!record.Loading && (record.Entry.State == AssetCacheState.Placeholder ||
                (record.Entry.State == AssetCacheState.Failed && record.FailedAt.Elapsed >= record.Backoff)))
            {
                record.Loading = true;
                this.LoadAsync(asset.Url, hash, record).Forget();
            }
            return record.Entry;
        }

        private async UniTaskVoid LoadAsync(string url, string hash, CacheRecord record)
        {
            var entry = record.Entry;
            // Allow callers to subscribe before any completion, even for an immediate cache hit.
            await UniTask.Yield();
            try
            {
                entry.Set(AssetCacheState.Loading);
                Directory.CreateDirectory(this.root);
                var path = Path.Combine(this.root, hash);
                if (File.Exists(path))
                {
                    var cached = File.ReadAllBytes(path);
                    if (Matches(cached, hash) && TryDecode(cached, out var cachedTexture))
                    {
                        record.Succeeded();
                        entry.Set(AssetCacheState.Ready, cachedTexture);
                        return;
                    }
                    File.Delete(path);
                }

                for (var attempt = 0; attempt < this.maxAttempts; attempt++)
                {
                    try
                    {
                        var bytes = await this.downloader.DownloadAsync(url, CancellationToken.None);
                        await UniTask.SwitchToMainThread();
                        if (!Matches(bytes, hash)) throw new InvalidDataException("Downloaded asset hash mismatch.");
                        if (!TryDecode(bytes, out var texture)) throw new InvalidDataException("Asset image could not be decoded.");
                        try { File.WriteAllBytes(path, bytes); }
                        catch { DestroyTexture(texture); throw; }
                        record.Succeeded();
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
            record.Failed(this.failureBackoffBase, this.failureBackoffCap);
            entry.Set(AssetCacheState.Failed);
        }

        private sealed class CacheRecord
        {
            public CacheRecord(AssetCacheEntry entry) { this.Entry = entry; }
            public AssetCacheEntry Entry { get; }
            public bool Loading { get; set; }
            public Stopwatch FailedAt { get; } = new Stopwatch();
            public TimeSpan Backoff { get; private set; }
            private int failures;

            public void Succeeded()
            {
                this.Loading = false;
                this.failures = 0;
                this.Backoff = TimeSpan.Zero;
                this.FailedAt.Reset();
            }

            public void Failed(TimeSpan baseDelay, TimeSpan cap)
            {
                this.Loading = false;
                if (this.failures < 63) this.failures++;
                var ticks = baseDelay.Ticks;
                for (var i = 1; i < this.failures && ticks < cap.Ticks; i++)
                    ticks = ticks > cap.Ticks / 2 ? cap.Ticks : ticks * 2;
                this.Backoff = TimeSpan.FromTicks(Math.Min(ticks, cap.Ticks));
                this.FailedAt.Restart();
            }
        }

        private static void DestroyTexture(Texture2D texture)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
        }

        private static bool TryDecode(byte[] bytes, out Texture2D texture)
        {
            texture = new Texture2D(2, 2);
            if (texture.LoadImage(bytes)) return true;
            DestroyTexture(texture);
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
