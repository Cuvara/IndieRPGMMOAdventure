namespace Tests.Editor.Economy.Hud
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Economy.AssetCache;
    using Scripts.Gameplay.Inventory;
    using Scripts.UI.Hud.Currency;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;
    using Cache = Scripts.Gameplay.Economy.AssetCache.AssetCache;

    public sealed class CurrencyHudTests
    {
        [Test]
        public async Task VisibleCurrenciesFollowCatalogOrderAndPushUpdatesBalance()
        {
            var channel = new Channel();
            var source = new Source { Next = Catalog(Currency("first"), Currency("hidden", visible: false),
                Currency("old", deprecated: true), Currency("second")) };
            using var resources = new ResourceService(source, new Wallet(), channel);
            await resources.RefreshCatalogAsync(CancellationToken.None);
            var host = new VisualElement();
            using var view = new CurrencyHudView(host);
            using var presenter = new CurrencyHudPresenter(resources, new TestLocale(), new NoIcons(), view);
            var root = host.Q<VisualElement>("currency-hud");
            Assert.That(root.childCount, Is.EqualTo(2));
            Assert.That(root[0].name, Is.EqualTo("currency-first"));
            Assert.That(root[1].name, Is.EqualTo("currency-second"));
            Assert.That(root[0].Q<Label>("name").text, Is.EqualTo("vi-first"));
            var push = new ResourcesChanged { OperationId = "purchase" };
            push.Balances.Add(new Balance { ResourceId = "second", Amount = 73 });
            channel.Push(push);
            Assert.That(root[1].Q<Label>("balance").text, Is.EqualTo("0"));
            resources.Pump();
            Assert.That(root[1].Q<Label>("balance").text, Is.EqualTo("73"));
            source.Next = Catalog(Currency("replacement"));
            await resources.RefreshCatalogAsync(CancellationToken.None);
            resources.Pump();
            Assert.That(root.childCount, Is.EqualTo(1));
            Assert.That(root[0].name, Is.EqualTo("currency-replacement"));
        }

        [UnityTest]
        public IEnumerator IconStartsWithPlaceholderAndUpdatesOnCacheCompletion()
        {
            var rootPath = Path.Combine(Path.GetTempPath(), "hud-cache-" + Guid.NewGuid().ToString("N"));
            var placeholder = new Texture2D(2, 2);
            var original = new Texture2D(2, 2);
            var bytes = original.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(original);
            using var sha = SHA256.Create();
            var hash = new StringBuilder();
            foreach (var b in sha.ComputeHash(bytes)) hash.Append(b.ToString("x2"));
            var asset = new AssetRef("https://example.test/icon.png", hash.ToString(), 2, 2);
            var downloader = new Downloader();
            var cache = new Cache(downloader, placeholder, rootPath, 1, TimeSpan.Zero);
            var host = new VisualElement();
            using var view = new CurrencyHudView(host);
            var entry = cache.Get(asset);
            view.AddCurrency("token", "Token", 0, entry);
            var image = host.Q<Image>("icon");
            Assert.That(image.image, Is.SameAs(placeholder));
            downloader.Result.TrySetResult(bytes);
            for (var i = 0; i < 120 && entry.State != AssetCacheState.Ready && entry.State != AssetCacheState.Failed; i++) yield return null;
            Assert.That(entry.State, Is.EqualTo(AssetCacheState.Ready));
            Assert.That(image.image, Is.SameAs(entry.Texture));
            Assert.That(image.image, Is.Not.SameAs(placeholder));
            view.Clear();
            UnityEngine.Object.DestroyImmediate(entry.Texture);
            UnityEngine.Object.DestroyImmediate(placeholder);
            if (Directory.Exists(rootPath)) Directory.Delete(rootPath, true);
        }

        private static CurrencyDefinition Currency(string id, bool visible = true, bool deprecated = false) =>
            new CurrencyDefinition(id, new LocalizedText(new Dictionary<string, string> { { "en", id }, { "vi", "vi-" + id } }),
                CurrencyHolder.Character, CurrencyKind.Soft, hudVisible: visible, deprecated: deprecated);
        private static EconomyCatalogView Catalog(params CurrencyDefinition[] currencies) =>
            new EconomyCatalogView(new EconomyCatalog(EconomyCatalog.SchemaV1, "en", currencies), 1, Guid.NewGuid().ToString());

        private sealed class TestLocale : ILocaleProvider { public string Locale => "vi-vn"; }
        private sealed class NoIcons : IAssetCache
        {
            public AssetCacheEntry Get(AssetRef asset) => throw new InvalidOperationException("Unexpected icon");
        }
        private sealed class Downloader : IAssetDownloader
        {
            public readonly UniTaskCompletionSource<byte[]> Result = new UniTaskCompletionSource<byte[]>();
            public UniTask<byte[]> DownloadAsync(string url, CancellationToken cancellationToken) => this.Result.Task;
        }
        private sealed class Source : ICatalogSource
        {
            public EconomyCatalogView Next;
            public UniTask<EconomyCatalogView> FetchAsync(string ifHash, CancellationToken ct) => UniTask.FromResult(this.Next);
        }
        private sealed class Wallet : IAccountWalletSource
        {
            public UniTask<IReadOnlyDictionary<string, long>> ReadAsync(CancellationToken ct) =>
                UniTask.FromResult<IReadOnlyDictionary<string, long>>(new Dictionary<string, long>());
        }
        private sealed class Channel : IGameplayCommandChannel
        {
            public event Action<uint, byte[]> PushReceived;
            public UniTask<GameplayCommandResult> SendAsync(uint opcode, byte[] payload, CancellationToken cancellationToken) =>
                throw new InvalidOperationException("HUD must not send commands");
            public void Push(ResourcesChanged value) => this.PushReceived?.Invoke(GameplayOpcodes.ResourcesChanged, value.ToByteArray());
        }
    }
}

