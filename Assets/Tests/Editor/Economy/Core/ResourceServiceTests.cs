namespace Tests.Editor.Economy.Core
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Content;
    using Shared.GameLogic.Gameplay;

    public sealed class ResourceServiceTests
    {
        private static EconomyCatalogView Catalog(long version = 1, string hash = "h1") => new EconomyCatalogView(
            new EconomyCatalog(EconomyCatalog.SchemaV1, "en", new[]
            {
                Currency("pearls", CurrencyHolder.Account), Currency("tokens", CurrencyHolder.Account),
                Currency("renown", CurrencyHolder.Character),
            }), version, hash);

        private static CurrencyDefinition Currency(string id, CurrencyHolder holder) => new CurrencyDefinition(
            id, new LocalizedText(new Dictionary<string, string> { { "en", id } }), holder, CurrencyKind.Soft, hudVisible: true);

        private static ItemStack Row(string id, uint quantity, uint index = 0, string container = ItemContainers.Bag) => new ItemStack
        {
            InstanceId = id, ItemId = "tea", Quantity = quantity, BagIndex = index, Container = container,
        };

        private static ResourcesChanged Push(string operation, long amount, params ItemStack[] rows)
        {
            var push = new ResourcesChanged { OperationId = operation, CatalogVersion = 1 };
            push.Balances.Add(new Balance { ResourceId = "renown", Amount = amount });
            push.Items.AddRange(rows);
            return push;
        }

        [Test]
        public async Task WalletAndCharacterBalances_AreSelectedByCatalogHolder_AndChangedRequiresPump()
        {
            var channel = new ScriptedChannel();
            var source = new ScriptedCatalogSource();
            var wallet = new FakeWalletSource { Next = new Dictionary<string, long> { { "pearls", 12 }, { "renown", 999 } } };
            using var service = new ResourceService(source, wallet, channel);
            var changes = 0;
            service.Changed += () => changes++;
            await service.RefreshCatalogAsync(CancellationToken.None);
            await service.RefreshAccountBalancesAsync(CancellationToken.None);
            Assert.That(service.GetBalance("pearls"), Is.EqualTo(12));
            Assert.That(service.GetBalance("renown"), Is.Zero, "a character currency must never come from the account wallet");
            Assert.That(service.GetBalance("missing"), Is.Zero);
            Assert.That(changes, Is.Zero);
            Assert.That(wallet.Reads, Is.EqualTo(1));
            service.Pump();
            Assert.That(changes, Is.EqualTo(1));
            service.Pump();
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(channel.CommandsSent, Is.Zero, "resource state never sends a mutation intent");
        }

        [Test]
        public async Task Push101_MergesAfterBalancesAndBagRows_AndZeroQuantityRemoves()
        {
            var channel = new ScriptedChannel();
            using var service = new ResourceService(new ScriptedCatalogSource(), new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            service.ApplyAccountBalances(new Dictionary<string, long> { { "pearls", 10 }, { "tokens", 8 } });
            service.Pump();
            var changes = 0;
            service.Changed += () => changes++;

            var first = Push("op1", 100, Row("second", 2, 2), Row("first", 1));
            first.Balances.Add(new Balance { ResourceId = "pearls", Amount = 15 });
            channel.Push(first);
            Assert.That(service.GetBalance("renown"), Is.EqualTo(100));
            Assert.That(service.GetBalance("pearls"), Is.EqualTo(15), "account changes also arrive in push 101");
            Assert.That(service.GetBalance("tokens"), Is.EqualTo(8), "pushes carry only changed balances");
            Assert.That(service.BagRows.Count, Is.EqualTo(2));
            Assert.That(service.BagRows[0].InstanceId, Is.EqualTo("first"));
            Assert.That(changes, Is.Zero);
            service.Pump();
            Assert.That(changes, Is.EqualTo(1));

            channel.Push(Push("op2", 101, Row("first", 0), Row("second", 5, 2)));
            Assert.That(service.BagRows.Count, Is.EqualTo(1));
            Assert.That(service.BagRows[0].InstanceId, Is.EqualTo("second"));
            Assert.That(service.BagRows[0].Quantity, Is.EqualTo(5));
            Assert.That(changes, Is.EqualTo(1));
            service.Pump();
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public async Task DuplicateOperationId_DoesNotReapplyAnOlderSnapshotOrRaiseChanged()
        {
            var channel = new ScriptedChannel();
            using var service = new ResourceService(new ScriptedCatalogSource(), new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            channel.Push(Push("first", 10, Row("stack", 1)));
            channel.Push(Push("second", 20, Row("stack", 2)));
            service.Pump();
            var changes = 0;
            service.Changed += () => changes++;
            channel.Push(Push("first", 10, Row("stack", 1)));
            service.Pump();
            Assert.That(service.GetBalance("renown"), Is.EqualTo(20));
            Assert.That(service.BagRows[0].Quantity, Is.EqualTo(2));
            Assert.That(changes, Is.Zero);
        }

        [Test]
        public async Task EmptyOperationIds_AreAppliedEveryTime_AndEquippedRowsLeaveTheBag()
        {
            var channel = new ScriptedChannel();
            using var service = new ResourceService(new ScriptedCatalogSource(), new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            channel.Push(Push("", 10, Row("stack", 1)));
            channel.Push(Push("", 20, Row("stack", 1, container: ItemContainers.Equipped)));
            Assert.That(service.GetBalance("renown"), Is.EqualTo(20));
            Assert.That(service.BagRows, Is.Empty);
        }

        [Test]
        public async Task BagRows_AreDetachedSnapshots()
        {
            var channel = new ScriptedChannel();
            using var service = new ResourceService(new ScriptedCatalogSource(), new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            channel.Push(Push("op", 1, Row("stack", 2)));
            var snapshot = service.BagRows;
            snapshot[0].Quantity = 999;
            Assert.That(service.BagRows[0].Quantity, Is.EqualTo(2));
        }

        [Test]
        public async Task PurchaseBalances_ArePartial_WhileWalletRefreshIsACompleteSnapshot()
        {
            var wallet = new FakeWalletSource { Next = new Dictionary<string, long> { { "pearls", 10 }, { "tokens", 8 } } };
            using var service = new ResourceService(new ScriptedCatalogSource(), wallet, new ScriptedChannel());
            await service.RefreshCatalogAsync(CancellationToken.None);
            await service.RefreshAccountBalancesAsync(CancellationToken.None);
            service.ApplyAccountBalances(new Dictionary<string, long> { { "pearls", 100 } });
            Assert.That(service.GetBalance("pearls"), Is.EqualTo(100));
            Assert.That(service.GetBalance("tokens"), Is.EqualTo(8));
            wallet.Next = new Dictionary<string, long> { { "pearls", 101 } };
            await service.RefreshAccountBalancesAsync(CancellationToken.None);
            Assert.That(service.GetBalance("tokens"), Is.Zero);
        }

        [Test]
        public async Task WalletReadInFlight_PreservesNewerPushesAndPurchaseBalances_AndLoadsOtherKeys()
        {
            var channel = new ScriptedChannel();
            var completion = new UniTaskCompletionSource<IReadOnlyDictionary<string, long>>();
            var wallet = new FakeWalletSource { Pending = completion };
            using var service = new ResourceService(new ScriptedCatalogSource(), wallet, channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            var refresh = service.RefreshAccountBalancesAsync(CancellationToken.None).AsTask();
            channel.Push(Push("op", 25));
            service.ApplyAccountBalances(new Dictionary<string, long> { { "pearls", 50 } });
            completion.TrySetResult(new Dictionary<string, long> { { "pearls", 10 }, { "tokens", 8 } });
            await refresh;
            Assert.That(service.GetBalance("pearls"), Is.EqualTo(50));
            Assert.That(service.GetBalance("tokens"), Is.EqualTo(8));
            Assert.That(service.GetBalance("renown"), Is.EqualTo(25));
        }

        [Test]
        public async Task Push102_RefetchesOnlyForANewHash_AndStartsFetchFromPump()
        {
            var channel = new ScriptedChannel();
            var source = new ScriptedCatalogSource();
            using var service = new ResourceService(source, new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            service.Pump();
            var changes = 0;
            service.Changed += () => changes++;
            channel.Version(99, "h1");
            service.Pump();
            Assert.That(source.IfHashes.Count, Is.EqualTo(1));
            source.Next = Catalog(2, "h2");
            channel.Version(2, "h2");
            channel.Version(2, "h2");
            Assert.That(source.IfHashes.Count, Is.EqualTo(1), "the network callback must not start Unity HTTP");
            service.Pump();
            Assert.That(source.IfHashes, Is.EqualTo(new[] { "", "h1" }));
            Assert.That(service.Catalog.Hash, Is.EqualTo("h2"));
            Assert.That(changes, Is.Zero, "the refresh must announce its result from the following Pump");
            service.Pump();
            Assert.That(changes, Is.EqualTo(1));
            channel.Version(2, "h2");
            service.Pump();
            Assert.That(source.IfHashes.Count, Is.EqualTo(2));
        }

        [Test]
        public async Task Push102_DeduplicatesInFlight_AndKeepsANewerPendingHash()
        {
            var channel = new ScriptedChannel();
            var source = new ScriptedCatalogSource();
            using var service = new ResourceService(source, new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            var completion = new UniTaskCompletionSource<EconomyCatalogView>();
            source.Pending = completion;
            channel.Version(2, "h2");
            service.Pump();
            channel.Version(2, "h2");
            service.Pump();
            Assert.That(source.IfHashes.Count, Is.EqualTo(2));
            channel.Version(3, "h3");
            source.Pending = null;
            source.Next = Catalog(3, "h3");
            completion.TrySetResult(Catalog(2, "h2"));
            service.Pump();
            Assert.That(source.IfHashes, Is.EqualTo(new[] { "", "h1", "h2" }));
            Assert.That(service.Catalog.Hash, Is.EqualTo("h3"));
        }

        [Test]
        public async Task NotModifiedCatalog_AndMalformedOrUnrelatedPushes_DoNotRaiseChanged()
        {
            var channel = new ScriptedChannel();
            var source = new ScriptedCatalogSource();
            using var service = new ResourceService(source, new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            service.Pump();
            var changes = 0;
            service.Changed += () => changes++;
            await service.RefreshCatalogAsync(CancellationToken.None); // the same instance
            source.Next = null;
            await service.RefreshCatalogAsync(CancellationToken.None); // HTTP/RPC not modified
            channel.Emit(GameplayOpcodes.ResourcesChanged, new byte[] { 255 });
            channel.Emit(GameplayOpcodes.CatalogVersionChanged, new byte[] { 255 });
            channel.Emit(GameplayOpcodes.InventoryChanged, Push("ignored", 99).ToByteArray());
            service.Pump();
            Assert.That(changes, Is.Zero);
            Assert.That(service.GetBalance("renown"), Is.Zero);
            Assert.That(service.Catalog.Hash, Is.EqualTo("h1"));
        }

        [Test]
        public async Task Dispose_UnsubscribesAndPreventsFurtherChanges()
        {
            var channel = new ScriptedChannel();
            var source = new ScriptedCatalogSource();
            var service = new ResourceService(source, new FakeWalletSource(), channel);
            await service.RefreshCatalogAsync(CancellationToken.None);
            service.Pump();
            var changes = 0;
            service.Changed += () => changes++;
            service.Dispose();
            service.Dispose();
            channel.Push(Push("op", 99, Row("stack", 2)));
            channel.Version(2, "h2");
            service.ApplyAccountBalances(new Dictionary<string, long> { { "pearls", 99 } });
            service.Pump();
            Assert.That(changes, Is.Zero);
            Assert.That(service.BagRows, Is.Empty);
            Assert.That(service.GetBalance("pearls"), Is.Zero);
            Assert.That(source.IfHashes.Count, Is.EqualTo(1));
        }

        private sealed class ScriptedCatalogSource : ICatalogSource
        {
            public EconomyCatalogView Next = Catalog();
            public UniTaskCompletionSource<EconomyCatalogView> Pending;
            public readonly List<string> IfHashes = new List<string>();

            public UniTask<EconomyCatalogView> FetchAsync(string ifHash, CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                this.IfHashes.Add(ifHash);
                return this.Pending == null ? UniTask.FromResult(this.Next) : this.Pending.Task;
            }
        }

        private sealed class FakeWalletSource : IAccountWalletSource
        {
            public IReadOnlyDictionary<string, long> Next = new Dictionary<string, long>();
            public UniTaskCompletionSource<IReadOnlyDictionary<string, long>> Pending;
            public int Reads;

            public UniTask<IReadOnlyDictionary<string, long>> ReadAsync(CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                this.Reads++;
                return this.Pending == null ? UniTask.FromResult(this.Next) : this.Pending.Task;
            }
        }

        private sealed class ScriptedChannel : IGameplayCommandChannel
        {
            public int CommandsSent;
            public event Action<uint, byte[]> PushReceived;
            public UniTask<GameplayCommandResult> SendAsync(uint opcode, byte[] payload, CancellationToken cancellationToken)
            {
                this.CommandsSent++;
                throw new InvalidOperationException("ResourceService must not send mutation commands");
            }
            public void Push(ResourcesChanged push) => this.Emit(GameplayOpcodes.ResourcesChanged, push.ToByteArray());
            public void Version(ulong version, string hash) => this.Emit(GameplayOpcodes.CatalogVersionChanged,
                new CatalogVersionChanged { Version = version, ContentHash = hash }.ToByteArray());
            public void Emit(uint opcode, byte[] payload) => this.PushReceived?.Invoke(opcode, payload);
        }
    }
}
