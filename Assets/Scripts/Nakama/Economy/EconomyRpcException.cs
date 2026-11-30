namespace Scripts.Nakama.Economy
{
    using System;
    using global::Nakama;

    /// <summary>A refusal from an economy RPC, with its stable reason prefix.</summary>
    public sealed class EconomyRpcException : Exception
    {
        public EconomyRpcException(ApiResponseException inner) : base(inner.Message, inner)
        {
            var message = inner.Message ?? string.Empty;
            var separator = message.IndexOf(':');
            this.Reason = (separator < 0 ? message : message.Substring(0, separator)).Trim();
            this.StatusCode = inner.StatusCode;
        }

        public string Reason { get; }
        public long StatusCode { get; }
    }
}
