namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;
    using UnityEngine;

    /// <summary>Server-owned resource state; notification handlers run only from Pump on the main thread.</summary>
    public sealed class ResourceService : IResourceService, IDisposable
    {
        private readonly ICatalogSource catalogSource;
        private readonly IAccountWalletSource walletSource;
        private readonly IGameplayCommandChannel channel;
        private readonly object gate = new object();
        private readonly SemaphoreSlim catalogFetchGate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly CancellationToken lifetimeToken;
        private readonly Dictionary<string, long> accountBalances = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> accountWrites = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> characterBalances = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, ItemStack> bagRows = new Dictionary<string, ItemStack>(StringComparer.Ordinal);
        private readonly HashSet<string> operations = new HashSet<string>(StringComparer.Ordinal);
        private EconomyCatalogView catalog = EconomyCatalogView.Empty;
        private bool dirty;
        private bool disposed;
        private long walletRevision;
        private long walletRequest;
        private bool catalogQueued;
        private string queuedHash;
        private ulong queuedVersion;
        private bool pushRefreshRunning;
        private string fetchingHash;
        private ulong fetchingVersion;

        public ResourceService(ICatalogSource catalogSource, IAccountWalletSource walletSource, IGameplayCommandChannel channel)
        {
            this.catalogSource = catalogSource ?? throw new ArgumentNullException(nameof(catalogSource));
            this.walletSource = walletSource ?? throw new ArgumentNullException(nameof(walletSource));
            this.channel = channel ?? throw new ArgumentNullException(nameof(channel));
            this.lifetimeToken = this.lifetime.Token;
            this.channel.PushReceived += this.OnPush;
        }

        public event Action Changed;

        public EconomyCatalogView Catalog { get { lock (this.gate) return this.catalog; } }

        public IReadOnlyList<ItemStack> BagRows
        {
            get
            {
                lock (this.gate)
                {
                    var result = new List<ItemStack>();
                    foreach (var row in this.bagRows.Values) result.Add(Copy(row));
                    result.Sort((a, b) => a.BagIndex != b.BagIndex ? a.BagIndex.CompareTo(b.BagIndex) : string.CompareOrdinal(a.InstanceId, b.InstanceId));
                    return result.AsReadOnly();
                }
            }
        }

        public long GetBalance(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId)) return 0;
            lock (this.gate)
            {
                foreach (var currency in this.catalog.Currencies)
                {
                    if (currency.Id != resourceId) continue;
                    var balances = currency.Holder == CurrencyHolder.Account ? this.accountBalances : this.characterBalances;
                    return balances.TryGetValue(resourceId, out var amount) ? amount : 0;
                }
                return 0;
            }
        }

        public async UniTask RefreshCatalogAsync(CancellationToken ct)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, this.lifetimeToken);
            await this.catalogFetchGate.WaitAsync(linked.Token);
            try
            {
                string hash;
                lock (this.gate) hash = this.catalog.Hash;
                var next = await this.catalogSource.FetchAsync(hash, linked.Token);
                linked.Token.ThrowIfCancellationRequested();
                if (next == null) return;
                lock (this.gate)
                {
                    if (this.disposed || ReferenceEquals(next, this.catalog)) return;
                    if (!ReferenceEquals(this.catalog, EconomyCatalogView.Empty) &&
                        next.Hash == this.catalog.Hash && next.Version == this.catalog.Version) return;
                    this.catalog = next;
                    this.dirty = true;
                    if (this.catalogQueued && Matches(next, this.queuedHash, this.queuedVersion)) this.catalogQueued = false;
                }
            }
            finally { this.catalogFetchGate.Release(); }
        }

        public async UniTask RefreshAccountBalancesAsync(CancellationToken ct)
        {
            long revision;
            long request;
            lock (this.gate)
            {
                revision = this.walletRevision;
                request = ++this.walletRequest;
            }
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, this.lifetimeToken);
            var balances = await this.walletSource.ReadAsync(linked.Token);
            linked.Token.ThrowIfCancellationRequested();
            if (balances == null) throw new InvalidOperationException("Wallet source returned no balances");
            lock (this.gate)
            {
                // A purchase result or push received while the wallet was being read is newer.
                if (this.disposed || request != this.walletRequest) return;
                var snapshot = new Dictionary<string, long>(StringComparer.Ordinal);
                foreach (var pair in balances) snapshot.Add(pair.Key, pair.Value);
                foreach (var pair in this.accountWrites)
                    if (pair.Value > revision) snapshot[pair.Key] = this.accountBalances[pair.Key];
                this.accountBalances.Clear();
                foreach (var pair in snapshot) this.accountBalances.Add(pair.Key, pair.Value);
                this.dirty = true;
            }
        }

        /// <summary>Merges authoritative after-balances, including partial purchase_validate results.</summary>
        public void ApplyAccountBalances(IReadOnlyDictionary<string, long> balances)
        {
            if (balances == null) throw new ArgumentNullException(nameof(balances));
            lock (this.gate)
            {
                if (this.disposed) return;
                foreach (var pair in balances)
                {
                    this.accountBalances[pair.Key] = pair.Value;
                    this.accountWrites[pair.Key] = ++this.walletRevision;
                }
                if (balances.Count != 0) this.dirty = true;
            }
        }

        public void Pump()
        {
            bool raise;
            bool fetch;
            lock (this.gate)
            {
                if (this.disposed) return;
                raise = this.dirty;
                this.dirty = false;
                fetch = this.catalogQueued && !this.pushRefreshRunning;
                if (fetch)
                {
                    this.fetchingHash = this.queuedHash;
                    this.fetchingVersion = this.queuedVersion;
                    this.catalogQueued = false;
                    this.pushRefreshRunning = true;
                }
            }
            if (raise) this.Changed?.Invoke();
            if (fetch) this.RefreshFromPushAsync().Forget();
        }

        public void Dispose()
        {
            lock (this.gate)
            {
                if (this.disposed) return;
                this.disposed = true;
            }
            this.channel.PushReceived -= this.OnPush;
            this.lifetime.Cancel();
            this.lifetime.Dispose();
        }

        private void OnPush(uint opcode, byte[] payload)
        {
            if (opcode == GameplayOpcodes.ResourcesChanged && ResourcesChanged.TryRead(payload ?? Array.Empty<byte>(), out var resources))
            {
                lock (this.gate)
                {
                    if (this.disposed) return;
                    if (resources.OperationId.Length != 0 && !this.operations.Add(resources.OperationId)) return;
                    foreach (var balance in resources.Balances)
                    {
                        // Preserve unknown ids until a catalog refresh defines their holder. Account
                        // changes (including kill rewards) arrive on this same push as character changes.
                        this.accountBalances[balance.ResourceId] = balance.Amount;
                        this.accountWrites[balance.ResourceId] = ++this.walletRevision;
                        this.characterBalances[balance.ResourceId] = balance.Amount;
                    }
                    foreach (var row in resources.Items)
                    {
                        if (row.Quantity == 0 || row.Container != ItemContainers.Bag) this.bagRows.Remove(row.InstanceId);
                        else this.bagRows[row.InstanceId] = Copy(row);
                    }
                    if (resources.Balances.Count != 0 || resources.Items.Count != 0) this.dirty = true;
                }
            }
            else if (opcode == GameplayOpcodes.CatalogVersionChanged && CatalogVersionChanged.TryRead(payload ?? Array.Empty<byte>(), out var version))
            {
                lock (this.gate)
                {
                    if (this.disposed || Matches(this.catalog, version.ContentHash, version.Version)) return;
                    if (this.pushRefreshRunning && SameToken(this.fetchingHash, this.fetchingVersion, version)) return;
                    if (this.catalogQueued && SameToken(this.queuedHash, this.queuedVersion, version)) return;
                    this.queuedHash = version.ContentHash;
                    this.queuedVersion = version.Version;
                    this.catalogQueued = true;
                }
            }
        }

        private async UniTask RefreshFromPushAsync()
        {
            try
            {
                if (this.catalogSource is GameServerCatalogSource gameServer) gameServer.RequestRefresh();
                await this.RefreshCatalogAsync(this.lifetimeToken);
            }
            catch (OperationCanceledException) when (this.lifetimeToken.IsCancellationRequested) { }
            catch (Exception exception) { Debug.LogWarning("[Economy] catalog refresh failed: " + exception.Message); }
            finally { lock (this.gate) this.pushRefreshRunning = false; }
        }

        private static bool Matches(EconomyCatalogView view, string hash, ulong version) =>
            !string.IsNullOrEmpty(hash) ? view.Hash == hash : unchecked((ulong)view.Version) == version;

        private static bool SameToken(string hash, ulong version, CatalogVersionChanged push) =>
            !string.IsNullOrEmpty(push.ContentHash) ? hash == push.ContentHash : version == push.Version;

        private static ItemStack Copy(ItemStack row) => new ItemStack
        {
            InstanceId = row.InstanceId, ItemId = row.ItemId, Quantity = row.Quantity,
            Container = row.Container, Slot = row.Slot, BagIndex = row.BagIndex,
        };
    }
}
