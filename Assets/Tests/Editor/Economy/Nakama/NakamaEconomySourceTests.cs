namespace Tests.Editor.Economy.Nakama
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Nakama;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Scripts.Nakama.Economy;

    public sealed class NakamaEconomySourceTests
    {
        [Test]
        public async Task CatalogFetch_UsesHashAndPreservesCatalogValues()
        {
            var http = new FakeNakamaHttp().ThenRpcPayload("catalog_get", "{\"published\":true,\"version\":7,\"hash\":\"next\",\"catalog\":{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"en\",\"currencies\":[{\"id\":\"pearl\",\"name\":{\"en\":\"Pearl\"},\"holder\":\"account\",\"kind\":\"soft\",\"cap\":9007199254740993}]}}");
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var catalog = await new NakamaCatalogSource(session).FetchAsync("old", CancellationToken.None);
            Assert.That(catalog.Version, Is.EqualTo(7));
            Assert.That(catalog.Hash, Is.EqualTo("next"));
            Assert.That(catalog.Currencies[0].Cap, Is.EqualTo(9007199254740993L));
            Assert.That(http.LastRoutedRpcBody, Does.Contain("old"));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task CatalogFetch_NotModifiedAndUnpublishedHaveDistinctResults()
        {
            var http = new FakeNakamaHttp().ThenRpcPayload("catalog_get", "{\"published\":true,\"not_modified\":true}")
                .ThenRpcPayload("catalog_get", "{\"published\":false,\"version\":0}");
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var source = new NakamaCatalogSource(session);
            Assert.That(await source.FetchAsync("old", CancellationToken.None), Is.Null);
            Assert.That(await source.FetchAsync("old", CancellationToken.None), Is.SameAs(EconomyCatalogView.Empty));
        }

        [Test]
        public async Task CatalogFetch_ReportsRefusalReasonPrefix()
        {
            var http = new FakeNakamaHttp().ThenRpc("catalog_get", () => Task.FromException<string>(new ApiResponseException(400, "unknown_catalog_version: 4", 5)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var exception = Assert.ThrowsAsync<EconomyRpcException>(async () => await new NakamaCatalogSource(session).FetchAsync("", CancellationToken.None));
            Assert.That(exception.Reason, Is.EqualTo("unknown_catalog_version"));
        }

        [Test]
        public async Task WalletRead_PreservesInt64AndExcludesOtherGames()
        {
            var http = new FakeNakamaHttp().ThenAccount("{\"wallet\":\"{\\\"pearls\\\":9007199254740993,\\\"other.pearls\\\":4}\"}");
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var balances = await new NakamaWalletSource(session).ReadAsync(CancellationToken.None);
            Assert.That(balances["pearls"], Is.EqualTo(9007199254740993L));
            Assert.That(balances.ContainsKey("other.pearls"), Is.False);
            Assert.That(http.AccountCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task WalletRead_RejectsFractionalBalance()
        {
            var http = new FakeNakamaHttp().ThenAccount("{\"wallet\":\"{\\\"pearls\\\":1.5}\"}");
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            Assert.ThrowsAsync<FormatException>(async () => await new NakamaWalletSource(session).ReadAsync(CancellationToken.None));
        }
    }
}
