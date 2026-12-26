namespace Scripts.UI.Social.Report
{
    using System;

    /// <summary>
    /// A failed <see cref="IReportPlayerClient.ReportAsync"/> call. <see cref="Failure"/> tells the
    /// screen which line to show.
    /// </summary>
    /// <remarks>
    /// <see cref="Exception.Message"/> is a diagnostic for logs (RPC name, status code, server text).
    /// It never reaches the player: the screen shows its own text per <see cref="Failure"/>.
    /// </remarks>
    public sealed class ReportPlayerException : Exception
    {
        /// <param name="failure">The kind of failure.</param>
        /// <param name="message">The diagnostic, for logs.</param>
        public ReportPlayerException(ReportPlayerFailure failure, string message) : this(failure, message, null)
        {
        }

        /// <param name="failure">The kind of failure.</param>
        /// <param name="message">The diagnostic, for logs.</param>
        /// <param name="inner">The underlying failure.</param>
        public ReportPlayerException(ReportPlayerFailure failure, string message, Exception inner) : base(message, inner)
        {
            this.Failure = failure;
        }

        /// <summary>The kind of failure.</summary>
        public ReportPlayerFailure Failure { get; }
    }
}
