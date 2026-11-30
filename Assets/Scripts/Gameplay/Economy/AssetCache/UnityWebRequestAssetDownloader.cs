namespace Scripts.Gameplay.Economy.AssetCache
{
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using UnityEngine.Networking;

    public sealed class UnityWebRequestAssetDownloader : IAssetDownloader
    {
        public async UniTask<byte[]> DownloadAsync(string url, CancellationToken cancellationToken)
        {
            using var request = UnityWebRequest.Get(url);
            request.timeout = 30;
            await request.SendWebRequest().WithCancellation(cancellationToken);
            return request.downloadHandler.data;
        }
    }
}
