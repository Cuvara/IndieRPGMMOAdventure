namespace Scripts.Gameplay.Economy
{
    using System.Threading;
    using Cysharp.Threading.Tasks;

    public interface ICatalogSource
    {
        /// <summary>Fetches the live snapshot; null or the previous instance means not modified.</summary>
        UniTask<EconomyCatalogView> FetchAsync(string ifHash, CancellationToken ct);
    }
}
