namespace Scripts.Gameplay.Content
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.Networking;

    /// <summary>
    /// Downloads the game server's composed content document (<c>GET {origin}/content</c>,
    /// ADR-19) once per session and holds it as a <see cref="GameContentCatalog"/> for the HUD,
    /// the inventory panel and the cast key.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Content is downloaded, never shipped</b> (<c>docs/CONTENT-PIPELINE.md</c>): a number
    /// baked into the build would be a guess shown to a player as fact. So there is no bundled
    /// fallback; with no content the HUD shows "—" for stats it cannot name and the cast key does
    /// nothing, and the log says why.
    /// </para>
    /// <para>
    /// <b>Not fatal to the session.</b> The join does not wait for this and does not fail on it:
    /// movement and the world work without content, and a dev stack whose metrics port is not
    /// reachable from the client must not lose its whole session to a HUD.
    /// </para>
    /// <para>
    /// Registered in the root scope, so one download serves every scene of the session. Main
    /// thread only (UnityWebRequest).
    /// </para>
    /// </remarks>
    public sealed class GameContentService
    {
        /// <summary>Seconds before a content request is abandoned.</summary>
        public const int TimeoutSeconds = 10;

        public sealed class Document
        {
            public Document(string text, string hash) { Text = text; Hash = hash ?? string.Empty; }
            public string Text { get; }
            public string Hash { get; }
        }

        public interface IFetcher
        {
            UniTask<Document> FetchAsync(string origin, string ifHash, CancellationToken cancellationToken);
        }

        private readonly IFetcher fetcher;
        private UniTaskCompletionSource<Document> inFlight;
        private string inFlightHash;
        private Document document;

        public GameContentService() : this(new WebFetcher()) { }
        public GameContentService(IFetcher fetcher) { this.fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher)); }
        private string inFlightOrigin;

        /// <summary>The content in use; <see cref="GameContentCatalog.Empty"/> until a fetch succeeds.</summary>
        public GameContentCatalog Catalog { get; private set; } = GameContentCatalog.Empty;

        /// <summary>True once a fetch produced a catalog.</summary>
        public bool IsLoaded => !ReferenceEquals(this.Catalog, GameContentCatalog.Empty);

        /// <summary>Raised on the main thread when <see cref="Catalog"/> changes.</summary>
        public event Action<GameContentCatalog> Loaded;

        /// <summary>
        /// The content origin: <paramref name="explicitUrl"/> when given (a trailing
        /// <c>/content</c> is tolerated), else the scheme, host and port of
        /// <paramref name="statusUrl"/> — <c>/status</c> and <c>/content</c> are served side by
        /// side on the game server's metrics port. Null when neither yields an absolute URL.
        /// </summary>
        public static string ResolveOrigin(string explicitUrl, string statusUrl)
        {
            if (!string.IsNullOrWhiteSpace(explicitUrl))
            {
                var trimmed = explicitUrl.Trim().TrimEnd('/');
                if (trimmed.EndsWith("/content", StringComparison.OrdinalIgnoreCase))
                {
                    trimmed = trimmed.Substring(0, trimmed.Length - "/content".Length);
                }

                return Uri.TryCreate(trimmed, UriKind.Absolute, out _) ? trimmed : null;
            }

            if (!string.IsNullOrWhiteSpace(statusUrl) &&
                Uri.TryCreate(statusUrl.Trim(), UriKind.Absolute, out var status) &&
                (status.Scheme == Uri.UriSchemeHttp || status.Scheme == Uri.UriSchemeHttps))
            {
                return status.GetLeftPart(UriPartial.Authority);
            }

            return null;
        }

        /// <summary>
        /// Fetches content from <paramref name="origin"/> unless it is already loaded. Never
        /// throws for a network or format failure: logs it and returns false.
        /// </summary>
        public async UniTask<bool> EnsureLoadedAsync(string origin, CancellationToken cancellationToken)
        {
            if (this.IsLoaded)
            {
                return true;
            }

            if (string.IsNullOrEmpty(origin))
            {
                Debug.LogWarning(
                    "[Content] no content origin (pass -cuvara-content-url or -cuvara-status-url); stats, statuses, " +
                    "item names and abilities stay unresolved.");
                return false;
            }

            try
            {
                await this.GetDocumentAsync(origin, null, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Content] {exception.Message}");
                return false;
            }

            return true;
        }

        /// <summary>Adopts a catalog obtained elsewhere (tests, a local document).</summary>
        public void Adopt(GameContentCatalog catalog)
        {
            this.Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.Loaded?.Invoke(catalog);
        }

        /// <summary>Shares the loaded or in-flight document; a nonempty held hash requests an update.</summary>
        public async UniTask<Document> GetDocumentAsync(string origin, string ifHash, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (this.document != null && (string.IsNullOrEmpty(ifHash) || this.document.Hash != ifHash)) return this.document;
            if (string.IsNullOrEmpty(ifHash) && this.inFlight != null && this.inFlightOrigin == origin)
                return await this.inFlight.Task;
            var requestHash = string.IsNullOrEmpty(ifHash) ? null : ifHash;
            if (this.inFlight == null || this.inFlightOrigin != origin || this.inFlightHash != requestHash)
            {
                // A UniTaskCompletionSource (not Preserve) because several callers may await the
                // same pending fetch at once; a memoized UniTask allows only one pending awaiter.
                var source = new UniTaskCompletionSource<Document>();
                this.inFlightOrigin = origin;
                this.inFlightHash = requestHash;
                this.inFlight = source;
                this.RunFetchAsync(source, origin, requestHash, cancellationToken).Forget();
            }
            var pending = this.inFlight;
            try { return await pending.Task; }
            finally
            {
                if (ReferenceEquals(this.inFlight, pending)) this.inFlight = null;
            }
        }

        private async UniTaskVoid RunFetchAsync(UniTaskCompletionSource<Document> source, string origin, string ifHash,
            CancellationToken cancellationToken)
        {
            try { source.TrySetResult(await this.FetchAndAdoptAsync(origin, ifHash, cancellationToken)); }
            catch (OperationCanceledException) { source.TrySetCanceled(); }
            catch (Exception exception) { source.TrySetException(exception); }
        }

        private async UniTask<Document> FetchAndAdoptAsync(string origin, string ifHash, CancellationToken cancellationToken)
        {
            var next = await this.fetcher.FetchAsync(origin, ifHash, cancellationToken);
            if (next == null) return null;
            if (!GameContentCatalog.TryParse(next.Text, next.Hash, out var catalog, out var error))
                throw new InvalidOperationException($"content from {origin}/content is unusable: {error}");
            this.document = next;
            this.Adopt(catalog);
            return next;
        }

        private sealed class WebFetcher : IFetcher
        {
            public async UniTask<Document> FetchAsync(string origin, string ifHash, CancellationToken cancellationToken)
            {
                var url = origin + "/content" + (string.IsNullOrEmpty(ifHash) ? "" : "?hash=" + Uri.EscapeDataString(ifHash));
                using var request = UnityWebRequest.Get(url);
                request.timeout = TimeoutSeconds;
                try { await request.SendWebRequest().WithCancellation(cancellationToken); }
                catch (UnityWebRequestException) when (request.responseCode == 304) { return null; }
                catch (UnityWebRequestException ex) { throw new InvalidOperationException($"could not fetch {url}: {ex.Message}", ex); }
                if (request.responseCode == 304) return null;
                var hash = request.GetResponseHeader("X-Content-Hash");
                if (string.IsNullOrEmpty(hash)) hash = (request.GetResponseHeader("ETag") ?? string.Empty).Trim('"');
                return new Document(request.downloadHandler.text, hash);
            }
        }
    }
}
