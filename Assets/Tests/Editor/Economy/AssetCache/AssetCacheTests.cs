namespace Tests.Editor.Economy.AssetCache
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy.AssetCache;
    using Shared.GameLogic.Content;
    using UnityEngine;
    using UnityEngine.LowLevel;
    using UnityEngine.TestTools;
    using Cache = Scripts.Gameplay.Economy.AssetCache.AssetCache;

    /// <remarks>
    /// <para>
    /// <see cref="Cache"/> defers its work with <c>await UniTask.Yield()</c>, which completes
    /// on UniTask's Update runner. These tests run that runner themselves (<see cref="PumpFrame"/>)
    /// instead of waiting for the editor to do it, because in EditMode the only other driver is
    /// UniTask's <c>EditorApplication.update</c> hook, and that hook does nothing while
    /// <c>EditorApplication.isCompiling</c> is true.
    /// </para>
    /// <para>
    /// That flag can stay true for a whole test run. Any script compilation requested after the
    /// runner has called <c>EditorApplication.LockReloadAssemblies()</c> cannot finish its domain
    /// reload until the run ends. On Unity 6000.6 the Unity MCP package's NuGet configurator
    /// re-imports the <c>Assets/Plugins/NuGet</c> DLLs at every editor start, and that requests
    /// exactly such a compilation. A batchmode <c>-runTests</c> that wins the race therefore saw
    /// every continuation stay queued, and these tests failed with "Cache did not complete"
    /// (2026-11-30). Running alone, they passed.
    /// </para>
    /// </remarks>
    public sealed class AssetCacheTests
    {
        private const int MaxPumpedFrames = 120;

        private string root;
        private Texture2D placeholder;
        private byte[] image;
        private AssetRef asset;

        [SetUp]
        public void SetUp()
        {
            this.root = Path.Combine(Path.GetTempPath(), "economy-cache-" + Guid.NewGuid().ToString("N"));
            this.placeholder = new Texture2D(2, 2);
            var source = new Texture2D(2, 2);
            this.image = source.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(source);
            using var sha = SHA256.Create();
            var hash = new StringBuilder();
            foreach (var b in sha.ComputeHash(this.image)) hash.Append(b.ToString("x2"));
            this.asset = new AssetRef("https://example.test/icon.png", hash.ToString(), 2, 2);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(this.placeholder);
            if (Directory.Exists(this.root)) Directory.Delete(this.root, true);
        }

        [Test]
        public void PlaceholderUntilLoadedAndConcurrentRequestsShareEntry()
        {
            var downloader = new FakeDownloader();
            var pending = new UniTaskCompletionSource<byte[]>();
            downloader.Responses.Enqueue(() => pending.Task);
            var cache = this.Create(downloader);
            var entry = cache.Get(this.asset);
            Assert.AreEqual(AssetCacheState.Placeholder, entry.State);
            Assert.AreSame(this.placeholder, entry.Texture);
            Assert.AreSame(entry, cache.Get(this.asset));
            PumpFrame();
            Assert.AreEqual(AssetCacheState.Loading, entry.State);
            pending.TrySetResult(this.image);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Ready, entry.State);
            Assert.AreNotSame(this.placeholder, entry.Texture);
            Assert.AreEqual(1, downloader.Calls);
            UnityEngine.Object.DestroyImmediate(entry.Texture);
        }

        [Test]
        public void ValidCacheHitDoesNotDownload()
        {
            Directory.CreateDirectory(this.root);
            File.WriteAllBytes(Path.Combine(this.root, this.asset.Sha256), this.image);
            var downloader = new FakeDownloader();
            var entry = this.Create(downloader).Get(this.asset);
            Assert.AreEqual(AssetCacheState.Placeholder, entry.State, "a cache hit still completes a frame later");
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Ready, entry.State);
            Assert.AreEqual(0, downloader.Calls);
            UnityEngine.Object.DestroyImmediate(entry.Texture);
        }

        [Test]
        public void WrongHashIsRejectedAndNotWritten()
        {
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() => UniTask.FromResult(new byte[] { 1, 2, 3 }));
            var entry = this.Create(downloader, 1).Get(this.asset);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Failed, entry.State);
            Assert.AreSame(this.placeholder, entry.Texture);
            Assert.IsFalse(File.Exists(Path.Combine(this.root, this.asset.Sha256)));
            Assert.AreEqual(1, downloader.Calls);
        }

        [Test]
        public void CorruptFileIsDeletedAndRefetched()
        {
            Directory.CreateDirectory(this.root);
            var path = Path.Combine(this.root, this.asset.Sha256);
            File.WriteAllBytes(path, new byte[] { 9 });
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() =>
            {
                Assert.IsFalse(File.Exists(path));
                return UniTask.FromResult(this.image);
            });
            var entry = this.Create(downloader).Get(this.asset);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Ready, entry.State);
            CollectionAssert.AreEqual(this.image, File.ReadAllBytes(path));
            Assert.AreEqual(1, downloader.Calls);
            UnityEngine.Object.DestroyImmediate(entry.Texture);
        }

        [Test]
        public void FailedDownloadRetriesThenSucceeds()
        {
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() => UniTask.FromException<byte[]>(new IOException("offline")));
            downloader.Responses.Enqueue(() => UniTask.FromResult(this.image));
            var entry = this.Create(downloader).Get(this.asset);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Ready, entry.State);
            Assert.AreEqual(2, downloader.Calls);
            UnityEngine.Object.DestroyImmediate(entry.Texture);
        }

        [Test]
        public void ExhaustedRetriesFail()
        {
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() => UniTask.FromException<byte[]>(new IOException("offline")));
            downloader.Responses.Enqueue(() => UniTask.FromException<byte[]>(new IOException("offline")));
            var entry = this.Create(downloader, 2).Get(this.asset);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Failed, entry.State);
            Assert.AreSame(this.placeholder, entry.Texture);
            Assert.AreEqual(2, downloader.Calls);
        }

        [Test]
        public void UppercaseHashUsesLowercaseCacheKey()
        {
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() => UniTask.FromResult(this.image));
            var cache = this.Create(downloader);
            var upper = new AssetRef(this.asset.Url, "  " + this.asset.Sha256.ToUpperInvariant() + "  ", 2, 2);
            var entry = cache.Get(upper);
            Assert.AreSame(entry, cache.Get(this.asset));
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Ready, entry.State);
            Assert.AreEqual(1, downloader.Calls);
            Assert.IsTrue(File.Exists(Path.Combine(this.root, this.asset.Sha256)));
            UnityEngine.Object.DestroyImmediate(entry.Texture);
        }

        [Test]
        public void InvalidHashReturnsFailedPlaceholderAndWarnsOnce()
        {
            var cache = this.Create(new FakeDownloader());
            var invalid = new AssetRef(this.asset.Url, "bad-hash", 2, 2);
            LogAssert.Expect(LogType.Warning, "Invalid asset SHA-256 hash: 'bad-hash'.");
            var entry = cache.Get(invalid);
            Assert.AreEqual(AssetCacheState.Failed, entry.State);
            Assert.AreSame(this.placeholder, entry.Texture);
            Assert.AreEqual(AssetCacheState.Failed, cache.Get(invalid).State);
            LogAssert.NoUnexpectedReceived();
        }

        // A [UnityTest] only for the real-time wait across the failure backoff; every cache
        // step is still driven by PumpFrame, never by the editor tick.
        [UnityTest]
        public IEnumerator FailedEntryRetriesAfterCooldownOnSameEntry()
        {
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() => UniTask.FromException<byte[]>(new IOException("offline")));
            var pending = new UniTaskCompletionSource<byte[]>();
            downloader.Responses.Enqueue(() => pending.Task);
            var cache = new Cache(downloader, this.placeholder, this.root, 1, TimeSpan.Zero,
                TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100));
            var entry = cache.Get(this.asset);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Failed, entry.State);
            Assert.AreSame(entry, cache.Get(this.asset));
            Assert.AreEqual(1, downloader.Calls);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreSame(entry, cache.Get(this.asset));
            Assert.AreSame(entry, cache.Get(this.asset));
            PumpFrame();
            Assert.AreEqual(AssetCacheState.Loading, entry.State);
            Assert.AreEqual(2, downloader.Calls);
            pending.TrySetResult(this.image);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Ready, entry.State);
            UnityEngine.Object.DestroyImmediate(entry.Texture);
        }

        [Test]
        public void UndecodableImageFailsWithoutUnexpectedLog()
        {
            var bytes = new byte[] { 1, 2, 3, 4 };
            using var sha = SHA256.Create();
            var hash = new StringBuilder();
            foreach (var b in sha.ComputeHash(bytes)) hash.Append(b.ToString("x2"));
            var invalidImage = new AssetRef(this.asset.Url, hash.ToString(), 2, 2);
            var downloader = new FakeDownloader();
            downloader.Responses.Enqueue(() => UniTask.FromResult(bytes));
            var entry = this.Create(downloader, 1).Get(invalidImage);
            PumpUntilSettled(entry);
            Assert.AreEqual(AssetCacheState.Failed, entry.State);
            Assert.AreSame(this.placeholder, entry.Texture);
            LogAssert.NoUnexpectedReceived();
        }

        private Cache Create(FakeDownloader downloader, int attempts = 3)
            => new Cache(downloader, this.placeholder, this.root, attempts, TimeSpan.Zero);

        private static void PumpUntilSettled(AssetCacheEntry entry)
        {
            for (var i = 0; i < MaxPumpedFrames && entry.State != AssetCacheState.Ready && entry.State != AssetCacheState.Failed; i++)
                PumpFrame();
            Assert.That(entry.State, Is.EqualTo(AssetCacheState.Ready).Or.EqualTo(AssetCacheState.Failed), "Cache did not complete");
        }

        /// <summary>
        /// Runs UniTask's Update-timing yield queue and runner once, as one player-loop Update
        /// would. They are looked up in the current player loop, where UniTask injected them
        /// (public <see cref="PlayerLoop"/> API, no reflection), so a missing injection fails
        /// here by name rather than as a timeout.
        /// </summary>
        private static void PumpFrame()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var yieldRan = RunSystem(loop, typeof(UniTaskLoopRunners.UniTaskLoopRunnerYieldUpdate));
            var runnerRan = RunSystem(loop, typeof(UniTaskLoopRunners.UniTaskLoopRunnerUpdate));
            Assert.IsTrue(yieldRan && runnerRan,
                "UniTask's Update runners are not in the current player loop (yield queue found: " +
                $"{yieldRan}, runner found: {runnerRan}); nothing can complete UniTask.Yield().");
        }

        private static bool RunSystem(PlayerLoopSystem system, Type type)
        {
            if (system.type == type && system.updateDelegate != null)
            {
                system.updateDelegate();
                return true;
            }
            if (system.subSystemList == null) return false;
            foreach (var child in system.subSystemList)
                if (RunSystem(child, type)) return true;
            return false;
        }

        private sealed class FakeDownloader : IAssetDownloader
        {
            public readonly Queue<Func<UniTask<byte[]>>> Responses = new Queue<Func<UniTask<byte[]>>>();
            public int Calls { get; private set; }

            public UniTask<byte[]> DownloadAsync(string url, CancellationToken cancellationToken)
            {
                this.Calls++;
                return this.Responses.Dequeue()();
            }
        }
    }
}
