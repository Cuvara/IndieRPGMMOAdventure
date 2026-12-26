namespace Scripts.UI.Social.Report
{
    using System;

    /// <summary>
    /// One report of another player, as the report screen hands it to <see cref="IReportPlayerClient"/>.
    /// Immutable. The same type also carries the screen's input: the caller pushes the screen with a
    /// request that names the target (and the chat message, if any) and leaves
    /// <see cref="Reason"/> and <see cref="Note"/> empty; the screen sends a copy that has them.
    /// </summary>
    /// <remarks>
    /// The constructor checks only that the target exists. The server's length bounds are checked by
    /// <see cref="ReportPlayerViewModel.Validate"/>, so an over-long value is a validation message
    /// on the screen, not an exception at the call site. The game is not part of the request: the
    /// server takes it from the session.
    /// </remarks>
    public sealed class ReportPlayerRequest
    {
        /// <param name="targetUserId">The reported player's user id. Required.</param>
        /// <param name="targetDisplayName">The name the screen shows for the target; empty shows the id.</param>
        /// <param name="reason">The reason id (see <see cref="ReportReasons"/>); empty on the request that opens the screen.</param>
        /// <param name="note">The player's free text; empty when there is none.</param>
        /// <param name="channelId">The chat channel the reported message was sent in; empty when not about a message.</param>
        /// <param name="messageId">The reported chat message; empty when not about a message.</param>
        public ReportPlayerRequest(
            string targetUserId,
            string targetDisplayName = null,
            string reason = null,
            string note = null,
            string channelId = null,
            string messageId = null)
        {
            if (string.IsNullOrWhiteSpace(targetUserId))
            {
                throw new ArgumentException("A report needs the reported player's user id.", nameof(targetUserId));
            }

            this.TargetUserId = targetUserId;
            this.TargetDisplayName = targetDisplayName ?? string.Empty;
            this.Reason = reason ?? string.Empty;
            this.Note = note ?? string.Empty;
            this.ChannelId = channelId ?? string.Empty;
            this.MessageId = messageId ?? string.Empty;
        }

        /// <summary>The reported player's user id.</summary>
        public string TargetUserId { get; }

        /// <summary>The name the screen shows for the target, or empty.</summary>
        public string TargetDisplayName { get; }

        /// <summary>The reason id, one of <see cref="ReportReasons"/>, or empty before one is chosen.</summary>
        public string Reason { get; }

        /// <summary>The player's free text, or empty.</summary>
        public string Note { get; }

        /// <summary>The chat channel of the reported message, or empty.</summary>
        public string ChannelId { get; }

        /// <summary>The reported chat message, or empty.</summary>
        public string MessageId { get; }

        /// <summary>A copy of this request with <paramref name="reason"/> and <paramref name="note"/> set.</summary>
        public ReportPlayerRequest With(string reason, string note)
        {
            return new ReportPlayerRequest(
                this.TargetUserId,
                this.TargetDisplayName,
                reason,
                note,
                this.ChannelId,
                this.MessageId);
        }
    }
}
