namespace Scripts.Gameplay.Economy.Shop
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.Gameplay.Inventory;
    using Shared.GameLogic.Gameplay;

    /// <summary>Sends shop intents; inventory and balances remain server authoritative.</summary>
    public sealed class ShopService : IShopService
    {
        private readonly IGameplayCommandChannel channel;
        private readonly object gate = new object();
        private string lastError = string.Empty;
        private bool dirty;

        public ShopService(IGameplayCommandChannel channel)
        {
            this.channel = channel ?? throw new ArgumentNullException(nameof(channel));
        }

        public event Action Changed;

        public string LastError
        {
            get { lock (this.gate) return this.lastError; }
        }

        public async UniTask<ShopView> ListAsync(string vendorId, CancellationToken cancellationToken)
        {
            RequireId(vendorId, nameof(vendorId));
            var result = await this.channel.SendAsync(GameplayOpcodes.ShopList,
                new ShopListRequest { VendorId = vendorId }.ToByteArray(), cancellationToken);
            if (!result.Ok)
            {
                this.SetError(ErrorOf(result));
                return null;
            }

            if (!ShopView.TryRead(result.Payload, out var view))
            {
                this.SetError(GameplayErrors.InvalidPayload);
                return null;
            }

            this.SetError(string.Empty);
            return view;
        }

        public UniTask<bool> BuyAsync(string vendorId, string offerId, CancellationToken cancellationToken)
        {
            RequireId(vendorId, nameof(vendorId));
            RequireId(offerId, nameof(offerId));
            return this.SendIntentAsync(GameplayOpcodes.Buy,
                new BuyRequest { VendorId = vendorId, OfferId = offerId }.ToByteArray(), cancellationToken);
        }

        public UniTask<bool> SellAsync(string vendorId, string instanceId, CancellationToken cancellationToken)
        {
            RequireId(vendorId, nameof(vendorId));
            RequireId(instanceId, nameof(instanceId));
            return this.SendIntentAsync(GameplayOpcodes.Sell,
                new SellRequest { VendorId = vendorId, InstanceId = instanceId }.ToByteArray(), cancellationToken);
        }

        public void Pump()
        {
            bool raise;
            lock (this.gate)
            {
                raise = this.dirty;
                this.dirty = false;
            }

            if (raise) this.Changed?.Invoke();
        }

        private async UniTask<bool> SendIntentAsync(uint opcode, byte[] payload, CancellationToken cancellationToken)
        {
            var result = await this.channel.SendAsync(opcode, payload, cancellationToken);
            this.SetError(result.Ok ? string.Empty : ErrorOf(result));
            return result.Ok;
        }

        private static string ErrorOf(GameplayCommandResult result) =>
            string.IsNullOrEmpty(result.Error) ? "command_failed" : result.Error;

        private static void RequireId(string id, string parameter)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("id must not be empty", parameter);
        }

        private void SetError(string error)
        {
            lock (this.gate)
            {
                if (this.lastError == error) return;
                this.lastError = error;
                this.dirty = true;
            }
        }
    }
}
