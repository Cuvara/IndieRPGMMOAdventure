namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>
    /// <see cref="MatchmakingViewModel"/> over a <see cref="FakeMatchmakingClient"/>: queue and
    /// cancel call the seam, the status line and the buttons follow the client's ticket state,
    /// every failure kind and every server notice has its own line, and closing the screen
    /// unsubscribes and cancels.
    /// </summary>
    /// <remarks>
    /// The screen opens through <see cref="MatchmakingViewModel.OpenAsync"/> with a test-owned
    /// <see cref="ScreenSubscriptions"/> and token standing for the navigator's, and
    /// <see cref="MatchmakingViewModel.PopScreen"/> is replaced, so no navigator is needed. The
    /// synchronization context is cleared so completions resume inline, on the test thread.
    /// </remarks>
    public sealed class MatchmakingViewModelTests
    {
        private const string Dungeon = "dungeon_01";

        private SynchronizationContext saved;
        private FakeMatchmakingClient client;
        private FakeMatchmakingContentCatalog catalog;
        private MatchmakingViewModel viewModel;
        private ScreenSubscriptions subscriptions;
        private CancellationTokenSource lifetime;
        private int pops;
        private List<string> logs;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.client = new FakeMatchmakingClient();
            this.catalog = new FakeMatchmakingContentCatalog(Dungeon, "arena_01");
            this.viewModel = new MatchmakingViewModel(this.client, this.catalog);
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

        // ---- Construction ----

        [Test]
        public void Constructor_RejectsMissingSeams()
        {
            Assert.Throws<ArgumentNullException>(() => new MatchmakingViewModel(null, this.catalog));
            Assert.Throws<ArgumentNullException>(() => new MatchmakingViewModel(this.client, null));
        }

        // ---- Opening and the content catalog ----

        [Test]
        public void Open_PrefillsTheContentFieldFromTheFirstCatalogId()
        {
            this.Open();

            Assert.That(this.viewModel.ContentId, Is.EqualTo(Dungeon));
            Assert.That(this.viewModel.HasKnownContent, Is.True);
            Assert.That(this.viewModel.KnownContent, Does.Contain(Dungeon).And.Contain("arena_01"));
            Assert.That(this.client.Queued, Is.Empty, "opening queues nothing");
        }

        [Test]
        public void Open_SkipsBlankCatalogIds_AndTrimsTheFirstOne()
        {
            this.catalog.ContentIds = new[] { "  ", null, "  raid_01 ", "arena_01" };
            this.viewModel = new MatchmakingViewModel(this.client, this.catalog);

            this.Open();

            Assert.That(this.viewModel.ContentId, Is.EqualTo("raid_01"));
        }

        [Test]
        public void Open_WithAnEmptyCatalog_ShowsMessage_DisablesQueue_AndSendsNoCall()
        {
            this.catalog.ContentIds = new string[0];
            this.viewModel = new MatchmakingViewModel(this.client, this.catalog);

            this.Open();

            Assert.That(this.viewModel.ContentId, Is.Empty);
            Assert.That(this.viewModel.HasKnownContent, Is.False);
            Assert.That(this.viewModel.KnownContent, Is.Empty);
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);

            this.viewModel.ContentId = "typed_01";

            Assert.That(this.viewModel.ContentId, Is.Empty);
            Assert.That(this.viewModel.HasNoContent, Is.True);
            Assert.That(this.viewModel.ContentMessage, Is.EqualTo(MatchmakingViewModel.NoContentText));
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
            this.Run(this.viewModel.Queue);
            Assert.That(this.client.Queued, Is.Empty);
        }

        [Test]
        public void Open_WithANullCatalogList_IsTreatedAsEmpty()
        {
            this.catalog.ContentIds = null;
            this.viewModel = new MatchmakingViewModel(this.client, this.catalog);

            this.Open();

            Assert.That(this.viewModel.ContentId, Is.Empty);
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
        }

        [Test]
        public void Open_WhenIdle_ShowsIdleStatus_QueueEnabled_CancelDisabled()
        {
            this.Open();

            Assert.That(this.viewModel.TicketState, Is.EqualTo(MatchmakingState.Idle));
            Assert.That(this.viewModel.IsIdle, Is.True);
            Assert.That(this.viewModel.IsQueued, Is.False);
            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.IdleText));
            Assert.That(this.viewModel.Queue.CanExecute, Is.True);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.viewModel.HasNotice, Is.False);
        }

        [Test]
        public void Open_WhenAlreadyQueued_ShowsTheTicket_AndOnlyCancelIsEnabled()
        {
            this.client.SetQueued("raid_07");

            this.Open();

            Assert.That(this.viewModel.IsQueued, Is.True);
            Assert.That(this.viewModel.StatusText, Does.Contain("raid_07"));
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.True);
        }

        [Test]
        public void Reopen_ResetsTheFormAndTheLines_AndDoesNotSubscribeTwice()
        {
            this.Open();
            this.viewModel.ContentId = "typed_01";
            this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.TimedOut, MatchTimeoutReasons.Expired));
            Assert.That(this.viewModel.HasNotice, Is.True);

            this.Open();

            Assert.That(this.viewModel.ContentId, Is.EqualTo(Dungeon));
            Assert.That(this.viewModel.HasNotice, Is.False);
            Assert.That(this.client.ChangedSubscribers, Is.EqualTo(1));
            Assert.That(this.client.NoticeSubscribers, Is.EqualTo(1));
        }

        // ---- Availability ----

        [Test]
        public void WhenTheClientIsNotAvailable_ShowsOffline_AndQueueIsDisabled_UntilItComesBack()
        {
            this.client.IsAvailable = false;
            this.Open();

            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.OfflineText));
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);

            this.client.IsAvailable = true;
            this.client.RaiseChanged();

            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.IdleText));
            Assert.That(this.viewModel.Queue.CanExecute, Is.True);
        }

        [Test]
        public void Queue_WhenTheClientIsNotAvailable_CallsNothing()
        {
            this.client.IsAvailable = false;
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.client.Queued, Is.Empty);
        }

        // ---- Queue ----

        [Test]
        public void Queue_CallsTheSeamOnce_WithTheTrimmedContentId()
        {
            this.Open();
            this.viewModel.ContentId = "  arena_01 ";

            this.Run(this.viewModel.Queue);

            Assert.That(this.client.Queued, Is.EqualTo(new[] { "arena_01" }));
            Assert.That(this.client.LastToken.CanBeCanceled, Is.True, "the call runs on the screen's session token");
        }

        [Test]
        public void Queue_OnSuccess_ShowsTheQueuedTicket_ContentAndTimeQueued_AndSwapsTheButtons()
        {
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.TicketState, Is.EqualTo(MatchmakingState.Queued));
            Assert.That(this.viewModel.IsQueued, Is.True);
            Assert.That(this.viewModel.IsIdle, Is.False);
            Assert.That(this.viewModel.StatusText, Is.EqualTo("Queued for dungeon_01 since 12:30:05 UTC."));
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.True);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.HasError, Is.False);
        }

        [Test]
        public void Queue_ShowsALocalQueueTimeAsUtc()
        {
            this.client.QueuedAtUtc = new DateTime(2026, 12, 25, 12, 30, 5, DateTimeKind.Utc).ToLocalTime();
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.StatusText, Does.Contain("12:30:05 UTC"));
        }

        [Test]
        public void Queue_WhileACallIsInFlight_IsBusy_BothButtonsDisabled_AndQueuesOnlyOnce()
        {
            this.client.QueueHold = new UniTaskCompletionSource();
            this.Open();

            this.viewModel.Queue.ExecuteAsync(CancellationToken.None).Forget();

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.False);
            this.Run(this.viewModel.Queue);
            Assert.That(this.client.Queued.Count, Is.EqualTo(1), "a second queue during the call is dropped");

            this.client.QueueHold.TrySetResult();

            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.IsQueued, Is.True);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.True);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("unknown_probe")]
        [TestCase("DUNGEON_01")]
        public void Selection_OutsideTheCatalog_IsIgnored_AndCannotReachTheClient(string unknown)
        {
            this.Open();
            this.viewModel.ContentId = unknown;

            Assert.That(this.viewModel.ContentId, Is.EqualTo(Dungeon));
            Assert.That(this.viewModel.ContentIds, Is.EqualTo(new[] { Dungeon, "arena_01" }));
            this.Run(this.viewModel.Queue);

            Assert.That(this.client.Queued, Is.EqualTo(new[] { Dungeon }));
        }

        [Test]
        public void Queue_WhileQueued_IsDisabled_AndCallsNothing()
        {
            this.client.SetQueued(Dungeon);
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.client.Queued, Is.Empty);
        }

        // ---- Cancel ----

        [Test]
        public void Cancel_CallsTheSeamOnce_ReturnsToIdle_AndShowsNoNotice()
        {
            this.Open();
            this.Run(this.viewModel.Queue);

            this.Run(this.viewModel.Cancel);

            Assert.That(this.client.Cancels, Is.EqualTo(1));
            Assert.That(this.viewModel.TicketState, Is.EqualTo(MatchmakingState.Idle));
            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.IdleText));
            Assert.That(this.viewModel.Queue.CanExecute, Is.True);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.False);
            Assert.That(this.viewModel.HasNotice, Is.False, "the player's own cancel is not news");
            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Cancel_DropsAServerNoticeRaisedWhileTheOwnCancelRuns()
        {
            this.Open();
            this.Run(this.viewModel.Queue);
            this.client.DuringCancel = () =>
                this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.CancelledByServer, MatchCancelReasons.TicketGone));

            this.Run(this.viewModel.Cancel);

            Assert.That(this.viewModel.HasNotice, Is.False);
            Assert.That(this.viewModel.NoticeText, Is.Empty);
        }

        [Test]
        public void Cancel_ClearsAnEarlierNotice()
        {
            this.Open();
            this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.TimedOut, MatchTimeoutReasons.Expired));
            this.client.SetQueued(Dungeon);
            Assert.That(this.viewModel.HasNotice, Is.True);

            this.Run(this.viewModel.Cancel);

            Assert.That(this.viewModel.HasNotice, Is.False);
        }

        [Test]
        public void Cancel_WhenIdle_IsDisabled_AndCallsNothing()
        {
            this.Open();

            this.Run(this.viewModel.Cancel);

            Assert.That(this.client.Cancels, Is.EqualTo(0));
        }

        [Test]
        public void Cancel_WhileACallIsInFlight_IsDisabled()
        {
            this.client.CancelHold = new UniTaskCompletionSource();
            this.client.SetQueued(Dungeon);
            this.Open();

            this.viewModel.Cancel.ExecuteAsync(CancellationToken.None).Forget();

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.False);
            this.Run(this.viewModel.Cancel);
            Assert.That(this.client.Cancels, Is.EqualTo(1));

            this.client.CancelHold.TrySetResult();

            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.IsIdle, Is.True);
        }

        // ---- State transitions the client reports ----

        [Test]
        public void Changed_ToMatched_ShowsTheMatch_ContentEnteringAndExpiry_AndDisablesBothButtons()
        {
            this.Open();
            this.Run(this.viewModel.Queue);

            this.client.State = MatchmakingState.Matched;
            this.client.LastMatch = new MatchFound("match-1", Dungeon, new DateTime(2026, 12, 25, 12, 31, 0, DateTimeKind.Utc));
            this.client.RaiseChanged();

            Assert.That(this.viewModel.TicketState, Is.EqualTo(MatchmakingState.Matched));
            Assert.That(this.viewModel.StatusText, Does.Contain(Dungeon).And.Contain("Entering").And.Contain("12:31:00 UTC"));
            Assert.That(this.viewModel.IsIdle, Is.False);
            Assert.That(this.viewModel.IsQueued, Is.False);
            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.False);
        }

        [Test]
        public void Changed_ToMatchedWithoutAMatch_ShowsTheFallbackLine()
        {
            this.Open();

            this.client.State = MatchmakingState.Matched;
            this.client.LastMatch = null;
            this.client.RaiseChanged();

            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.MatchedFallbackText));
        }

        [Test]
        public void Changed_ToQueuedWithoutATicket_ShowsTheFallbackLine()
        {
            this.Open();

            this.client.State = MatchmakingState.Queued;
            this.client.CurrentTicket = null;
            this.client.RaiseChanged();

            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.QueuedFallbackText));
        }

        [Test]
        public void Changed_BackToIdle_RestoresTheQueueForm()
        {
            this.Open();
            this.Run(this.viewModel.Queue);

            this.client.State = MatchmakingState.Idle;
            this.client.CurrentTicket = null;
            this.client.RaiseChanged();

            Assert.That(this.viewModel.IsIdle, Is.True);
            Assert.That(this.viewModel.StatusText, Is.EqualTo(MatchmakingViewModel.IdleText));
            Assert.That(this.viewModel.Queue.CanExecute, Is.True);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.False);
        }

        // ---- Failures: one line per kind ----

        [Test]
        public void Queue_Refused_ShowsThePartyLeaderLine_AndStaysIdle()
        {
            this.client.QueueRefused = true;
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.NoticeText, Is.EqualTo(MatchmakingViewModel.RefusedText));
            Assert.That(this.viewModel.NoticeText, Does.Contain("party leader").And.Contain("solo player"));
            Assert.That(this.viewModel.HasNotice, Is.True);
            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.logs, Is.Empty);
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
            Assert.That(this.viewModel.IsIdle, Is.True);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Queue.CanExecute, Is.True, "the player can retry");
        }

        [Test]
        public void Cancel_Refused_ShowsNoticeWithoutAWarning_AndKeepsTheTicket()
        {
            this.client.SetQueued(Dungeon);
            this.client.CancelRefused = true;
            this.Open();

            this.Run(this.viewModel.Cancel);

            Assert.That(this.viewModel.NoticeText, Is.EqualTo(MatchmakingViewModel.RefusedText));
            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.viewModel.IsQueued, Is.True);
            Assert.That(this.logs, Is.Empty);
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }

        [TestCase(MatchmakingFailure.Refused, MatchmakingViewModel.RefusedText)]
        [TestCase(MatchmakingFailure.Unavailable, MatchmakingViewModel.UnavailableText)]
        [TestCase(MatchmakingFailure.Network, MatchmakingViewModel.NetworkText)]
        public void Queue_Failure_ShowsItsOwnLine_AndLogsTheDiagnosticOnly(MatchmakingFailure failure, string expected)
        {
            this.client.QueueFailure = new MatchmakingClientException(failure, "rpc detail 42");
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.Error, Is.EqualTo(expected));
            Assert.That(this.viewModel.Error, Does.Not.Contain("rpc detail"));
            Assert.That(this.logs.Count, Is.EqualTo(1));
            Assert.That(this.logs[0], Does.Contain("[Matchmaking]").And.Contain("rpc detail 42"));
        }

        [TestCase(MatchmakingFailure.Refused, MatchmakingViewModel.RefusedText)]
        [TestCase(MatchmakingFailure.Unavailable, MatchmakingViewModel.UnavailableText)]
        [TestCase(MatchmakingFailure.Network, MatchmakingViewModel.NetworkText)]
        public void Cancel_Failure_ShowsItsOwnLine_AndTheTicketStaysQueued(MatchmakingFailure failure, string expected)
        {
            this.client.SetQueued(Dungeon);
            this.client.CancelFailure = new MatchmakingClientException(failure, "rpc detail 43");
            this.Open();

            this.Run(this.viewModel.Cancel);

            Assert.That(this.viewModel.Error, Is.EqualTo(expected));
            Assert.That(this.viewModel.IsQueued, Is.True);
            Assert.That(this.viewModel.Cancel.CanExecute, Is.True, "the player can retry");
        }

        [Test]
        public void Queue_AnyOtherException_ShowsTheNetworkLine()
        {
            this.client.QueueFailure = new InvalidOperationException("boom");
            this.Open();

            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.Error, Is.EqualTo(MatchmakingViewModel.NetworkText));
            Assert.That(this.logs[0], Does.Contain(nameof(InvalidOperationException)));
        }

        [Test]
        public void Retry_ClearsTheErrorWhileTheCallIsInFlight_AndAfterItSucceeds()
        {
            this.client.QueueFailure = new MatchmakingClientException(MatchmakingFailure.Network, "down");
            this.Open();
            this.Run(this.viewModel.Queue);
            Assert.That(this.viewModel.HasError, Is.True);

            this.client.QueueFailure = null;
            this.client.QueueHold = new UniTaskCompletionSource();
            this.viewModel.Queue.ExecuteAsync(CancellationToken.None).Forget();

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.HasError, Is.False, "the old failure must not stay up while the retry runs");

            this.client.QueueHold.TrySetResult();

            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.viewModel.IsQueued, Is.True);
        }

        [Test]
        public void DescribeError_NullGivesEmpty_AndAnUnknownExceptionGivesTheNetworkLine()
        {
            Assert.That(MatchmakingViewModel.DescribeError(null), Is.Empty);
            Assert.That(MatchmakingViewModel.DescribeError(new Exception("x")), Is.EqualTo(MatchmakingViewModel.NetworkText));
        }

        // ---- Server notices ----

        [TestCase(MatchTimeoutReasons.Expired, MatchmakingViewModel.TimedOutExpiredText)]
        [TestCase(MatchTimeoutReasons.PartyChanged, MatchmakingViewModel.TimedOutPartyChangedText)]
        [TestCase("some_future_reason", MatchmakingViewModel.TimedOutGenericText)]
        [TestCase("", MatchmakingViewModel.TimedOutGenericText)]
        public void Notice_TimedOut_ShowsOneLinePerReason_AndAGenericLineForAnUnknownOne(string reason, string expected)
        {
            this.Open();
            this.Run(this.viewModel.Queue);

            this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.TimedOut, reason));

            Assert.That(this.viewModel.NoticeText, Is.EqualTo(expected));
            Assert.That(this.viewModel.HasNotice, Is.True);
        }

        [TestCase(MatchCancelReasons.PartyChanged, MatchmakingViewModel.CancelledPartyChangedText)]
        [TestCase(MatchCancelReasons.TicketGone, MatchmakingViewModel.CancelledTicketGoneText)]
        [TestCase(MatchCancelReasons.Conflict, MatchmakingViewModel.CancelledConflictText)]
        [TestCase("some_future_reason", MatchmakingViewModel.CancelledGenericText)]
        [TestCase(null, MatchmakingViewModel.CancelledGenericText)]
        public void Notice_CancelledByServer_ShowsOneLinePerReason_AndAGenericLineForAnUnknownOne(string reason, string expected)
        {
            this.Open();
            this.Run(this.viewModel.Queue);

            this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.CancelledByServer, reason));

            Assert.That(this.viewModel.NoticeText, Is.EqualTo(expected));
            Assert.That(this.viewModel.HasNotice, Is.True);
        }

        [Test]
        public void Notice_IsClearedByTheNextQueue()
        {
            this.Open();
            this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.TimedOut, MatchTimeoutReasons.Expired));
            Assert.That(this.viewModel.HasNotice, Is.True);

            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.HasNotice, Is.False);
        }

        [Test]
        public void DescribeNotice_NullGivesEmpty()
        {
            Assert.That(MatchmakingViewModel.DescribeNotice(null), Is.Empty);
        }

        [Test]
        public void Notice_ReasonsAreTheNetcodeConstants()
        {
            Assert.That(MatchTimeoutReasons.Expired, Is.EqualTo("expired"));
            Assert.That(MatchTimeoutReasons.PartyChanged, Is.EqualTo("party_changed"));
            Assert.That(MatchCancelReasons.PartyChanged, Is.EqualTo("party_changed"));
            Assert.That(MatchCancelReasons.TicketGone, Is.EqualTo("ticket_gone"));
            Assert.That(MatchCancelReasons.Conflict, Is.EqualTo("conflict"));
        }

        // ---- Closing the screen ----

        [Test]
        public void Dispose_Unsubscribes_AndLaterEventsAreIgnored()
        {
            this.Open();
            Assert.That(this.client.ChangedSubscribers, Is.EqualTo(1));
            Assert.That(this.client.NoticeSubscribers, Is.EqualTo(1));

            this.subscriptions.Dispose();

            Assert.That(this.client.ChangedSubscribers, Is.EqualTo(0));
            Assert.That(this.client.NoticeSubscribers, Is.EqualTo(0));

            this.client.RaiseNotice(new MatchmakingNotice(MatchmakingNoticeKind.TimedOut, MatchTimeoutReasons.Expired));
            Assert.That(this.viewModel.HasNotice, Is.False);
        }

        [Test]
        public void CancellingTheScreenToken_EndsTheSession_AndCommandsCallNothing()
        {
            this.Open();

            this.lifetime.Cancel();
            this.subscriptions.Dispose();
            this.Run(this.viewModel.Queue);

            Assert.That(this.viewModel.Queue.CanExecute, Is.False);
            Assert.That(this.client.Queued, Is.Empty);
        }

        [Test]
        public void Dispose_WhileACallIsInFlight_CancelsIt_AndDropsItsAnswer()
        {
            this.client.QueueHold = new UniTaskCompletionSource();
            this.Open();
            this.viewModel.Queue.ExecuteAsync(CancellationToken.None).Forget();
            Assert.That(this.viewModel.Busy, Is.True);

            this.subscriptions.Dispose();

            Assert.That(this.client.LastToken.IsCancellationRequested, Is.True);
            Assert.That(this.viewModel.Busy, Is.False);

            this.client.QueueHold.TrySetResult();

            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.logs, Is.Empty);
        }

        [Test]
        public void Dispose_WhileACallIsInFlight_AndTheCallThrowsCancellation_ShowsNoError()
        {
            this.client.QueueHold = new UniTaskCompletionSource();
            this.Open();
            this.viewModel.Queue.ExecuteAsync(CancellationToken.None).Forget();

            this.subscriptions.Dispose();
            this.client.QueueHold.TrySetException(new OperationCanceledException());

            Assert.That(this.viewModel.HasError, Is.False);
            Assert.That(this.logs, Is.Empty);
        }

        [Test]
        public void Close_PopsTheScreenOnce_AndLeavesTheTicketQueued()
        {
            this.Open();
            this.Run(this.viewModel.Queue);

            this.viewModel.Close.Execute();

            Assert.That(this.pops, Is.EqualTo(1));
            Assert.That(this.client.Cancels, Is.EqualTo(0), "closing the screen does not cancel the ticket");
            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Queued));
        }

        private void Open()
        {
            this.viewModel.OpenAsync(this.subscriptions, this.lifetime.Token).Forget();
        }

        private void Run(AsyncUICommand command)
        {
            command.ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }
}
