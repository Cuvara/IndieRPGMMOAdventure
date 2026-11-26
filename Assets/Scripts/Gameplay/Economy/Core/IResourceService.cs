namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Shared.GameLogic.Gameplay;

    public interface IResourceService
    {
        EconomyCatalogView Catalog { get; }
        long GetBalance(string resourceId);
        IReadOnlyList<ItemStack> BagRows { get; }
        event Action Changed;
        UniTask RefreshCatalogAsync(CancellationToken ct);
        UniTask RefreshAccountBalancesAsync(CancellationToken ct);
        void ApplyAccountBalances(IReadOnlyDictionary<string, long> balances);

        /// <summary>Starts queued catalog fetches and delivers Changed on the caller's main thread.</summary>
        void Pump();
    }
}
