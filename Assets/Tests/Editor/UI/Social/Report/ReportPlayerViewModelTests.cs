namespace Tests.Editor.UI.Social.Report
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Social.Report;

    /// <summary>
    /// <see cref="ReportPlayerViewModel"/> over a <see cref="FakeReportPlayerClient"/>: a valid
    /// submit calls the seam once with the exact payload, invalid input never calls it, and
    /// refusal and failure are shown as their own lines.
    /// </summary>
    /// <remarks>
    /// The screen opens through <see cref="ReportPlayerViewModel.OpenAsync"/> with a test-owned
    /// <see cref="ScreenSubscriptions"/> and token standing for the navigator's, and
    /// <see cref="ReportPlayerViewModel.PopScreen"/> is replaced, so no navigator is needed. The
    /// synchronization context is cleared so completions resume inline, on the test thread.
    /// </remarks>
    public sealed class ReportPlayerViewModelTests
    {
        private const string Me = "user-me";
        private const string Target = "user-target";

        private SynchronizationContext saved;
        private FakeReportPlayerClient client;
        private ReportPlayerViewModel viewModel;
        private ScreenSubscriptions subscriptions;
        private CancellationTokenSource lifetime;
        private int pops;
        private List<string> logs;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.client = new FakeReportPlayerClient { UserId = Me };
            this.viewModel = new ReportPlayerViewModel(this.client);
            this.subscriptions = new ScreenSubscriptions();
            this.lifetime = new CancellationTokenSource();
            this.pops = 0;
            this.logs = new List<string>();
            this.viewModel.Log = this.logs.Add;
            this.viewModel.PopScreen = () =>
            {
                this.pops++;
                return UniTask.CompletedTask;
            };
        }

        [TearDown]
        public void TearDown()
        {
            this.subscriptions.Dispose();
            this.lifetime.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        // ---- The request type and the reason list ----

        [Test]
        public void Request_NeedsATarget()
        {
            Assert.Throws<ArgumentException>(() => new ReportPlayerRequest(null));
            Assert.Throws<ArgumentException>(() => new ReportPlayerRequest("  "));

            var request = new ReportPlayerRequest(Target);
            Assert.That(request.TargetDisplayName, Is.Empty);
            Assert.That(request.Reason, Is.Empty);
            Assert.That(request.Note, Is.Empty);
            Assert.That(request.ChannelId, Is.Empty);
            Assert.That(request.MessageId, Is.Empty);
        }

        [Test]
        public void Reasons_AreTheFixedWireList_BehindAPlaceholder()
        {
            Assert.That(
                ReportReasons.All.Select(r => r.Id),
                Is.EqualTo(new[] { "spam", "harassment", "cheating", "offensive_name", "other" }));
            Assert.That(this.viewModel.ReasonChoices[0], Is.EqualTo(ReportReasons.PlaceholderLabel));
            Assert.That(this.viewModel.ReasonChoices.Count, Is.EqualTo(ReportReasons.All.Count + 1));
            Assert.That(ReportReasons.FindByLabel(ReportReasons.PlaceholderLabel), Is.Null);
            Assert.That(ReportReasons.All.All(r => System.Text.Encoding.UTF8.GetByteCount(r.Id) <= ReportPlayerViewModel.MaxReasonBytes), Is.True);
        }

        // ---- Opening ----

        [Test]
        public void Open_ShowsTheTarget_WithNothingChosen_AndSubmitDisabled()
        {
            this.Open(new ReportPlayerRequest(Target, "  Target Name "));

            Assert.That(this.viewModel.TargetLabel, Is.EqualTo("Target Name"));
            Assert.That(this.viewModel.HasMessage, Is.False);
            Assert.That(this.viewModel.SelectedReason, Is.EqualTo(ReportReasons.PlaceholderLabel));
            Assert.That(this.viewModel.Note, Is.Empty);
            Assert.That(this.viewModel.ShowForm, Is.True);
            Assert.That(this.viewModel.Succeeded, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.ValidationError, Is.EqualTo(ReportPlayerViewModel.NoReasonText));
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
            Assert.That(this.client.Requests, Is.Empty, "opening files nothing");
        }

        [Test]
        public void Open_WithoutADisplayName_ShowsTheUserId_AndAMessageMarker()
        {
            this.Open(new ReportPlayerRequest(Target, channelId: "chan-1", messageId: "msg-1"));

            Assert.That(this.viewModel.TargetLabel, Is.EqualTo(Target));
            Assert.That(this.viewModel.HasMessage, Is.True);
        }

        // ---- Submit calls the seam exactly once with the right payload ----

        [Test]
        public void Submit_CallsTheSeamOnce_WithTargetReasonNoteChannelAndMessage()
        {
            this.Open(new ReportPlayerRequest(Target, "Target Name", channelId: "chan-1", messageId: "msg-1"));
            this.viewModel.SelectedReason = ReportReasons.All.First(r => r.Id == ReportReasons.Harassment).Label;
            this.viewModel.Note = "  said something awful \n";

            Assert.That(this.viewModel.Submit.CanExecute, Is.True);
            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests.Count, Is.EqualTo(1));
            var sent = this.client.Requests[0];
            Assert.That(sent.TargetUserId, Is.EqualTo(Target));
            Assert.That(sent.TargetDisplayName, Is.EqualTo("Target Name"));
            Assert.That(sent.Reason, Is.EqualTo("harassment"));
            Assert.That(sent.Note, Is.EqualTo("said something awful"), "the note is sent trimmed");
            Assert.That(sent.ChannelId, Is.EqualTo("chan-1"));
            Assert.That(sent.MessageId, Is.EqualTo("msg-1"));
            Assert.That(this.client.LastToken.CanBeCanceled, Is.True, "the call runs on the screen's session token");
        }

        [TestCase("Spam", "spam")]
        [TestCase("Harassment or abuse", "harassment")]
        [TestCase("Cheating", "cheating")]
        [TestCase("Offensive name", "offensive_name")]
        [TestCase("Other", "other")]
        public void Submit_SendsTheWireIdOfTheChosenLabel(string label, string wire)
        {
            this.Open(new ReportPlayerRequest(Target));
            this.viewModel.SelectedReason = label;

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests.Single().Reason, Is.EqualTo(wire));
        }

        [Test]
        public void Submit_WithABlankNote_SendsAnEmptyNote()
        {
            this.OpenReady();
            this.viewModel.Note = "   ";

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests.Single().Note, Is.Empty);
        }

        [Test]
        public void Submit_OnSuccess_ShowsTheResult_KeepsTheServersReportId_AndStopsFurtherSubmits()
        {
            this.client.ReportId = "report-42";
            this.OpenReady();

            this.Run(this.viewModel.Submit);

            Assert.That(this.viewModel.Succeeded, Is.True);
            Assert.That(this.viewModel.ShowForm, Is.False);
            Assert.That(this.viewModel.ResultText, Is.EqualTo(ReportPlayerViewModel.SuccessText));
            Assert.That(this.viewModel.ReportId, Is.EqualTo("report-42"));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);

            this.Run(this.viewModel.Submit);
            Assert.That(this.client.Requests.Count, Is.EqualTo(1), "an accepted report is never filed twice");
        }

        [Test]
        public void Submit_WhileACallIsInFlight_IsDisabled_AndFilesOnlyOneReport()
        {
            this.client.Hold = new UniTaskCompletionSource<string>();
            this.OpenReady();

            this.viewModel.Submit.ExecuteAsync(CancellationToken.None).Forget();

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
            this.Run(this.viewModel.Submit);
            Assert.That(this.client.Requests.Count, Is.EqualTo(1));

            this.client.Hold.TrySetResult("report-1");

            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Succeeded, Is.True);
            Assert.That(this.client.Requests.Count, Is.EqualTo(1));
        }

        // ---- Invalid input never calls the seam ----

        [Test]
        public void Submit_WithNoReason_CallsNothing()
        {
            this.Open(new ReportPlayerRequest(Target));
            this.viewModel.Note = "a note without a reason";

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests, Is.Empty);
            Assert.That(this.viewModel.ValidationError, Is.EqualTo(ReportPlayerViewModel.NoReasonText));
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
        }

        [Test]
        public void Submit_BecomesEnabled_OnlyOnceAReasonIsChosen_AndDisabledAgainWhenCleared()
        {
            this.Open(new ReportPlayerRequest(Target));
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);

            this.viewModel.SelectedReason = "Spam";
            Assert.That(this.viewModel.Submit.CanExecute, Is.True);
            Assert.That(this.viewModel.HasValidationError, Is.False);

            this.viewModel.SelectedReason = ReportReasons.PlaceholderLabel;
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
            Assert.That(this.viewModel.HasValidationError, Is.True);

            this.viewModel.SelectedReason = "not a reason";
            Assert.That(this.viewModel.Submit.CanExecute, Is.False, "an unknown label is no reason");
            this.Run(this.viewModel.Submit);
            Assert.That(this.client.Requests, Is.Empty);
        }

        [Test]
        public void Submit_WithANoteOverTheServerBound_CallsNothing()
        {
            this.OpenReady();
            this.viewModel.Note = new string('x', ReportPlayerViewModel.MaxNoteBytes + 1);

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests, Is.Empty);
            Assert.That(this.viewModel.ValidationError, Is.EqualTo(ReportPlayerViewModel.NoteTooLongText));
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
        }

        [Test]
        public void Submit_CountsNoteBytes_NotCharacters()
        {
            this.OpenReady();

            // 251 two-byte characters are 502 bytes: over the bound with only 251 characters.
            this.viewModel.Note = new string('\u00e9', 251);
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
            Assert.That(this.viewModel.ValidationError, Is.EqualTo(ReportPlayerViewModel.NoteTooLongText));

            // 250 of them are exactly 500 bytes: accepted.
            this.viewModel.Note = new string('\u00e9', 250);
            Assert.That(this.viewModel.Submit.CanExecute, Is.True);
            Assert.That(this.viewModel.NoteCounter, Is.EqualTo("500/500"));
        }

        [Test]
        public void Submit_WithANoteAtTheServerBound_IsSent()
        {
            this.OpenReady();
            this.viewModel.Note = new string('x', ReportPlayerViewModel.MaxNoteBytes);

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests.Count, Is.EqualTo(1));
            Assert.That(this.client.Requests[0].Note.Length, Is.EqualTo(ReportPlayerViewModel.MaxNoteBytes));
        }

        [Test]
        public void Submit_WithAnIdOverTheServerBound_CallsNothing()
        {
            var tooLong = new string('i', ReportPlayerViewModel.MaxIdBytes + 1);

            foreach (var request in new[]
            {
                new ReportPlayerRequest(tooLong),
                new ReportPlayerRequest(Target, channelId: tooLong, messageId: "m"),
                new ReportPlayerRequest(Target, channelId: "c", messageId: tooLong),
            })
            {
                this.Open(request);
                this.viewModel.SelectedReason = "Spam";

                Assert.That(this.viewModel.ValidationError, Is.EqualTo(ReportPlayerViewModel.IdTooLongText));
                this.Run(this.viewModel.Submit);
            }

            Assert.That(this.client.Requests, Is.Empty);
        }

        [Test]
        public void Submit_ReportingYourself_CallsNothing()
        {
            this.Open(new ReportPlayerRequest(Me));
            this.viewModel.SelectedReason = "Spam";

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests, Is.Empty);
            Assert.That(this.viewModel.ValidationError, Is.EqualTo(ReportPlayerViewModel.SelfReportText));
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
        }

        [Test]
        public void Validate_MirrorsTheServerBounds()
        {
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(Target, reason: "spam"), Me), Is.Empty);
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(Target, reason: " "), Me), Is.EqualTo(ReportPlayerViewModel.NoReasonText));
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(Target, reason: new string('r', 65)), Me), Is.EqualTo(ReportPlayerViewModel.ReasonTooLongText));
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(Target, reason: new string('r', 64)), Me), Is.Empty);
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(new string('t', 129), reason: "spam"), Me), Is.EqualTo(ReportPlayerViewModel.IdTooLongText));
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(new string('t', 128), reason: "spam"), Me), Is.Empty);
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(Me, reason: "spam"), Me), Is.EqualTo(ReportPlayerViewModel.SelfReportText));
            Assert.That(ReportPlayerViewModel.Validate(new ReportPlayerRequest(Me, reason: "spam"), null), Is.Empty, "before sign-in there is no own id to compare");
        }

        // ---- Refusal and failure are shown ----

        [TestCase(ReportPlayerFailure.InvalidArgument, ReportPlayerViewModel.InvalidArgumentText)]
        [TestCase(ReportPlayerFailure.RateLimited, ReportPlayerViewModel.RateLimitedText)]
        [TestCase(ReportPlayerFailure.Unauthenticated, ReportPlayerViewModel.UnauthenticatedText)]
        [TestCase(ReportPlayerFailure.Unavailable, ReportPlayerViewModel.UnavailableText)]
        public void Failure_ShowsItsOwnLine_AndKeepsTheDiagnosticOffTheScreen(ReportPlayerFailure failure, string expected)
        {
            this.client.Failure = new ReportPlayerException(failure, "report_player: code 99 secret-diagnostic");
            this.OpenReady();

            this.Run(this.viewModel.Submit);

            Assert.That(this.viewModel.Error, Is.EqualTo(expected));
            Assert.That(this.viewModel.HasError, Is.True);
            Assert.That(this.viewModel.Error, Does.Not.Contain("secret-diagnostic"));
            Assert.That(this.logs.Single(), Does.Contain("secret-diagnostic"), "the diagnostic goes to the log");
            Assert.That(this.viewModel.Succeeded, Is.False);
            Assert.That(this.viewModel.ShowForm, Is.True, "the form stays so the player can retry");
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Submit.CanExecute, Is.True);
        }

        [Test]
        public void Failure_OfAnyOtherKind_ShowsTheUnavailableLine()
        {
            this.client.Failure = new InvalidOperationException("socket exploded");
            this.OpenReady();

            this.Run(this.viewModel.Submit);

            Assert.That(this.viewModel.Error, Is.EqualTo(ReportPlayerViewModel.UnavailableText));
            Assert.That(this.viewModel.Error, Does.Not.Contain("socket"));
        }

        [Test]
        public void Retry_AfterAFailure_CallsAgain_AndClearsTheError()
        {
            this.client.Failure = new ReportPlayerException(ReportPlayerFailure.Unavailable, "down");
            this.OpenReady();
            this.Run(this.viewModel.Submit);
            Assert.That(this.viewModel.HasError, Is.True);

            this.client.Failure = null;
            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests.Count, Is.EqualTo(2));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Succeeded, Is.True);
        }

        [Test]
        public void Retry_ClearsThePreviousError_WhileTheCallIsInFlight()
        {
            this.client.Failure = new ReportPlayerException(ReportPlayerFailure.Unavailable, "down");
            this.OpenReady();
            this.Run(this.viewModel.Submit);
            Assert.That(this.viewModel.HasError, Is.True);

            this.client.Failure = null;
            this.client.Hold = new UniTaskCompletionSource<string>();
            this.viewModel.Submit.ExecuteAsync(CancellationToken.None).Forget();

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Error, Is.Empty, "the old failure is gone once the retry begins");
            Assert.That(this.viewModel.HasError, Is.False);

            this.client.Hold.TrySetResult("report-2");
            Assert.That(this.viewModel.Succeeded, Is.True);
        }

        [Test]
        public void DescribeError_NullIsEmpty()
        {
            Assert.That(ReportPlayerViewModel.DescribeError(null), Is.Empty);
        }

        // ---- Closing ----

        [Test]
        public void Cancel_ClosesTheScreen_AndCallsNothing()
        {
            this.OpenReady();

            this.viewModel.Cancel.Execute();

            Assert.That(this.pops, Is.EqualTo(1));
            Assert.That(this.client.Requests, Is.Empty);
        }

        [Test]
        public void ClosingTheScreen_CancelsThePendingCall_AndDropsItsAnswer()
        {
            this.client.Hold = new UniTaskCompletionSource<string>();
            this.OpenReady();
            this.viewModel.Submit.ExecuteAsync(CancellationToken.None).Forget();
            Assert.That(this.viewModel.Busy, Is.True);

            this.subscriptions.Dispose();

            Assert.That(this.client.LastToken.IsCancellationRequested, Is.True);
            Assert.That(this.viewModel.Busy, Is.False);

            this.client.Hold.TrySetResult("late");

            Assert.That(this.viewModel.Succeeded, Is.False, "a late answer is not shown");
            Assert.That(this.viewModel.ReportId, Is.Empty);
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
        }

        [Test]
        public void AfterTheScreenClosed_SubmitCallsNothing()
        {
            this.OpenReady();
            this.subscriptions.Dispose();

            this.Run(this.viewModel.Submit);

            Assert.That(this.client.Requests, Is.Empty);
        }

        [Test]
        public void CancellingTheLifetime_CancelsThePendingCall()
        {
            this.client.Hold = new UniTaskCompletionSource<string>();
            this.OpenReady();
            this.viewModel.Submit.ExecuteAsync(CancellationToken.None).Forget();

            this.lifetime.Cancel();

            Assert.That(this.client.LastToken.IsCancellationRequested, Is.True);
            this.client.Hold.TrySetResult("late");
            Assert.That(this.viewModel.Succeeded, Is.False);
        }

        [Test]
        public void Reopening_ResetsTheForm()
        {
            this.client.Failure = new ReportPlayerException(ReportPlayerFailure.RateLimited, "slow down");
            this.OpenReady();
            this.viewModel.Note = "old note";
            this.Run(this.viewModel.Submit);
            Assert.That(this.viewModel.HasError, Is.True);

            this.subscriptions.Dispose();
            this.subscriptions = new ScreenSubscriptions();
            this.Open(new ReportPlayerRequest("user-other", "Other Name"));

            Assert.That(this.viewModel.TargetLabel, Is.EqualTo("Other Name"));
            Assert.That(this.viewModel.SelectedReason, Is.EqualTo(ReportReasons.PlaceholderLabel));
            Assert.That(this.viewModel.Note, Is.Empty);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Succeeded, Is.False);
            Assert.That(this.viewModel.ShowForm, Is.True);
            Assert.That(this.viewModel.Submit.CanExecute, Is.False);
        }

        // ---- Helpers ----

        private void Open(ReportPlayerRequest target)
        {
            this.viewModel.OpenAsync(target, this.subscriptions, this.lifetime.Token).Forget();
        }

        /// <summary>Opens on <see cref="Target"/> with a reason chosen, so Submit is enabled.</summary>
        private void OpenReady()
        {
            this.Open(new ReportPlayerRequest(Target, "Target Name", channelId: "chan-1", messageId: "msg-1"));
            this.viewModel.SelectedReason = "Spam";
            Assert.That(this.viewModel.Submit.CanExecute, Is.True);
        }

        private void Run(AsyncUICommand command)
        {
            command.ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }
}
