namespace Scripts.Gameplay.Economy.Shop
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Shared.GameLogic.Gameplay;

    public interface IShopService
    {
        string LastError { get; }
        event Action Changed;
        UniTask<ShopView> ListAsync(string vendorId, CancellationToken cancellationToken);
        UniTask<bool> BuyAsync(string vendorId, string offerId, CancellationToken cancellationToken);
        UniTask<bool> SellAsync(string vendorId, string instanceId, CancellationToken cancellationToken);
        void Pump();
    }
}
