namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using NUnit.Framework;
    using Scripts.DI.Matchmaking;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>
    /// <see cref="NakamaMatchmakingClient"/> over a fake social connection: it mirrors the service's
    /// state, attaches on Connected and detaches on Closed and Dispose, passes the two calls through,
    /// maps failures, and turns server-side ends of a search into notices (never the player's own cancel).
    /// </summary>
    public sealed class NakamaMatchmakingClientTests
    {
        private FakeSocialMatchSource source;
        private NakamaMatchmakingClient client;
        private int changed;
        private List<MatchmakingNotice> notices;

        [SetUp]
        public void SetUp()
        {
            this.source = new FakeSocialMatchSource();
            this.client = new NakamaMatchmakingClient(this.source);
            this.changed = 0;
            this.notices = new List<MatchmakingNotice>();
            this.client.Changed += () => this.changed++;
            this.client.Notice += this.notices.Add;
        }

        private static MatchFound Match() =>
            new MatchFound("match-1", "dungeon_01", new DateTime(2026, 12, 25, 12, 5, 0, DateTimeKind.Utc));

        private static MatchmakingClientException Failure(Action call) =>
            Assert.Throws<MatchmakingClientException>(() => call());

        [Test]
        public void BeforeConnect_IsUnavailableAndIdle()
        {
            Assert.That(this.client.IsAvailable, Is.False);
            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Idle));
            Assert.That(this.client.CurrentTicket, Is.Null);
            Assert.That(this.client.LastMatch, Is.Null);
            Assert.That(this.source.Service.StateChangedSubscribers, Is.EqualTo(0));
        }

        [Test]
        public void Connected_AttachesToTheServiceAndRaisesChanged()
        {
            this.source.Connect();

            Assert.That(this.client.IsAvailable, Is.True);
            Assert.That(this.changed, Is.EqualTo(1));
            Assert.That(this.source.Service.StateChangedSubscribers, Is.EqualTo(1));
            Assert.That(this.source.Service.MatchFoundSubscribers, Is.EqualTo(1));
            Assert.That(this.source.Service.TicketTimedOutSubscribers, Is.EqualTo(1));
            Assert.That(this.source.Service.MatchCancelledSubscribers, Is.EqualTo(1));
        }

        [Test]
        public void ConstructedWhileConnected_AttachesAtOnce()
        {
            var connected = new FakeSocialMatchSource();
            connected.Connect();

            using (var late = new NakamaMatchmakingClient(connected))
            {
                Assert.That(late.IsAvailable, Is.True);
                Assert.That(connected.Service.StateChangedSubscribers, Is.EqualTo(1));
            }
        }

        [Test]
        public void Closed_DetachesClearsTheMatchAndRaisesChanged()
        {
            this.source.Connect();
            this.source.Service.RaiseMatchFound(Match());
            this.changed = 0;

            this.source.Close();

            Assert.That(this.client.IsAvailable, Is.False);
            Assert.That(this.client.LastMatch, Is.Null);
            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Idle));
            Assert.That(this.changed, Is.EqualTo(1));
            Assert.That(this.source.Service.StateChangedSubscribers, Is.EqualTo(0));
            Assert.That(this.source.Service.MatchFoundSubscribers, Is.EqualTo(0));
            Assert.That(this.source.Service.TicketTimedOutSubscribers, Is.EqualTo(0));
            Assert.That(this.source.Service.MatchCancelledSubscribers, Is.EqualTo(0));
        }

        [Test]
        public void Reconnect_AttachesTheNewServiceOnly()
        {
            this.source.Connect();
            var first = this.source.Service;
            this.source.Close();
            this.source.Service = new FakeMatchmakingService();
            this.source.Connect();

            Assert.That(first.StateChangedSubscribers, Is.EqualTo(0));
            Assert.That(this.source.Service.StateChangedSubscribers, Is.EqualTo(1));
            Assert.That(this.client.IsAvailable, Is.True);
        }

        [Test]
        public void Dispose_DetachesFromTheServiceAndTheSource()
        {
            this.source.Connect();

            this.client.Dispose();

            Assert.That(this.source.ConnectedSubscribers, Is.EqualTo(0));
            Assert.That(this.source.ClosedSubscribers, Is.EqualTo(0));
            Assert.That(this.source.Service.StateChangedSubscribers, Is.EqualTo(0));
            Assert.That(this.source.Service.MatchFoundSubscribers, Is.EqualTo(0));
            Assert.That(this.client.IsAvailable, Is.False);

            var before = this.changed;
            this.source.Service.SetState(MatchmakingState.Queued);
            Assert.That(this.changed, Is.EqualTo(before), "a disposed adapter raises nothing");
        }

        [Test]
        public void Dispose_Twice_IsHarmless()
        {
            this.source.Connect();
            this.client.Dispose();

            Assert.DoesNotThrow(() => this.client.Dispose());
        }

        [Test]
        public void StateAndTicket_ComeFromTheService()
        {
            this.source.Connect();

            var result = this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();
            var ticket = result.Ticket;

            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Queued));
            Assert.That(this.client.CurrentTicket, Is.SameAs(ticket));
            Assert.That(ticket.ContentId, Is.EqualTo("dungeon_01"));
        }

        [Test]
        public void Queue_PassesTheContentIdAndTheTokenThrough_AndRaisesChanged()
        {
            this.source.Connect();
            this.changed = 0;
            using (var cts = new CancellationTokenSource())
            {
                this.client.QueueAsync("dungeon_01", cts.Token).GetAwaiter().GetResult();

                Assert.That(this.source.Service.Queues, Is.EqualTo(1));
                Assert.That(this.source.Service.LastContentId, Is.EqualTo("dungeon_01"));
                Assert.That(this.source.Service.LastToken, Is.EqualTo(cts.Token));
            }

            Assert.That(this.changed, Is.GreaterThan(0));
        }

        [Test]
        public void Cancel_GoesIdle_AndRaisesChanged_WithoutANotice()
        {
            this.source.Connect();
            this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();
            this.changed = 0;

            this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(this.source.Service.Cancels, Is.EqualTo(1));
            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Idle));
            Assert.That(this.client.CurrentTicket, Is.Null);
            Assert.That(this.changed, Is.GreaterThan(0));
            Assert.That(this.notices, Is.Empty);
        }

        [Test]
        public void Cancel_DropsAMatchCancelledThatArrivesDuringItsOwnCall()
        {
            this.source.Connect();
            this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();
            this.source.Service.DuringCancel = () => this.source.Service.RaiseCancelledEventOnly(MatchCancelReasons.TicketGone);

            this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(this.notices, Is.Empty, "the player's own cancel is not a server notice");
        }

        [Test]
        public void Cancel_ClearsAShownMatch()
        {
            this.source.Connect();
            this.source.Service.RaiseMatchFound(Match());
            Assert.That(this.client.LastMatch, Is.Not.Null, "the control: the match is held while the state is Matched");

            this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(this.client.LastMatch, Is.Null);
        }

        [Test]
        public void MatchFound_IsKeptAsLastMatch_AndRaisesChanged()
        {
            this.source.Connect();
            this.changed = 0;
            var match = Match();

            this.source.Service.RaiseMatchFound(match);

            Assert.That(this.client.LastMatch, Is.SameAs(match));
            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Matched));
            Assert.That(this.changed, Is.GreaterThan(0));
            Assert.That(this.notices, Is.Empty);
        }

        [Test]
        public void LastMatch_IsClearedWhenTheStateIsIdleAgain()
        {
            this.source.Connect();
            this.source.Service.RaiseMatchFound(Match());

            this.source.Service.SetState(MatchmakingState.Idle);

            Assert.That(this.client.LastMatch, Is.Null);
        }

        [Test]
        public void TicketTimedOut_RaisesATimedOutNotice_WithTheReason()
        {
            this.source.Connect();
            this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();

            this.source.Service.RaiseTimedOut(MatchTimeoutReasons.Expired);

            Assert.That(this.notices.Count, Is.EqualTo(1));
            Assert.That(this.notices[0].Kind, Is.EqualTo(MatchmakingNoticeKind.TimedOut));
            Assert.That(this.notices[0].Reason, Is.EqualTo(MatchTimeoutReasons.Expired));
            Assert.That(this.client.State, Is.EqualTo(MatchmakingState.Idle));
        }

        [Test]
        public void MatchCancelled_RaisesACancelledByServerNotice_WithTheReason()
        {
            this.source.Connect();
            this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();

            this.source.Service.RaiseCancelled(MatchCancelReasons.PartyChanged);

            Assert.That(this.notices.Count, Is.EqualTo(1));
            Assert.That(this.notices[0].Kind, Is.EqualTo(MatchmakingNoticeKind.CancelledByServer));
            Assert.That(this.notices[0].Reason, Is.EqualTo(MatchCancelReasons.PartyChanged));
        }

        [Test]
        public void MatchCancelled_AfterTheOwnCancelFinished_IsAServerNotice()
        {
            this.source.Connect();
            this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();
            this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult();

            this.source.Service.RaiseCancelled(MatchCancelReasons.Conflict);

            Assert.That(this.notices.Count, Is.EqualTo(1));
        }

        [TestCase(SocialErrorCode.Refused, MatchmakingFailure.Refused)]
        [TestCase(SocialErrorCode.InvalidArgument, MatchmakingFailure.Refused)]
        [TestCase(SocialErrorCode.Muted, MatchmakingFailure.Refused)]
        [TestCase(SocialErrorCode.Banned, MatchmakingFailure.Refused)]
        [TestCase(SocialErrorCode.NotFound, MatchmakingFailure.Refused)]
        [TestCase(SocialErrorCode.NotConnected, MatchmakingFailure.Unavailable)]
        [TestCase(SocialErrorCode.RateLimited, MatchmakingFailure.Network)]
        [TestCase(SocialErrorCode.Timeout, MatchmakingFailure.Network)]
        [TestCase(SocialErrorCode.Unknown, MatchmakingFailure.Network)]
        public void ToFailure_MapsEverySocialErrorCode(SocialErrorCode code, MatchmakingFailure expected)
        {
            Assert.That(NakamaMatchmakingClient.ToFailure(code), Is.EqualTo(expected));
        }

        [TestCase(SocialErrorCode.Refused)]
        [TestCase(SocialErrorCode.InvalidArgument)]
        [TestCase(SocialErrorCode.NotFound)]
        [TestCase(SocialErrorCode.Muted)]
        [TestCase(SocialErrorCode.Banned)]
        public void Queue_ServerRefusal_ReturnsFailureWithoutThrowingOrLogging(SocialErrorCode code)
        {
            this.source.Connect();
            var refusal = new SocialException(code, "server text that the player never sees");
            this.source.Service.QueueFailure = refusal;

            var result = this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(result.Failure, Is.EqualTo(MatchmakingFailure.Refused));
            Assert.That(result.Ticket, Is.Null);
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Cancel_ServerRefusal_ReturnsFailureWithoutThrowingOrLogging()
        {
            this.source.Connect();
            this.source.Service.CancelFailure = new SocialException(SocialErrorCode.Refused, "not leader");

            var result = this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(result.Failure, Is.EqualTo(MatchmakingFailure.Refused));
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Queue_TransportError_KeepsTheExistingExceptionPath()
        {
            this.source.Connect();
            var transport = new SocialException(SocialErrorCode.Timeout, "private diagnostic");
            this.source.Service.QueueFailure = transport;

            var thrown = Failure(() => this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(thrown.Failure, Is.EqualTo(MatchmakingFailure.Network));
            Assert.That(thrown.InnerException, Is.SameAs(transport));
            Assert.That(thrown.Message, Does.Not.Contain("private diagnostic"));
        }

        [Test]
        public void Cancel_MapsASocialException()
        {
            this.source.Connect();
            this.source.Service.CancelFailure = new SocialException(SocialErrorCode.Timeout, "late");

            var thrown = Failure(() => this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(thrown.Failure, Is.EqualTo(MatchmakingFailure.Network));
        }

        [Test]
        public void Cancel_AfterAFailedCall_StillDeliversLaterServerNotices()
        {
            this.source.Connect();
            this.source.Service.CancelFailure = new SocialException(SocialErrorCode.Timeout, "late");
            Failure(() => this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult());

            this.source.Service.RaiseCancelled(MatchCancelReasons.TicketGone);

            Assert.That(this.notices.Count, Is.EqualTo(1));
        }

        [Test]
        public void Calls_LetOperationCanceledExceptionThrough()
        {
            this.source.Connect();
            this.source.Service.QueueFailure = new OperationCanceledException();
            this.source.Service.CancelFailure = new OperationCanceledException();

            Assert.Throws<OperationCanceledException>(
                () => this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult());
            Assert.Throws<OperationCanceledException>(
                () => this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult());
        }

        [Test]
        public void Calls_LetOtherExceptionsThrough()
        {
            this.source.Connect();
            this.source.Service.QueueFailure = new InvalidOperationException("boom");

            Assert.Throws<InvalidOperationException>(
                () => this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult());
        }

        [Test]
        public void Calls_ThrowUnavailable_WhenNotConnected()
        {
            var queue = Failure(() => this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult());
            var cancel = Failure(() => this.client.CancelAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(queue.Failure, Is.EqualTo(MatchmakingFailure.Unavailable));
            Assert.That(cancel.Failure, Is.EqualTo(MatchmakingFailure.Unavailable));
            Assert.That(this.source.Service.Queues, Is.EqualTo(0));
        }

        [Test]
        public void Calls_ThrowUnavailable_AfterClose()
        {
            this.source.Connect();
            this.source.Close();

            var thrown = Failure(() => this.client.QueueAsync("dungeon_01", CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(thrown.Failure, Is.EqualTo(MatchmakingFailure.Unavailable));
        }

        [Test]
        public void NullSource_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new NakamaMatchmakingClient(null));
        }
    }
}
