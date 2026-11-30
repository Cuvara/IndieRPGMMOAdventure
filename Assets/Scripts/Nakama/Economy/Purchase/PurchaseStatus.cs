namespace Scripts.Nakama.Economy
{
    public enum PurchaseStatus
    {
        Success,
        AuthenticationRequired,
        SessionChanged,
        UnknownBundle,
        UnknownProduct,
        UnknownTransaction,
        StoreUnavailable,
        StoreFailed,
        FakePurchasesDisabled,
        CapExceeded,
        RateLimited,
        PurchaseOwnedByOtherUser,
        InvalidReceipt,
        Refused,
        TransportError,
        InvalidResponse,
    }
}
