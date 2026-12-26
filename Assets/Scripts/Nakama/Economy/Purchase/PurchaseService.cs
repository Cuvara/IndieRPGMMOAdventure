namespace Scripts.Nakama.Economy
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using global::Nakama;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using Scripts.Gameplay.Economy;
    using Scripts.Nakama.Economy.Purchase.Store;

    /// <summary>
    /// Retains transactions for this service's lifetime. An uncertain validation is resumed with its original
    /// receipt, including when BuyAsync is called again for the same bundle. No receipt is logged.
    /// IIapServices exposes no native receipt: only DummyIapServices can currently supply a validated purchase.
    /// </summary>
    public sealed class PurchaseService : IPurchaseService
    {
        private readonly NakamaSessionService nakama;
        private readonly IIapServices iap;
        private readonly IResourceService resources;
        private readonly object gate = new object();
        private readonly Dictionary<string, Transaction> transactions = new Dictionary<string, Transaction>(StringComparer.Ordinal);
        private readonly Dictionary<string, Transaction> pendingBundles = new Dictionary<string, Transaction>(StringComparer.Ordinal);

        public PurchaseService(NakamaSessionService nakama, IIapServices iap, IResourceService resources)
        {
            this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
            this.iap = iap ?? throw new ArgumentNullException(nameof(iap));
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        public string ActiveStore => this.iap is DummyIapServices ? "fake" : string.Empty;

        public UniTask<PurchaseResult> BuyAsync(string bundleId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (!this.nakama.IsSessionValid) return Immediate(PurchaseStatus.AuthenticationRequired);
            if (string.IsNullOrEmpty(bundleId)) return Immediate(PurchaseStatus.UnknownBundle);
            Transaction transaction;
            lock (this.gate)
            {
                var key = this.nakama.Session.UserId + ":" + bundleId;
                if (!this.pendingBundles.TryGetValue(key, out transaction))
                {
                    if (string.IsNullOrEmpty(this.ActiveStore)) return Immediate(PurchaseStatus.StoreUnavailable);
                    string product = null;
                    var found = false;
                    foreach (var bundle in this.resources.Catalog.Bundles)
                    {
                        if (!string.Equals(bundle.Id, bundleId, StringComparison.Ordinal)) continue;
                        found = true;
                        bundle.Products.TryGetValue(this.ActiveStore, out product);
                        break;
                    }
                    if (!found) return Immediate(PurchaseStatus.UnknownBundle);
                    if (string.IsNullOrEmpty(product)) return Immediate(PurchaseStatus.UnknownProduct);
                    transaction = new Transaction
                    {
                        Id = Guid.NewGuid().ToString("N"), Product = product, BundleKey = key,
                        UserId = this.nakama.Session.UserId,
                    };
                    this.transactions.Add(transaction.Id, transaction);
                    this.pendingBundles.Add(key, transaction);
                }
            }
            return this.Attempt(transaction, ct);
        }

        public UniTask<PurchaseResult> RetryAsync(string transactionId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            Transaction transaction;
            lock (this.gate)
                if (string.IsNullOrEmpty(transactionId) || !this.transactions.TryGetValue(transactionId, out transaction))
                    return Immediate(PurchaseStatus.UnknownTransaction);
            return this.Attempt(transaction, ct);
        }

        private UniTask<PurchaseResult> Attempt(Transaction transaction, CancellationToken ct)
        {
            TaskCompletionSource<PurchaseResult> completion = null;
            Task<PurchaseResult> flight;
            lock (this.gate)
            {
                if (!this.nakama.IsSessionValid) return Immediate(PurchaseStatus.AuthenticationRequired);
                if (this.nakama.Session.UserId != transaction.UserId) return Immediate(PurchaseStatus.SessionChanged);
                if (transaction.Accepted?.BalancesRefreshed == true) return UniTask.FromResult(transaction.Accepted);
                if (transaction.Flight == null)
                {
                    completion = new TaskCompletionSource<PurchaseResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                    transaction.Flight = completion.Task;
                }
                flight = transaction.Flight;
            }
            if (completion != null) this.RunAsync(transaction, completion).Forget();
            // Cancelling one waiter must not cancel another waiter or lose an accepted store receipt.
            return flight.AsUniTask().AttachExternalCancellation(ct);
        }

        private async UniTask RunAsync(Transaction transaction, TaskCompletionSource<PurchaseResult> completion)
        {
            PurchaseResult result;
            try { result = await this.ExecuteAsync(transaction); }
            catch (Exception) { result = Result(transaction, PurchaseStatus.TransportError); }
            lock (this.gate)
            {
                transaction.Flight = null;
                if ((result.Success && result.BalancesRefreshed || IsDefinitiveRefusal(result.Status)) &&
                    this.pendingBundles.TryGetValue(transaction.BundleKey, out var pending) && ReferenceEquals(pending, transaction))
                    this.pendingBundles.Remove(transaction.BundleKey);
            }
            completion.TrySetResult(result);
        }

        private async UniTask<PurchaseResult> ExecuteAsync(Transaction transaction)
        {
            var generation = this.nakama.LoginGeneration;
            var session = this.nakama.Session;
            bool Current() => this.nakama.LoginGeneration == generation && this.nakama.Session?.UserId == transaction.UserId;
            if (transaction.Accepted == null)
            {
                if (transaction.Receipt == null)
                {
                    var purchased = new UniTaskCompletionSource<bool>();
                    this.iap.InitIapServices(new Dictionary<string, IAPModel>
                    {
                        [transaction.Product] = new IAPModel { Id = transaction.Product, ProductType = ProductType.Consumable },
                    });
                    this.iap.BuyProductID(transaction.Product,
                        (product, quantity) => purchased.TrySetResult(product == transaction.Product && quantity > 0),
                        _ => purchased.TrySetResult(false));
                    if (!await purchased.Task) return Result(transaction, PurchaseStatus.StoreFailed);
                    transaction.Receipt = new JObject
                    {
                        ["transaction_id"] = transaction.Id, ["product_id"] = transaction.Product,
                    }.ToString(Formatting.None);
                }
                if (!Current()) return Result(transaction, PurchaseStatus.SessionChanged);
                var payload = new JObject { ["store"] = "fake", ["receipt"] = transaction.Receipt }.ToString(Formatting.None);
                IApiRpc response;
                try
                {
                    response = await this.nakama.Client.RpcAsync(session, "purchase_validate", payload);
                }
                catch (ApiResponseException ex) { return Result(transaction, MapRefusal(ex)); }
                if (!Current()) return Result(transaction, PurchaseStatus.SessionChanged);
                Dictionary<string, long> balances;
                bool replayed;
                try
                {
                    var root = JObject.Parse(response?.Payload ?? string.Empty);
                    if (root["success"]?.Type != JTokenType.Boolean || !(bool)root["success"] ||
                        root["replayed"]?.Type != JTokenType.Boolean || (string)root["transaction_id"] != transaction.Id ||
                        (string)root["store"] != "fake" || !(root["balances"] is JObject wallet))
                        return Result(transaction, PurchaseStatus.InvalidResponse);
                    replayed = (bool)root["replayed"];
                    balances = new Dictionary<string, long>(StringComparer.Ordinal);
                    foreach (var balance in wallet.Properties())
                    {
                        if (balance.Value.Type != JTokenType.Integer) return Result(transaction, PurchaseStatus.InvalidResponse);
                        balances.Add(balance.Name, (long)balance.Value);
                    }
                }
                catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is OverflowException || ex is InvalidCastException)
                { return Result(transaction, PurchaseStatus.InvalidResponse); }
                // Mark acceptance before refreshing: a failed refresh must never cause another validation RPC.
                transaction.Accepted = Result(transaction, PurchaseStatus.Success, replayed);
                this.resources.ApplyAccountBalances(balances);
            }
            try
            {
                await this.resources.RefreshAccountBalancesAsync(CancellationToken.None);
                if (!Current()) return Result(transaction, PurchaseStatus.SessionChanged);
                transaction.Accepted = Result(transaction, PurchaseStatus.Success, transaction.Accepted.Replayed, true);
            }
            catch (Exception) { /* The grant succeeded. RetryAsync can retry the wallet read without a new receipt. */ }
            return Current() ? transaction.Accepted : Result(transaction, PurchaseStatus.SessionChanged);
        }

        private static PurchaseStatus MapRefusal(ApiResponseException exception)
        {
            var message = exception.Message ?? string.Empty;
            var separator = message.IndexOf(':');
            var reason = (separator < 0 ? message : message.Substring(0, separator)).Trim();
            return reason switch
            {
                "fake_purchases_disabled" => PurchaseStatus.FakePurchasesDisabled,
                "unknown_product" => PurchaseStatus.UnknownProduct,
                "cap_exceeded" => PurchaseStatus.CapExceeded,
                "rate limited" => PurchaseStatus.RateLimited,
                "purchase_owned_by_other_user" => PurchaseStatus.PurchaseOwnedByOtherUser,
                "invalid_receipt" => PurchaseStatus.InvalidReceipt,
                "store_unavailable" => PurchaseStatus.StoreUnavailable,
                _ => PurchaseStatus.Refused,
            };
        }

        private static bool IsDefinitiveRefusal(PurchaseStatus status) => status switch
        {
            // API.md purchase_validate: invalid_receipt can mean a store outage; retry the same receipt.
            PurchaseStatus.FakePurchasesDisabled => true,
            PurchaseStatus.UnknownProduct => true,
            PurchaseStatus.PurchaseOwnedByOtherUser => true,
            _ => false,
        };

        private static UniTask<PurchaseResult> Immediate(PurchaseStatus status) => UniTask.FromResult(new PurchaseResult(status));
        private static PurchaseResult Result(Transaction transaction, PurchaseStatus status, bool replayed = false, bool refreshed = false)
            => new PurchaseResult(status, transaction.Id, transaction.Product, replayed, refreshed);

        private sealed class Transaction
        {
            public string Id;
            public string Product;
            public string UserId;
            public string BundleKey;
            public string Receipt;
            public Task<PurchaseResult> Flight;
            public PurchaseResult Accepted;
        }
    }
}
