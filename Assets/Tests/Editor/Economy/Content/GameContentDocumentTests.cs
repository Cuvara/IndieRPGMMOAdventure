namespace Tests.Editor.Economy.Content
{
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI;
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
            Assert.That((await source.FetchAsync("older", CancellationToken.None)).Hash, Is.EqualTo("h1"));
            Assert.That(fetcher.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task SessionRefresh_WithCurrentHash_RequestsOnceAndReturnsNullOn304()
        {
            var fetcher = new FakeFetcher();
            var service = new GameContentService(fetcher);
            var source = new GameServerCatalogSource("http://localhost", null, service);
            var initial = source.FetchAsync("", CancellationToken.None);
            fetcher.Pending.TrySetResult(new GameContentService.Document(Json, "h1"));
            Assert.That((await initial).Hash, Is.EqualTo("h1"));

            var refresh = source.FetchAsync("h1", CancellationToken.None);
            var concurrent = source.FetchAsync("h1", CancellationToken.None);
            Assert.That(fetcher.Count, Is.EqualTo(2));
            Assert.That(fetcher.LastHash, Is.EqualTo("h1"));
            fetcher.Pending.TrySetResult(null);
            Assert.That(await refresh, Is.Null);
            Assert.That(await concurrent, Is.Null);
        }

        [Test]
        public void VendorPoints_AreCachedUntilMapOrCatalogChanges()
        {
            const string json = "{\"vendor_points\":[{\"map_id\":\"a\",\"id\":\"p\",\"vendor_id\":\"v\",\"position\":{\"x\":0,\"y\":0,\"z\":0},\"interaction_radius\":2}]}";
            Assert.That(GameContentCatalog.TryParse(json, "h1", out var first, out var error), Is.True, error);
            var content = new GameContentService();
            content.Adopt(first);
            var map = "a";
            var source = new ConfiguredVendorPointSource(null, () => map, content);
            var points = source.Points;
            Assert.That(points.Count, Is.EqualTo(1));
            Assert.That(source.Points, Is.SameAs(points));
            map = "b";
            Assert.That(source.Points, Is.Empty);
            Assert.That(source.Points, Is.SameAs(System.Array.Empty<Shared.GameLogic.Content.VendorPoint>()));
            map = "a";
            Assert.That(source.Points, Is.Not.SameAs(points));
            points = source.Points;
            Assert.That(GameContentCatalog.TryParse(json, "h2", out var second, out error), Is.True, error);
            content.Adopt(second);
            Assert.That(source.Points, Is.Not.SameAs(points));
            Assert.That(source.Points.Count, Is.EqualTo(1));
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
