namespace Scripts.DI.Moderation
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.Nakama.Moderation;
    using Scripts.UI.Social.Report;

    /// <summary>
    /// The report screen's <see cref="IReportPlayerClient"/> over <see cref="ReportPlayerRpc"/>, the
    /// client half of the Nakama <c>report_player</c> RPC. The UI assembly cannot see the Nakama
    /// assembly, so the DI layer joins the two here.
    /// </summary>
    /// <remarks>
    /// <para>The request goes out unchanged: target user id, reason id, note, channel id and
    /// message id, in that order (<see cref="ReportPlayerRpc.BuildPayload"/>). The returned string
    /// is the server's <c>report_id</c>.</para>
    /// <para>Failure mapping (<see cref="Map"/>):
    /// <see cref="ModerationRpcException"/> with gRPC 3, 8 or 16 becomes
    /// <see cref="ReportPlayerFailure.InvalidArgument"/>, <see cref="ReportPlayerFailure.RateLimited"/>
    /// or <see cref="ReportPlayerFailure.Unauthenticated"/>. Any other gRPC code, and an
    /// <see cref="InvalidOperationException"/> (no session, an outage, a 5xx, a reply without a
    /// <c>report_id</c>), becomes <see cref="ReportPlayerFailure.Unavailable"/>. An
    /// <see cref="OperationCanceledException"/> passes through unchanged, so closing the screen is a
    /// cancel and not a failure line. Any other exception also passes through; the screen shows it as
    /// <see cref="ReportPlayerFailure.Unavailable"/>.</para>
    /// </remarks>
    public sealed class NakamaReportPlayerClient : IReportPlayerClient
    {
        private readonly ReportPlayerRpc rpc;

        /// <param name="rpc">The <c>report_player</c> caller.</param>
        public NakamaReportPlayerClient(ReportPlayerRpc rpc)
        {
            this.rpc = rpc ?? throw new ArgumentNullException(nameof(rpc));
        }

        /// <inheritdoc />
        public string UserId => this.rpc.UserId;

        /// <inheritdoc />
        public async UniTask<string> ReportAsync(ReportPlayerRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            try
            {
                return await this.rpc.ReportPlayerAsync(
                    request.TargetUserId,
                    request.Reason,
                    request.Note,
                    request.ChannelId,
                    request.MessageId,
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (Map(exception) is ReportPlayerException mapped)
            {
                throw mapped;
            }
        }

        /// <summary>
        /// The <see cref="ReportPlayerException"/> for <paramref name="exception"/>, or null when it
        /// is not a failure this adapter maps (a cancel, or an unexpected exception type).
        /// </summary>
        /// <remarks>Public and static so the mapping is testable without a Nakama session.</remarks>
        public static ReportPlayerException Map(Exception exception)
        {
            switch (exception)
            {
                case null:
                case OperationCanceledException _:
                    return null;
                case ModerationRpcException refusal:
                    return new ReportPlayerException(ToFailure(refusal.GrpcCode), refusal.Message, refusal);
                case InvalidOperationException unreachable:
                    return new ReportPlayerException(ReportPlayerFailure.Unavailable, unreachable.Message, unreachable);
                default:
                    return null;
            }
        }

        /// <summary>The screen's failure kind for a moderation refusal's gRPC code.</summary>
        public static ReportPlayerFailure ToFailure(int grpcCode)
        {
            switch (grpcCode)
            {
                case ModerationRpcException.InvalidArgument: return ReportPlayerFailure.InvalidArgument;
                case ModerationRpcException.RateLimited: return ReportPlayerFailure.RateLimited;
                case ModerationRpcException.Unauthenticated: return ReportPlayerFailure.Unauthenticated;
                default: return ReportPlayerFailure.Unavailable;
            }
        }
    }
}
