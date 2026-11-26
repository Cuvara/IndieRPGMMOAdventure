namespace Scripts.Nakama.Economy
{
    /// <summary>Contains no receipt or raw server exception, so it is safe for presentation.</summary>
    public sealed class PurchaseResult
    {
        public PurchaseResult(PurchaseStatus status, string transactionId = "", string productId = "",
            bool replayed = false, bool balancesRefreshed = false)
        {
            this.Status = status;
            this.TransactionId = transactionId;
            this.ProductId = productId;
            this.Replayed = replayed;
            this.BalancesRefreshed = balancesRefreshed;
        }

        public PurchaseStatus Status { get; }
        public bool Success => this.Status == PurchaseStatus.Success;
        public string TransactionId { get; }
        public string ProductId { get; }
        public bool Replayed { get; }

        /// <summary>A validated purchase stays successful if wallet refresh fails; RetryAsync retries only the refresh.</summary>
        public bool BalancesRefreshed { get; }
    }
}
