namespace Scripts.UI.Social.Report
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;

    /// <summary>
    /// The report screen's seam to the server's report call: who the player is and the one call
    /// that files a report. <see cref="ReportPlayerViewModel"/> talks only to this.
    /// </summary>
    /// <remarks>
    /// <para>The UI assembly does not reference the Nakama assembly, so the screen cannot see the
    /// <c>report_player</c> RPC. The DI layer supplies an adapter over it; EditMode tests supply a fake.</para>
    /// <para><b>Failures.</b> A call the server refused or that never got an answer throws
    /// <see cref="ReportPlayerException"/> with the matching <see cref="ReportPlayerFailure"/>. A
    /// cancelled call throws <see cref="OperationCanceledException"/>. Any other exception is shown as
    /// <see cref="ReportPlayerFailure.Unavailable"/>.</para>
    /// </remarks>
    public interface IReportPlayerClient
    {
        /// <summary>The signed-in player's user id, or null before sign-in. The screen refuses to report that id.</summary>
        string UserId { get; }

        /// <summary>Files <paramref name="request"/> and returns the server's report id.</summary>
        UniTask<string> ReportAsync(ReportPlayerRequest request, CancellationToken cancellationToken);
    }
}
