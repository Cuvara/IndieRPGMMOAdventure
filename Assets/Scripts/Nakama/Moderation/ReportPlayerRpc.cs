using System;
using System.Threading;
using Cuvara.Netcode.Json;
using Cysharp.Threading.Tasks;

namespace Scripts.Nakama.Moderation
{
    /// <summary>
    /// The client half of <c>report_player</c>, the one client-callable RPC of the Nakama
    /// <c>moderation</c> module: it files a report about another player for a human to review.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The server is the authority on every rule.</b> It refuses with gRPC 3
    /// (<see cref="ModerationRpcException.InvalidArgument"/>, the message names the field) a
    /// blank or over-long target or reason, an over-long note, channel id or message id, and a
    /// report about the caller themselves; with gRPC 8
    /// (<see cref="ModerationRpcException.RateLimited"/>) once the caller's budget is spent
    /// (a burst of 3, then one per minute); and with gRPC 16
    /// (<see cref="ModerationRpcException.Unauthenticated"/>) without a session user. This class
    /// does not repeat those checks; the <c>Max*Bytes</c> constants exist so a form can stop the
    /// player before sending. The rate limit is checked before the payload, so an invalid
    /// report still spends budget - another reason for the form to validate first.
    /// </para>
    /// <para>
    /// <b>The game is not in the payload.</b> The server files the report under the game of the
    /// caller's session.
    /// </para>
    /// </remarks>
    public sealed class ReportPlayerRpc
    {
        /// <summary>The RPC id; <c>RPCReportPlayer</c> in <c>backend/nakama/moderation/rpc_common.go</c>.</summary>
        public const string RpcId = "report_player";

        /// <summary>Server bound on <c>reason</c>, in UTF-8 bytes (<c>MaxReportReasonLen</c>). Must also be non-blank.</summary>
        public const int MaxReasonBytes = 64;

        /// <summary>Server bound on <c>note</c>, in UTF-8 bytes (<c>MaxReportNoteLen</c>). May be empty.</summary>
        public const int MaxNoteBytes = 500;

        /// <summary>
        /// Server bound on <c>target_user_id</c>, <c>channel_id</c> and <c>message_id</c>, in UTF-8
        /// bytes (<c>MaxReportRefLen</c>). The target must also be non-blank; the other two may be empty.
        /// </summary>
        public const int MaxRefBytes = 128;

        // The request keys: the json tags of reportPlayerRequest in
        // backend/nakama/moderation/rpc_report.go, in its field order.
        const string TargetUserIdKey = "target_user_id";
        const string ReasonKey = "reason";
        const string NoteKey = "note";
        const string ChannelIdKey = "channel_id";
        const string MessageIdKey = "message_id";

        const string ReportIdKey = "report_id";

        readonly IModerationRpc _rpc;

        /// <remarks>
        /// <c>[Inject]</c> is load-bearing: with two public constructors VContainer takes the one
        /// with the most parameters, and <see cref="IModerationRpc"/> is not registered.
        /// </remarks>
        [VContainer.Inject]
        public ReportPlayerRpc(NakamaSessionService nakama)
            : this(new NakamaModerationRpc(nakama))
        {
        }

        /// <param name="rpc">The RPC seam; tests pass a fake.</param>
        public ReportPlayerRpc(IModerationRpc rpc)
        {
            _rpc = rpc ?? throw new ArgumentNullException(nameof(rpc));
        }

        /// <summary>The authenticated caller's Nakama user id, or null when not authenticated.</summary>
        public string UserId => _rpc.UserId;

        /// <summary>
        /// The request JSON: all five keys, always present, in the server struct's order. A null
        /// value is written as an empty string, which the server's decoder treats exactly like an
        /// absent key.
        /// </summary>
        /// <remarks>
        /// Built with <see cref="JsonBuilder"/> rather than concatenated, because the note and the
        /// reason are free text: quotes, backslashes and control characters are escaped, and
        /// everything else (including non-ASCII) is written as is, which Go's
        /// <c>encoding/json</c> decodes to the same string.
        /// </remarks>
        public static string BuildPayload(string targetUserId, string reason, string note, string channelId, string messageId)
        {
            return new JsonBuilder()
                .BeginObject()
                .String(TargetUserIdKey, targetUserId)
                .String(ReasonKey, reason)
                .String(NoteKey, note)
                .String(ChannelIdKey, channelId)
                .String(MessageIdKey, messageId)
                .EndObject()
                .ToString();
        }

        /// <summary>
        /// Files a report about <paramref name="targetUserId"/> and returns the server's
        /// <c>report_id</c> (32 hex characters).
        /// </summary>
        /// <param name="targetUserId">The reported player's Nakama user id.</param>
        /// <param name="reason">A reason id, such as <c>"spam"</c>; non-blank, at most <see cref="MaxReasonBytes"/>.</param>
        /// <param name="note">The player's free text; may be null or empty, at most <see cref="MaxNoteBytes"/>.</param>
        /// <param name="channelId">The chat channel the report is about; may be null or empty.</param>
        /// <param name="messageId">The chat message the report is about; may be null or empty.</param>
        /// <param name="ct">Cancels the call; a cancel surfaces as <see cref="OperationCanceledException"/>.</param>
        /// <exception cref="ModerationRpcException">The server refused; see <see cref="ModerationRpcException.GrpcCode"/>.</exception>
        /// <exception cref="InvalidOperationException">
        /// No session, a transport or server failure, or a reply without a <c>report_id</c>. The
        /// report may or may not be stored; a retry at worst files a duplicate.
        /// </exception>
        public async UniTask<string> ReportPlayerAsync(
            string targetUserId,
            string reason,
            string note,
            string channelId,
            string messageId,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            string payload = BuildPayload(targetUserId, reason, note, channelId, messageId);
            string json = await _rpc.CallAsync(RpcId, payload, ct);
            return ParseReportId(json);
        }

        static string ParseReportId(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                throw new InvalidOperationException($"Nakama RPC '{RpcId}' returned an empty payload.");
            }

            JsonValue root;
            try
            {
                root = JsonParser.Parse(json);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Nakama RPC '{RpcId}' returned a payload that is not JSON: {json}", ex);
            }

            string reportId = root.GetString(ReportIdKey);
            if (string.IsNullOrEmpty(reportId))
            {
                throw new InvalidOperationException($"Nakama RPC '{RpcId}' returned no {ReportIdKey}: {json}");
            }
            return reportId;
        }
    }
}
