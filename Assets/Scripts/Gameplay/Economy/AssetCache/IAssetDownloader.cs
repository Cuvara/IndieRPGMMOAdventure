namespace Scripts.Gameplay.Economy.AssetCache
{
    using System.Threading;
    using Cysharp.Threading.Tasks;

    public interface IAssetDownloader
    {
        UniTask<byte[]> DownloadAsync(string url, CancellationToken cancellationToken);
    }
}
