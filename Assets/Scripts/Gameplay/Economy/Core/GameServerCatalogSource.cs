namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Content;
    using UnityEngine.Networking;

    /// <summary>Fetches the economy projection of the game server's live /content document.</summary>
    public sealed class GameServerCatalogSource : ICatalogSource
    {
        private readonly string origin;

        public GameServerCatalogSource(string contentUrl, string statusUrl = null)
        {
            this.origin = GameContentService.ResolveOrigin(contentUrl, statusUrl);
            if (this.origin == null) throw new ArgumentException("No valid game content origin", nameof(contentUrl));
        }

        public async UniTask<EconomyCatalogView> FetchAsync(string ifHash, CancellationToken ct)
        {
            // Requests are started by the owner on the Unity main thread, including push refreshes.
            ct.ThrowIfCancellationRequested();
            var url = this.origin + "/content?hash=" + Uri.EscapeDataString(ifHash ?? string.Empty);
            using var request = UnityWebRequest.Get(url);
            request.timeout = GameContentService.TimeoutSeconds;
            try
            {
                await request.SendWebRequest().WithCancellation(ct);
            }
            catch (UnityWebRequestException) when (request.responseCode == 304)
            {
                return null;
            }

            if (request.responseCode == 304) return null;
            var hash = request.GetResponseHeader("X-Content-Hash");
            if (string.IsNullOrWhiteSpace(hash)) hash = (request.GetResponseHeader("ETag") ?? string.Empty).Trim('"');
            return EconomyCatalogParser.ParseContent(request.downloadHandler.text, hash);
        }
    }
}
