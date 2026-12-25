namespace Tests.Editor.Economy.Hud
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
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
            using var viewModel = new CurrencyHudViewModel(resources, new TestLocale(), new NoIcons());
            using var view = new CurrencyHudView(host);
            view.Bind(viewModel);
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

        [Test]
        public async Task ViewModelRowsFollowCatalogOrderWithLocalizedNames()
        {
            var source = new Source { Next = Catalog(Currency("first"), Currency("hidden", visible: false),
                Currency("old", deprecated: true), Currency("second")) };
            using var resources = new ResourceService(source, new Wallet(), new Channel());
            await resources.RefreshCatalogAsync(CancellationToken.None);
            using var viewModel = new CurrencyHudViewModel(resources, new TestLocale(), new NoIcons());

            Assert.That(viewModel.Rows.Select(r => r.Id), Is.EqualTo(new[] { "first", "second" }));
            Assert.That(viewModel.Rows.Select(r => r.Name), Is.EqualTo(new[] { "vi-first", "vi-second" }));
            Assert.That(viewModel.Rows.All(r => r.Balance == 0 && r.Icon == null), Is.True);
        }

        [Test]
        public async Task PushUpdatesBalancesInPlaceAndANewCatalogReplacesTheRows()
        {
            var channel = new Channel();
            var source = new Source { Next = Catalog(Currency("first"), Currency("second")) };
            using var resources = new ResourceService(source, new Wallet(), channel);
            await resources.RefreshCatalogAsync(CancellationToken.None);
            using var viewModel = new CurrencyHudViewModel(resources, new TestLocale(), new NoIcons());
            var first = viewModel.Rows[0];
            var second = viewModel.Rows[1];
            var listChanges = 0;
            viewModel.Rows.Changed += _ => listChanges++;
            var balanceChanges = new List<string>();
            second.propertyChanged += (_, args) => balanceChanges.Add(args.propertyName);

            var push = new ResourcesChanged { OperationId = "purchase" };
            push.Balances.Add(new Balance { ResourceId = "second", Amount = 73 });
            channel.Push(push);
            Assert.That(second.Balance, Is.EqualTo(0), "a push waits for the main-thread pump");
            resources.Pump();

            Assert.That(second.Balance, Is.EqualTo(73));
            Assert.That(viewModel.Rows[0], Is.SameAs(first));
            Assert.That(viewModel.Rows[1], Is.SameAs(second));
            Assert.That(listChanges, Is.Zero, "a balance change is not a list change");
            Assert.That(balanceChanges, Is.EqualTo(new[] { nameof(CurrencyRowViewModel.Balance) }));

            source.Next = Catalog(Currency("replacement"));
            await resources.RefreshCatalogAsync(CancellationToken.None);
            resources.Pump();

            Assert.That(viewModel.Rows.Select(r => r.Id), Is.EqualTo(new[] { "replacement" }));
            Assert.That(listChanges, Is.EqualTo(1), "a new catalog replaces the rows in one change");
        }

        [Test]
        public async Task DisposeUnsubscribesAndClearsTheRowsAndIsIdempotent()
        {
            var channel = new Channel();
            var source = new Source { Next = Catalog(Currency("first")) };
            using var resources = new ResourceService(source, new Wallet(), channel);
            await resources.RefreshCatalogAsync(CancellationToken.None);
            var viewModel = new CurrencyHudViewModel(resources, new TestLocale(), new NoIcons());
            Assert.That(viewModel.Rows.Count, Is.EqualTo(1));

            viewModel.Dispose();
            viewModel.Dispose();
            Assert.That(viewModel.Rows, Is.Empty);

            source.Next = Catalog(Currency("replacement"));
            await resources.RefreshCatalogAsync(CancellationToken.None);
            resources.Pump();
            Assert.That(viewModel.Rows, Is.Empty, "a disposed ViewModel no longer follows the resources");
        }

        [Test]
        public async Task UnbindRemovesTheRowsAndDisposeRemovesTheContainerFromTheHost()
        {
            var source = new Source { Next = Catalog(Currency("first"), Currency("second")) };
            using var resources = new ResourceService(source, new Wallet(), new Channel());
            await resources.RefreshCatalogAsync(CancellationToken.None);
            var host = new VisualElement();
            using var viewModel = new CurrencyHudViewModel(resources, new TestLocale(), new NoIcons());
            var view = new CurrencyHudView(host);
            view.Bind(viewModel);
            var root = host.Q<VisualElement>("currency-hud");
            Assert.That(root.childCount, Is.EqualTo(2));
            Assert.That(view.Bindings.LiveCount, Is.GreaterThan(0));

            view.Unbind();
            Assert.That(root.childCount, Is.Zero);
            Assert.That(host.Q<VisualElement>("currency-hud"), Is.SameAs(root), "unbinding keeps the container hosted");

            view.Bind(viewModel);
            Assert.That(root.childCount, Is.EqualTo(2), "binding again builds the rows again");

            view.Dispose();
            Assert.That(root.childCount, Is.Zero);
            Assert.That(host.Q<VisualElement>("currency-hud"), Is.Null);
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
            var source = new Source { Next = Catalog(Currency("token", icon: asset)) };
            using var resources = new ResourceService(source, new Wallet(), new Channel());
            resources.RefreshCatalogAsync(CancellationToken.None).GetAwaiter().GetResult();
            var host = new VisualElement();
            using var viewModel = new CurrencyHudViewModel(resources, new TestLocale(), cache);
            using var view = new CurrencyHudView(host);
            view.Bind(viewModel);
            var entry = viewModel.Rows.Single().Icon;
            var image = host.Q<Image>("icon");
            Assert.That(image.image, Is.SameAs(placeholder));
            downloader.Result.TrySetResult(bytes);
            for (var i = 0; i < 120 && entry.State != AssetCacheState.Ready && entry.State != AssetCacheState.Failed; i++) yield return null;
            Assert.That(entry.State, Is.EqualTo(AssetCacheState.Ready));
            Assert.That(image.image, Is.SameAs(entry.Texture));
            Assert.That(image.image, Is.Not.SameAs(placeholder));
            view.Unbind();
            UnityEngine.Object.DestroyImmediate(entry.Texture);
            UnityEngine.Object.DestroyImmediate(placeholder);
            if (Directory.Exists(rootPath)) Directory.Delete(rootPath, true);
        }

        private static CurrencyDefinition Currency(string id, bool visible = true, bool deprecated = false, AssetRef icon = null) =>
            new CurrencyDefinition(id, new LocalizedText(new Dictionary<string, string> { { "en", id }, { "vi", "vi-" + id } }),
                CurrencyHolder.Character, CurrencyKind.Soft, icon: icon, hudVisible: visible, deprecated: deprecated);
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
