namespace Scripts.Gameplay.Economy
{
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;

    public interface IAccountWalletSource
    {
        /// <summary>Account wallet, keyed by the unscoped catalog resource id.</summary>
        UniTask<IReadOnlyDictionary<string, long>> ReadAsync(CancellationToken ct);
    }
}
