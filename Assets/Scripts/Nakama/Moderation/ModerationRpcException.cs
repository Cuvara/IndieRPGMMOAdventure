using System;

namespace Scripts.Nakama.Moderation
{
    /// <summary>
    /// Thrown when a moderation RPC was refused by the server. Distinguish this from a
    /// transport failure (<see cref="InvalidOperationException"/>): this one means Nakama
    /// answered and said no, so retrying the same request unchanged does not help - except
    /// after a wait for <see cref="RateLimited"/>, or a re-authentication for
    /// <see cref="Unauthenticated"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="Exception.Message"/> is a diagnostic for logs (gRPC code and server text).
    /// <see cref="ServerMessage"/> is the server's own text; for an invalid argument it names
    /// the field ("invalid moderation argument: note"). It is English diagnostic text, not a
    /// localised string: a screen maps <see cref="GrpcCode"/> to its own wording.
    /// </remarks>
    public sealed class ModerationRpcException : Exception
    {
        /// <summary>gRPC INVALID_ARGUMENT: a field is blank, too long, or names the caller.</summary>
        public const int InvalidArgument = 3;

        /// <summary>gRPC RESOURCE_EXHAUSTED: the per-user report budget is spent.</summary>
        public const int RateLimited = 8;

        /// <summary>gRPC UNAUTHENTICATED: no session user, or the session was rejected.</summary>
        public const int Unauthenticated = 16;

        /// <param name="grpcCode">The gRPC status code the server answered with.</param>
        /// <param name="serverMessage">The server's own refusal text; null is stored as empty.</param>
        /// <param name="inner">The underlying failure, usually Nakama's <c>ApiResponseException</c>.</param>
        public ModerationRpcException(int grpcCode, string serverMessage, Exception inner = null)
            : base($"moderation RPC refused (gRPC {grpcCode}): {serverMessage ?? string.Empty}", inner)
        {
            GrpcCode = grpcCode;
            ServerMessage = serverMessage ?? string.Empty;
        }

        /// <summary>
        /// The gRPC status code the server answered with; compare with
        /// <see cref="InvalidArgument"/>, <see cref="RateLimited"/> and
        /// <see cref="Unauthenticated"/>.
        /// </summary>
        public int GrpcCode { get; }

        /// <summary>The server's own refusal text, without RPC name or status codes.</summary>
        public string ServerMessage { get; }
    }
}
