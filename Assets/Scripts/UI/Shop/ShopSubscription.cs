namespace Scripts.UI.Shop
{
    using System;
    internal sealed class ShopSubscription : IDisposable
    {
        private Action dispose;
        public ShopSubscription(Action dispose) { this.dispose = dispose; }
        public void Dispose() { var action = this.dispose; this.dispose = null; action?.Invoke(); }
    }
}
