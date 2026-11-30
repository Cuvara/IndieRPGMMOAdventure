namespace Scripts.Nakama.Economy
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using global::Nakama;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using Scripts.Gameplay.Economy;

    /// <summary>Reads the live catalog through Nakama's authenticated catalog_get RPC.</summary>
    public sealed class NakamaCatalogSource : ICatalogSource
    {
        private readonly NakamaSessionService nakama;
        public NakamaCatalogSource(NakamaSessionService nakama) => this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));

        public async UniTask<EconomyCatalogView> FetchAsync(string ifHash, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var session = this.nakama.Session ?? throw new InvalidOperationException("Authenticate before reading the catalog.");
            var payload = new JObject { ["if_hash"] = ifHash ?? string.Empty }.ToString(Formatting.None);
            IApiRpc result;
            try { result = await this.nakama.Client.RpcAsync(session, "catalog_get", payload, canceller: ct); }
            catch (ApiResponseException ex) { throw new EconomyRpcException(ex); }
            ct.ThrowIfCancellationRequested();
            try
            {
                var root = JObject.Parse(result?.Payload ?? string.Empty);
                if (root["published"]?.Type != JTokenType.Boolean) throw new FormatException("catalog_get has no published flag");
                if (!(bool)root["published"]) return EconomyCatalogView.Empty;
                if (root["not_modified"]?.Type == JTokenType.Boolean && (bool)root["not_modified"]) return null;
                if (root["version"]?.Type != JTokenType.Integer || root["hash"]?.Type != JTokenType.String || root["catalog"]?.Type != JTokenType.Object)
                    throw new FormatException("catalog_get is missing version, hash, or catalog");
                var version = (long)root["version"];
                var hash = (string)root["hash"];
                if (!EconomyCatalogParser.TryParse(root["catalog"].ToString(Formatting.None), version, hash, out var catalog, out var error))
                    throw new FormatException("Invalid catalog: " + error);
                return catalog;
            }
            catch (JsonException ex) { throw new FormatException("Invalid catalog_get response", ex); }
        }
    }
}
