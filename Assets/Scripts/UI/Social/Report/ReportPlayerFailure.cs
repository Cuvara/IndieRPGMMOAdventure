namespace Scripts.UI.Social.Report
{
    /// <summary>Why a <see cref="IReportPlayerClient.ReportAsync"/> call failed.</summary>
    public enum ReportPlayerFailure
    {
        /// <summary>The server refused a field (gRPC 3), for example a reason or note that is too long.</summary>
        InvalidArgument,

        /// <summary>The player sent too many reports (gRPC 8: a burst of 3, then one per minute).</summary>
        RateLimited,

        /// <summary>The session is not signed in (gRPC 16).</summary>
        Unauthenticated,

        /// <summary>The call got no answer: no session, transport failure or a server error.</summary>
        Unavailable,
    }
}
