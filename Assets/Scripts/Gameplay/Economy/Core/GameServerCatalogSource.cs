namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Content;

    /// <summary>Fetches the economy projection of the game server's live /content document.</summary>
    public sealed class GameServerCatalogSource : ICatalogSource
    {
        private readonly string origin;
        private readonly GameContentService content;
        private bool refreshRequested;

        public GameServerCatalogSource(string contentUrl, string statusUrl = null, GameContentService content = null)
        {
            this.content = content ?? new GameContentService();
            this.origin = GameContentService.ResolveOrigin(contentUrl, statusUrl);
            if (this.origin == null) throw new ArgumentException("No valid game content origin", nameof(contentUrl));
        }

        /// <summary>Allows the next fetch to check the server after a catalog change push.</summary>
        public void RequestRefresh() => this.refreshRequested = true;

        public async UniTask<EconomyCatalogView> FetchAsync(string ifHash, CancellationToken ct)
        {
            if (!string.IsNullOrEmpty(ifHash) && !this.refreshRequested) return null;
            this.refreshRequested = false;
            var document = await this.content.GetDocumentAsync(this.origin, ifHash, ct);
            return document == null ? null : EconomyCatalogParser.ParseContent(document.Text, document.Hash);
        }
    }
}
