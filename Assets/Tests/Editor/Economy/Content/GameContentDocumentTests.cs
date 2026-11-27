namespace Tests.Editor.Economy.Content
{
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Content;
    using Scripts.Gameplay.Economy;
    using UnityEngine;
    using UnityEngine.TestTools;

    public sealed class GameContentDocumentTests
    {
        private const string Json = "{\"catalog_version\":1,\"economy\":{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"en\"}}";

        [Test]
        public async Task OneFetchServesBothConsumers()
        {
            var fetcher = new FakeFetcher();
            var service = new GameContentService(fetcher);
            var source = new GameServerCatalogSource("http://localhost", null, service);
            var loading = service.EnsureLoadedAsync("http://localhost", CancellationToken.None);
            var economy = source.FetchAsync("", CancellationToken.None);
            Assert.That(fetcher.Count, Is.EqualTo(1));
            fetcher.Pending.TrySetResult(new GameContentService.Document(Json, "h1"));
            Assert.That(await loading, Is.True);
            Assert.That((await economy).Hash, Is.EqualTo("h1"));
            Assert.That(fetcher.Count, Is.EqualTo(1));
            source.RequestRefresh();
            var refresh = source.FetchAsync("h1", CancellationToken.None);
            Assert.That(fetcher.Count, Is.EqualTo(2));
            Assert.That(fetcher.LastHash, Is.EqualTo("h1"));
            fetcher.Pending.TrySetResult(null);
            Assert.That(await refresh, Is.Null);
        }

        [Test]
        public void VendorPoints_ParseValidEntriesAndSkipMalformed()
        {
            LogAssert.Expect(LogType.Warning, "[Content] skipping malformed vendor_points[1]");
            const string json = "{\"unknown\":true,\"vendor_points\":[{\"map_id\":\"map\",\"id\":\"p\",\"vendor_id\":\"v\",\"position\":{\"x\":1,\"y\":2,\"z\":3},\"interaction_radius\":4,\"extra\":true},{\"id\":\"bad\"}]}";
            Assert.That(GameContentCatalog.TryParse(json, "h", out var catalog, out var error), Is.True, error);
            Assert.That(catalog.VendorPoints.Count, Is.EqualTo(1));
            var point = catalog.VendorPoints[0];
            Assert.That(point.MapId, Is.EqualTo("map"));
            Assert.That(point.Point.Id, Is.EqualTo("p"));
            Assert.That(point.Point.VendorId, Is.EqualTo("v"));
            Assert.That(point.Point.X, Is.EqualTo(1));
            Assert.That(point.Point.Y, Is.EqualTo(2));
            Assert.That(point.Point.Z, Is.EqualTo(3));
            Assert.That(point.InteractionRadius, Is.EqualTo(4));
        }

        private sealed class FakeFetcher : GameContentService.IFetcher
        {
            public int Count;
            public string LastHash;
            public UniTaskCompletionSource<GameContentService.Document> Pending;
            public UniTask<GameContentService.Document> FetchAsync(string origin, string ifHash, CancellationToken ct)
            {
                Count++; LastHash = ifHash;
                Pending = new UniTaskCompletionSource<GameContentService.Document>();
                return Pending.Task;
            }
        }
    }
}
