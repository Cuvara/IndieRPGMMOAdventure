namespace Tests.Editor.Economy.Purchase
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using global::Nakama;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Scripts.Nakama;
    using Scripts.Nakama.Economy;
    using Scripts.Nakama.Economy.Purchase.Store;
    using Shared.GameLogic.Gameplay;

    public sealed class PurchaseServiceTests
    {
        [Test]
        public async Task DummyPurchase_ValidatesCatalogProductOnce_AppliesThenRefreshesWallet()
        {
            var http = new FakeNakamaHttp().ThenAccount(Account(120));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session);
            var iap = new CountingDummyIap();
            var service = new PurchaseService(session, iap, resources);

            var result = await service.BuyAsync("pearls_pack");
            var receipt = Receipt(http.LastRoutedRpcBody);
            Assert.That(service.ActiveStore, Is.EqualTo("fake"));
            Assert.That(result.Success, Is.True);
            Assert.That(result.BalancesRefreshed, Is.True);
            Assert.That(result.ProductId, Is.EqualTo("com.test.pearls"));
            Assert.That((string)receipt["product_id"], Is.EqualTo(result.ProductId));
            Assert.That((string)receipt["transaction_id"], Is.EqualTo(result.TransactionId));
            Assert.That((string)Request(http.LastRoutedRpcBody)["store"], Is.EqualTo("fake"));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(1));
            Assert.That(http.AccountCalls, Is.EqualTo(1));
            Assert.That(iap.Purchases, Is.EqualTo(1));
            Assert.That(resources.AppliedBalance, Is.EqualTo(100));
            Assert.That(resources.GetBalance("pearls"), Is.EqualTo(120));
            Assert.That(resources.Operations, Is.EqualTo(new[] { "apply", "refresh" }));

            var again = await service.RetryAsync(result.TransactionId);
            Assert.That(again, Is.SameAs(result));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(1), "an accepted transaction is never submitted again");
            Assert.That(http.AccountCalls, Is.EqualTo(1));
            Assert.That(iap.Purchases, Is.EqualTo(1));
        }

        [Test]
        public async Task InFlightDuplicate_IsCoalesced_AndCancellingOneWaiterDoesNotCancelValidation()
        {
            var answer = new TaskCompletionSource<string>();
            var http = new FakeNakamaHttp().ThenRpc("purchase_validate", () => answer.Task).ThenAccount(Account(100));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var service = new PurchaseService(session, new DummyIapServices(), new Resources(session));
            using var cancellation = new CancellationTokenSource();
            var first = service.BuyAsync("pearls_pack", cancellation.Token).AsTask();
            var second = service.BuyAsync("pearls_pack").AsTask();
            var transaction = (string)Receipt(http.LastRoutedRpcBody)["transaction_id"];
            var third = service.RetryAsync(transaction).AsTask();
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(1));
            cancellation.Cancel();
            Assert.CatchAsync<OperationCanceledException>(async () => await first);
            answer.SetResult(Success(http));
            Assert.That((await second).Success, Is.True);
            Assert.That(await third, Is.SameAs(await second));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task Timeout_BuyingAgainReusesExactReceipt_AndReplayIsSuccess()
        {
            var http = new FakeNakamaHttp().ThenAccount(Account(125));
            http.ThenRpc("purchase_validate", () => Task.FromException<string>(new TimeoutException()));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http, true)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session);
            var iap = new CountingDummyIap();
            var service = new PurchaseService(session, iap, resources);
            var failed = await service.BuyAsync("pearls_pack");
            Assert.That(failed.Status, Is.EqualTo(PurchaseStatus.TransportError));
            var succeeded = await service.BuyAsync("pearls_pack");
            Assert.That(succeeded.Success, Is.True);
            Assert.That(succeeded.Replayed, Is.True);
            Assert.That(succeeded.TransactionId, Is.EqualTo(failed.TransactionId));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(2));
            Assert.That(http.RoutedRpcBodies[1], Is.EqualTo(http.RoutedRpcBodies[0]));
            Assert.That(resources.GetBalance("pearls"), Is.EqualTo(125));
            Assert.That(resources.Operations, Is.EqualTo(new[] { "apply", "refresh" }));
            Assert.That(iap.Purchases, Is.EqualTo(1), "retry validates the retained receipt without buying again");
        }

        [TestCase("fake_purchases_disabled", 9, PurchaseStatus.FakePurchasesDisabled)]
        [TestCase("unknown_product: com.test.pearls", 5, PurchaseStatus.UnknownProduct)]
        [TestCase("purchase_owned_by_other_user", 7, PurchaseStatus.PurchaseOwnedByOtherUser)]
        public async Task DefinitiveRefusal_BuyingAgainStartsNewTransaction(string reason, int code, PurchaseStatus status)
        {
            var http = new FakeNakamaHttp().ThenAccount(Account(100));
            http.ThenRpc("purchase_validate", () => Task.FromException<string>(new ApiResponseException(400, reason, code)));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session);
            var iap = new CountingDummyIap();
            var service = new PurchaseService(session, iap, resources);
            var refused = await service.BuyAsync("pearls_pack");
            Assert.That(refused.Status, Is.EqualTo(status));
            Assert.That(resources.Operations, Is.Empty);
            var next = await service.BuyAsync("pearls_pack");
            Assert.That(next.Success, Is.True);
            Assert.That(next.TransactionId, Is.Not.EqualTo(refused.TransactionId));
            Assert.That(http.RoutedRpcBodies[1], Is.Not.EqualTo(http.RoutedRpcBodies[0]));
            Assert.That(iap.Purchases, Is.EqualTo(2));
        }

        [TestCase("invalid_receipt", 3, PurchaseStatus.InvalidReceipt)]
        [TestCase("cap_exceeded: pearls", 9, PurchaseStatus.CapExceeded)]
        [TestCase("rate limited", 8, PurchaseStatus.RateLimited)]
        [TestCase("store_unavailable", 9, PurchaseStatus.StoreUnavailable)]
        [TestCase("unrecognized_refusal", 13, PurchaseStatus.Refused)]
        public async Task RetryableOrUnknownRefusal_BuyingAgainRetainsReceipt(string reason, int code, PurchaseStatus status)
        {
            var http = new FakeNakamaHttp().ThenAccount(Account(100));
            http.ThenRpc("purchase_validate", () => Task.FromException<string>(new ApiResponseException(400, reason, code)));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session);
            var iap = new CountingDummyIap();
            var service = new PurchaseService(session, iap, resources);
            var refused = await service.BuyAsync("pearls_pack");
            Assert.That(refused.Status, Is.EqualTo(status));
            Assert.That(resources.Operations, Is.Empty);
            var retried = await service.BuyAsync("pearls_pack");
            Assert.That(retried.Success, Is.True);
            Assert.That(retried.TransactionId, Is.EqualTo(refused.TransactionId));
            Assert.That(http.RoutedRpcBodies[1], Is.EqualTo(http.RoutedRpcBodies[0]));
            Assert.That(iap.Purchases, Is.EqualTo(1));
        }

        [Test]
        public async Task SeparateCompletedPurchases_HaveFreshTransactionIds()
        {
            var http = new FakeNakamaHttp().ThenAccount(Account(100)).ThenAccount(Account(200));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http)));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var service = new PurchaseService(session, new DummyIapServices(), new Resources(session));
            var first = await service.BuyAsync("pearls_pack");
            var second = await service.BuyAsync("pearls_pack");
            Assert.That(first.Success && second.Success, Is.True);
            Assert.That(first.TransactionId, Is.Not.EqualTo(second.TransactionId));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(2));
        }

        [Test]
        public async Task FailedWalletRefresh_RetainsSuccess_AndRetryOnlyRefreshes()
        {
            var http = new FakeNakamaHttp().ThenAccount(Account(130));
            http.ThenRpc("purchase_validate", () => Task.FromResult(Success(http)));
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session) { FailRefresh = true };
            var service = new PurchaseService(session, new DummyIapServices(), resources);
            var accepted = await service.BuyAsync("pearls_pack");
            Assert.That(accepted.Success, Is.True);
            Assert.That(accepted.BalancesRefreshed, Is.False);
            Assert.That(resources.GetBalance("pearls"), Is.EqualTo(100));
            resources.FailRefresh = false;
            var refreshed = await service.RetryAsync(accepted.TransactionId);
            Assert.That(refreshed.BalancesRefreshed, Is.True);
            Assert.That(resources.GetBalance("pearls"), Is.EqualTo(130));
            Assert.That(http.RoutedRpcCalls, Is.EqualTo(1));
            Assert.That(resources.Operations, Is.EqualTo(new[] { "apply", "refresh", "refresh" }));
        }

        [Test]
        public async Task SessionChangesDuringValidation_DoNotApplyBalances()
        {
            var answer = new TaskCompletionSource<string>();
            var http = new FakeNakamaHttp().ThenRpc("purchase_validate", () => answer.Task);
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session);
            var service = new PurchaseService(session, new DummyIapServices(), resources);
            var purchase = service.BuyAsync("pearls_pack").AsTask();
            session.SignOut();
            answer.SetResult(Success(http));
            Assert.That((await purchase).Status, Is.EqualTo(PurchaseStatus.SessionChanged));
            Assert.That(resources.Operations, Is.Empty);
        }

        [Test]
        public async Task MalformedResponse_IsRejectedWithoutApplyingBalances()
        {
            var http = new FakeNakamaHttp().ThenRpcPayload("purchase_validate", "{\"success\":true}");
            using var session = http.NewService();
            await session.AuthenticateDeviceAsync();
            var resources = new Resources(session);
            var service = new PurchaseService(session, new DummyIapServices(), resources);
            Assert.That((await service.BuyAsync("pearls_pack")).Status, Is.EqualTo(PurchaseStatus.InvalidResponse));
            Assert.That(resources.Operations, Is.Empty);
        }

        [Test]
        public async Task LocalGuards_SendNoRpc()
        {
            var http = new FakeNakamaHttp();
            using var session = http.NewService();
            var service = new PurchaseService(session, new DummyIapServices(), new Resources(session));
            Assert.That((await service.BuyAsync("pearls_pack")).Status, Is.EqualTo(PurchaseStatus.AuthenticationRequired));
            await session.AuthenticateDeviceAsync();
            Assert.That((await service.BuyAsync("missing")).Status, Is.EqualTo(PurchaseStatus.UnknownBundle));
            Assert.That((await service.BuyAsync("native_only")).Status, Is.EqualTo(PurchaseStatus.UnknownProduct));
            Assert.That((await service.RetryAsync("missing")).Status, Is.EqualTo(PurchaseStatus.UnknownTransaction));
            Assert.That(http.RoutedRpcCalls, Is.Zero);
        }

        private static string Account(long pearls) => new JObject
        {
            ["wallet"] = new JObject { ["pearls"] = pearls }.ToString(Formatting.None),
        }.ToString(Formatting.None);

        private static JObject Request(string body)
        {
            var token = JToken.Parse(body);
            return token is JObject root ? root : JObject.Parse((string)token);
        }

        private static JObject Receipt(string body) => JObject.Parse((string)Request(body)["receipt"]);

        private static string Success(FakeNakamaHttp http, bool replayed = false)
        {
            var payload = new JObject
            {
                ["success"] = true, ["replayed"] = replayed, ["store"] = "fake",
                ["transaction_id"] = (string)Receipt(http.LastRoutedRpcBody)["transaction_id"],
                ["bundle_id"] = "pearls_pack", ["balances"] = new JObject { ["pearls"] = 100 },
            };
            return new JObject { ["payload"] = payload.ToString(Formatting.None) }.ToString(Formatting.None);
        }

        private sealed class CountingDummyIap : DummyIapServices, IIapServices
        {
            public int Purchases;
            public new void BuyProductID(string productId, Action<string, int> onComplete = null, Action<string> onFailed = null)
            {
                this.Purchases++;
                base.BuyProductID(productId, onComplete, onFailed);
            }
        }

        private sealed class Resources : IResourceService
        {
            private readonly NakamaWalletSource wallet;
            private readonly Dictionary<string, long> balances = new Dictionary<string, long>();
            public readonly List<string> Operations = new List<string>();
            public bool FailRefresh;
            public long AppliedBalance;

            public Resources(NakamaSessionService session)
            {
                this.wallet = new NakamaWalletSource(session);
                const string json = "{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"en\",\"bundles\":[{\"id\":\"pearls_pack\",\"name\":{\"en\":\"Pearls\"},\"products\":{\"fake\":\"com.test.pearls\",\"apple\":\"ios.pearls\"},\"give\":[{\"resource_id\":\"pearls\",\"delta\":100}]},{\"id\":\"native_only\",\"name\":{\"en\":\"Native\"},\"products\":{\"apple\":\"ios.native\"},\"give\":[{\"resource_id\":\"pearls\",\"delta\":100}]}]}";
                if (!EconomyCatalogParser.TryParse(json, 1, "h1", out var catalog, out var error))
                    throw new InvalidOperationException(error);
                this.Catalog = catalog;
            }

            public EconomyCatalogView Catalog { get; }
            public long GetBalance(string resourceId) => this.balances.TryGetValue(resourceId, out var amount) ? amount : 0;
            public IReadOnlyList<ItemStack> BagRows => Array.Empty<ItemStack>();
            public event Action Changed { add { } remove { } }
            public UniTask RefreshCatalogAsync(CancellationToken ct) => UniTask.CompletedTask;
            public async UniTask RefreshAccountBalancesAsync(CancellationToken ct)
            {
                this.Operations.Add("refresh");
                if (this.FailRefresh) throw new TimeoutException();
                var next = await this.wallet.ReadAsync(ct);
                this.balances.Clear();
                foreach (var pair in next) this.balances.Add(pair.Key, pair.Value);
            }
            public void ApplyAccountBalances(IReadOnlyDictionary<string, long> next)
            {
                this.Operations.Add("apply");
                this.AppliedBalance = next["pearls"];
                foreach (var pair in next) this.balances[pair.Key] = pair.Value;
            }
            public void Pump() { }
        }
    }
}
