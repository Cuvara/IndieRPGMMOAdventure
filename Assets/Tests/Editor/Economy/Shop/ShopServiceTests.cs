namespace Tests.Editor.Economy.Shop
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy.Shop;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Gameplay;

    public sealed class ShopServiceTests
    {
        private sealed class ScriptedChannel : IGameplayCommandChannel
        {
            public readonly List<(uint Opcode, byte[] Payload)> Sent = new List<(uint, byte[])>();
            public readonly Queue<GameplayCommandResult> Results = new Queue<GameplayCommandResult>();
            public event Action<uint, byte[]> PushReceived;

            public UniTask<GameplayCommandResult> SendAsync(uint opcode, byte[] payload, CancellationToken cancellationToken)
            {
                this.Sent.Add ( (opcode, payload) );
                return UniTask.FromResult(this.Results.Dequeue());
            }

            public void Push(uint opcode, byte[] payload) => this.PushReceived?.Invoke(opcode, payload);
        }

        [Test]
        public void List_EncodesVendorAndParsesView()
        {
            var channel = new ScriptedChannel();
            var expected = new ShopView { VendorId = "v", CatalogVersion = 12 };
            var offer = new ShopOffer { OfferId = "o", LevelRequirement = 3 };
            offer.Cost.Add(new ResourceDelta { ResourceId = "coin", Delta = 5 });
            offer.Give.Add(new ResourceDelta { ResourceId = "potion", Delta = 1 });
            expected.Offers.Add(offer);
            channel.Results.Enqueue(new GameplayCommandResult(true, null, expected.ToByteArray()));
            var service = new ShopService(channel);

            var view = service.ListAsync("v", CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(channel.Sent.Count, Is.EqualTo(1));
            Assert.That(channel.Sent[0].Opcode, Is.EqualTo(6u));
            Assert.That(channel.Sent[0].Payload, Is.EqualTo(new byte[] { 0x0a, 1, 0x76 }));
            Assert.That(ShopListRequest.TryRead(channel.Sent[0].Payload, out var request), Is.True);
            Assert.That(request.VendorId, Is.EqualTo("v"));
            Assert.That(view.VendorId, Is.EqualTo("v"));
            Assert.That(view.CatalogVersion, Is.EqualTo(12ul));
            Assert.That(view.Offers.Count, Is.EqualTo(1));
            Assert.That(view.Offers[0].OfferId, Is.EqualTo("o"));
            Assert.That(view.Offers[0].LevelRequirement, Is.EqualTo(3));
            Assert.That(view.Offers[0].Cost[0].ResourceId, Is.EqualTo("coin"));
            Assert.That(view.Offers[0].Cost[0].Delta, Is.EqualTo(5));
            Assert.That(view.Offers[0].Give[0].ResourceId, Is.EqualTo("potion"));
        }

        [Test]
        public void BuyAndSell_SendOnlyIdentifiers_WithoutChangingInventoryOrView()
        {
            var channel = new ScriptedChannel();
            var inventory = new InventoryService(channel);
            var initialInventory = new InventoryView();
            initialInventory.Items.Add(new ItemStack { InstanceId = "i", ItemId = "potion", Quantity = 2 });
            channel.Push(GameplayOpcodes.InventoryChanged, new InventoryChanged { View = initialInventory }.ToByteArray());
            var priorInventory = inventory.Current;
            var serverView = new ShopView { VendorId = "v" };
            serverView.Offers.Add(new ShopOffer { OfferId = "o" });
            channel.Results.Enqueue(new GameplayCommandResult(true, null, serverView.ToByteArray()));
            channel.Results.Enqueue(new GameplayCommandResult(true, null, null));
            channel.Results.Enqueue(new GameplayCommandResult(true, null, null));
            var service = new ShopService(channel);
            var changes = 0;
            service.Changed += () => changes++;
            var view = service.ListAsync("v", CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(service.BuyAsync("v", "o", CancellationToken.None).GetAwaiter().GetResult(), Is.True);
            Assert.That(service.SellAsync("v", "i", CancellationToken.None).GetAwaiter().GetResult(), Is.True);

            Assert.That(channel.Sent.Count, Is.EqualTo(3));
            Assert.That(channel.Sent[1].Opcode, Is.EqualTo(7u));
            Assert.That(channel.Sent[1].Payload, Is.EqualTo(new byte[] { 0x0a, 1, 0x76, 0x12, 1, 0x6f }));
            Assert.That(BuyRequest.TryRead(channel.Sent[1].Payload, out var buy), Is.True);
            Assert.That((buy.VendorId, buy.OfferId), Is.EqualTo(("v", "o")));
            Assert.That(channel.Sent[2].Opcode, Is.EqualTo(8u));
            Assert.That(channel.Sent[2].Payload, Is.EqualTo(new byte[] { 0x0a, 1, 0x76, 0x12, 1, 0x69 }));
            Assert.That(SellRequest.TryRead(channel.Sent[2].Payload, out var sell), Is.True);
            Assert.That((sell.VendorId, sell.InstanceId), Is.EqualTo(("v", "i")));
            Assert.That(inventory.Current, Is.SameAs(priorInventory));
            Assert.That(inventory.Current.Items[0].Quantity, Is.EqualTo(2));
            Assert.That(view.Offers.Count, Is.EqualTo(1));
            service.Pump();
            Assert.That(changes, Is.Zero);
            inventory.Dispose();
        }

        [TestCase(GameplayErrors.InsufficientBalance)]
        [TestCase(GameplayErrors.NotForSale)]
        [TestCase(GameplayErrors.LevelTooLow)]
        [TestCase(GameplayErrors.OutOfRange)]
        public void Refusals_AreSurfacedAndAnnouncedOnlyByPump(string error)
        {
            var channel = new ScriptedChannel();
            channel.Results.Enqueue(new GameplayCommandResult(false, error, null));
            channel.Results.Enqueue(new GameplayCommandResult(false, error, null));
            channel.Results.Enqueue(new GameplayCommandResult(false, error, null));
            channel.Results.Enqueue(new GameplayCommandResult(true, null, null));
            var service = new ShopService(channel);
            var changes = 0;
            service.Changed += () => changes++;

            Assert.That(service.ListAsync("v", CancellationToken.None).GetAwaiter().GetResult(), Is.Null);
            Assert.That(service.LastError, Is.EqualTo(error));
            Assert.That(service.BuyAsync("v", "o", CancellationToken.None).GetAwaiter().GetResult(), Is.False);
            Assert.That(service.SellAsync("v", "i", CancellationToken.None).GetAwaiter().GetResult(), Is.False);
            Assert.That(service.LastError, Is.EqualTo(error));
            Assert.That(changes, Is.Zero);
            service.Pump();
            service.Pump();
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(service.BuyAsync("v", "o", CancellationToken.None).GetAwaiter().GetResult(), Is.True);
            Assert.That(service.LastError, Is.Empty);
            Assert.That(changes, Is.EqualTo(1));
            service.Pump();
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void MalformedList_SetsInvalidPayload()
        {
            var channel = new ScriptedChannel();
            channel.Results.Enqueue(new GameplayCommandResult(true, null, new byte[] { 0x0a, 0xff }));
            var service = new ShopService(channel);
            Assert.That(service.ListAsync("v", CancellationToken.None).GetAwaiter().GetResult(), Is.Null);
            Assert.That(service.LastError, Is.EqualTo(GameplayErrors.InvalidPayload));
        }
    }
}
