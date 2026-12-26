using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Nakama;

namespace Scripts.Nakama.Moderation
{
    /// <summary>
    /// <see cref="IModerationRpc"/> over the current Nakama session of a
    /// <see cref="NakamaSessionService"/>.
    /// </summary>
    public sealed class NakamaModerationRpc : IModerationRpc
    {
        readonly NakamaSessionService _nakama;

        public NakamaModerationRpc(NakamaSessionService nakama)
        {
            _nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
        }

        public string UserId => _nakama.Session?.UserId;

        public async UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            ISession session = _nakama.Session;
            if (session == null)
            {
                throw new InvalidOperationException(
                    $"no Nakama session; authenticate before calling '{rpcId}'.");
            }

            IApiRpc result;
            try
            {
                result = await _nakama.Client.RpcAsync(session, rpcId, payload, canceller: ct);
            }
            catch (OperationCanceledException)
            {
                // A cancel is a cancel, not a refusal by the server.
                throw;
            }
            catch (ApiResponseException ex) when (IsServerAnswer(ex))
            {
                throw new ModerationRpcException(ex.GrpcStatusCode, ex.Message, ex);
            }
            catch (Exception ex)
            {
                // Deliberately NOT a ModerationRpcException: the server may never have seen
                // this, so a screen must offer a retry rather than tell the player the report
                // was refused.
                throw new InvalidOperationException(
                    $"Nakama RPC '{rpcId}' failed. Verify the moderation module is registered on " +
                    $"the Nakama server. Cause: {ex.Message}", ex);
            }

            return result?.Payload;
        }

        /// <summary>
        /// Whether <paramref name="ex"/> is Nakama refusing the call: a 4xx reply other than
        /// 408 that carries a gRPC code.
        /// </summary>
        /// <remarks>
        /// <para>Unlike the party RPCs, 401 and 429 count as answers here. The moderation
        /// module refuses on purpose with gRPC 16 (HTTP 401, "session required") and gRPC 8
        /// (HTTP 429, "rate limited"), and a report screen must tell those apart from an
        /// outage; a 401 from Nakama's own session check carries gRPC 16 as well and means
        /// the same thing to the player.</para>
        /// <para>Not answers: a network error (both Unity adapters raise
        /// <see cref="ApiResponseException"/> with status -1 for one), a 5xx (Nakama's
        /// internal error, or a proxy that never reached it), a 408 timeout, and a 4xx whose
        /// body carried no gRPC code - that one came from something in front of Nakama.</para>
        /// </remarks>
        static bool IsServerAnswer(ApiResponseException ex) =>
            ex.StatusCode >= 400 && ex.StatusCode < 500 && ex.StatusCode != 408
            && ex.GrpcStatusCode > 0;
    }
}
