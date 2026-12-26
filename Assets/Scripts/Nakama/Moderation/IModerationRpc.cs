using System.Threading;
using Cysharp.Threading.Tasks;

namespace Scripts.Nakama.Moderation
{
    /// <summary>
    /// The RPC seam <see cref="ReportPlayerRpc"/> calls through. Production uses
    /// <see cref="NakamaModerationRpc"/>; tests supply a fake that records each call.
    /// </summary>
    /// <remarks>
    /// The error contract every implementation must keep, because <see cref="ReportPlayerRpc"/>
    /// passes exceptions through untouched:
    /// <list type="bullet">
    /// <item><see cref="ModerationRpcException"/> - the server answered and refused, with a
    /// gRPC code (3 invalid argument, 8 rate limited, 16 unauthenticated).</item>
    /// <item><see cref="System.InvalidOperationException"/> - no session, or the call never got
    /// a usable answer (transport failure, unreachable host, server error).</item>
    /// <item><see cref="System.OperationCanceledException"/> - the caller cancelled.</item>
    /// </list>
    /// </remarks>
    public interface IModerationRpc
    {
        /// <summary>Calls <paramref name="rpcId"/> with a JSON <paramref name="payload"/> and returns the reply payload.</summary>
        UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct);

        /// <summary>The authenticated caller's Nakama user id, or null when not authenticated.</summary>
        string UserId { get; }
    }
}
