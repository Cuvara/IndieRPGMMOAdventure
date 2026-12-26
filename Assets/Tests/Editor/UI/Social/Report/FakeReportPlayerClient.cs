namespace Tests.Editor.UI.Social.Report
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Social.Report;

    /// <summary>
    /// A scripted <see cref="IReportPlayerClient"/> for the report screen tests. Records every
    /// request, and answers with <see cref="ReportId"/> at once, with <see cref="Failure"/>, or
    /// later through <see cref="Hold"/>.
    /// </summary>
    internal sealed class FakeReportPlayerClient : IReportPlayerClient
    {
        /// <summary>Every request received, in order.</summary>
        public readonly List<ReportPlayerRequest> Requests = new List<ReportPlayerRequest>();

        /// <summary>What a call answers with when nothing is held or failing.</summary>
        public string ReportId = "0123456789abcdef0123456789abcdef";

        /// <summary>When set, calls fail with it.</summary>
        public Exception Failure;

        /// <summary>When set, calls wait for it.</summary>
        public UniTaskCompletionSource<string> Hold;

        /// <summary>The token the last call received.</summary>
        public CancellationToken LastToken;

        public string UserId { get; set; }

        public async UniTask<string> ReportAsync(ReportPlayerRequest request, CancellationToken cancellationToken)
        {
            this.Requests.Add(request);
            this.LastToken = cancellationToken;
            if (this.Failure != null) throw this.Failure;

            return this.Hold != null ? await this.Hold.Task : this.ReportId;
        }
    }
}
