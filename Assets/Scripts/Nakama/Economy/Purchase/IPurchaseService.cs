namespace Scripts.Nakama.Economy
{
    using System.Threading;
    using Cysharp.Threading.Tasks;

    public interface IPurchaseService
    {
        /// <summary>The store supported by the injected IAP implementation, or empty when unavailable.</summary>
        string ActiveStore { get; }

        /// <summary>Buys a catalog bundle, or resumes its unresolved purchase using the same receipt.</summary>
        UniTask<PurchaseResult> BuyAsync(string bundleId, CancellationToken ct = default);

        /// <summary>Retries a retained transaction; never starts another store purchase after receipt creation.</summary>
        UniTask<PurchaseResult> RetryAsync(string transactionId, CancellationToken ct = default);
    }
}
