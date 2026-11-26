namespace Scripts.Nakama.Economy
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using Scripts.Gameplay.Economy;

    /// <summary>Reads unscoped cuvara balances from the authenticated account wallet.</summary>
    public sealed class NakamaWalletSource : IAccountWalletSource
    {
        private readonly NakamaSessionService nakama;
        public NakamaWalletSource(NakamaSessionService nakama) => this.nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));

        public async UniTask<IReadOnlyDictionary<string, long>> ReadAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var session = this.nakama.Session ?? throw new InvalidOperationException("Authenticate before reading the wallet.");
            var account = await this.nakama.Client.GetAccountAsync(session, canceller: ct);
            ct.ThrowIfCancellationRequested();
            var balances = new Dictionary<string, long>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(account?.Wallet)) return balances;
            try
            {
                var wallet = JObject.Parse(account.Wallet);
                foreach (var entry in wallet.Properties())
                {
                    // Other games use '<game>.<id>'; cuvara ids never contain a dot.
                    if (entry.Name.IndexOf('.') >= 0) continue;
                    if (entry.Value.Type != JTokenType.Integer) throw new FormatException("Wallet balance must be an integer: " + entry.Name);
                    balances.Add(entry.Name, (long)entry.Value);
                }
                return balances;
            }
            catch (JsonException ex) { throw new FormatException("Invalid account wallet JSON", ex); }
        }
    }
}
