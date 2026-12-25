namespace Tests.Editor.Party
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Party;

    /// <summary>
    /// <see cref="PartyViewModel"/> over a <see cref="FakePartyClient"/>: every command calls the
    /// seam exactly once, members render from the server's snapshot only, refusals and
    /// unreachable failures show their own lines, and closing the screen unsubscribes and
    /// cancels.
    /// </summary>
    /// <remarks>
    /// The screen opens through <see cref="PartyViewModel.OpenAsync"/> with a test-owned
    /// <see cref="ScreenSubscriptions"/> and token standing for the navigator's, and
    /// <see cref="PartyViewModel.PopScreen"/> is replaced, so no navigator is needed. The
    /// synchronization context is cleared so completions resume inline, on the test thread.
    /// </remarks>
    public sealed class PartyViewModelTests
    {
        private const string Me = "user-me";
        private const string Ann = "user-ann";
        private const string Bob = "user-bob";
        private const string Cid = "user-cid";

        private SynchronizationContext saved;
        private FakePartyClient client;
        private PartyViewModel viewModel;
        private ScreenSubscriptions subscriptions;
        private CancellationTokenSource lifetime;
        private int pops;
        private List<string> logs;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.client = new FakePartyClient { UserId = Me };
            this.viewModel = new PartyViewModel(this.client);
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

        // ---- Opening ----

        [Test]
        public void Open_OutsideAParty_ShowsTheEmptyState_AndCallsNothing()
        {
            this.Open();

            Assert.That(this.client.Calls, Is.Empty, "nothing to refresh without a party");
            Assert.That(this.viewModel.InParty, Is.False);
            Assert.That(this.viewModel.NotInParty, Is.True);
            Assert.That(this.viewModel.PartyId, Is.Empty);
            Assert.That(this.viewModel.Members, Is.Empty);
            Assert.That(this.viewModel.MemberCountLabel, Is.Empty);
            Assert.That(this.viewModel.EmptyCaption, Is.EqualTo("You are not in a party."));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Open_WithACurrentParty_RendersIt_ThenRefreshesItOnce()
        {
            this.client.Current = FakePartyClient.Party("p-1", Ann, Ann, Me);
            this.client.Hold = new UniTaskCompletionSource<PartySnapshot>();

            this.Open();

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "get:p-1" }));
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me }), "the service's party shows at once");

            this.client.Hold.TrySetResult(FakePartyClient.Party("p-1", Ann, Ann, Me, Bob));

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "get:p-1" }), "refreshed exactly once");
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me, Bob }));
            Assert.That(this.viewModel.MemberCountLabel, Is.EqualTo("3/4"));
            Assert.That(this.viewModel.Busy, Is.False);
        }

        // ---- Commands call the seam exactly once ----

        [Test]
        public void Create_CallsTheSeamOnce_AndRendersTheReturnedParty()
        {
            this.Open();
            this.client.Answer = FakePartyClient.Party("p-new", Me, Me);

            this.Run(this.viewModel.Create);

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "create" }));
            Assert.That(this.viewModel.InParty, Is.True);
            Assert.That(this.viewModel.PartyId, Is.EqualTo("p-new"));
            Assert.That(this.viewModel.MemberCountLabel, Is.EqualTo("1/4"));
            Assert.That(this.viewModel.EmptyCaption, Is.Empty);
            var row = this.viewModel.Members.Single();
            Assert.That(row.UserId, Is.EqualTo(Me));
            Assert.That(row.IsLeader, Is.True);
            Assert.That(row.IsYou, Is.True);
        }

        [Test]
        public void Join_CallsTheSeamOnce_WithTheTrimmedId_AndClearsTheField()
        {
            this.Open();
            this.client.Answer = FakePartyClient.Party("p-7", Ann, Ann, Me);
            this.viewModel.JoinPartyId = "  p-7 \t";

            Assert.That(this.viewModel.Join.CanExecute, Is.True);
            this.Run(this.viewModel.Join);

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "join:p-7" }));
            Assert.That(this.viewModel.PartyId, Is.EqualTo("p-7"));
            Assert.That(this.viewModel.JoinPartyId, Is.Empty);
        }

        [Test]
        public void Join_IsDisabled_ForABlankId()
        {
            this.Open();

            this.viewModel.JoinPartyId = "   ";
            Assert.That(this.viewModel.Join.CanExecute, Is.False);
            this.Run(this.viewModel.Join);

            Assert.That(this.client.Calls, Is.Empty);
        }

        [Test]
        public void Leave_CallsTheSeamOnce_AndShowsTheServiceState()
        {
            this.OpenInParty(FakePartyClient.Party("p-1", Ann, Ann, Me));

            this.Run(this.viewModel.Leave);

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "get:p-1", "leave" }));
            Assert.That(this.viewModel.InParty, Is.False);
            Assert.That(this.viewModel.Members, Is.Empty);
            Assert.That(this.viewModel.EmptyCaption, Is.EqualTo(PartyViewModel.EmptyText));
        }

        [Test]
        public void Refresh_CallsGetOnce_WithTheShownPartyId()
        {
            this.OpenInParty(FakePartyClient.Party("p-1", Ann, Ann, Me));
            this.client.Calls.Clear();
            this.client.Answer = FakePartyClient.Party("p-1", Me, Me);

            this.Run(this.viewModel.Refresh);

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "get:p-1" }));
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Me }), "Ann left on the server");
            Assert.That(this.viewModel.Members.Single().IsLeader, Is.True, "leadership passed to the player");
        }

        // ---- Members ----

        [Test]
        public void Members_CarryTheLeaderAndYouFlags_InServerOrder()
        {
            this.OpenInParty(FakePartyClient.Party("p-4", Bob, Ann, Me, Bob, Cid));

            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me, Bob, Cid }));
            Assert.That(this.viewModel.Members.Select(r => r.IsLeader), Is.EqualTo(new[] { false, false, true, false }));
            Assert.That(this.viewModel.Members.Select(r => r.IsYou), Is.EqualTo(new[] { false, true, false, false }));
        }

        [Test]
        public void AFullParty_RendersFourRows_AndTheFourOfFourLabel()
        {
            this.OpenInParty(FakePartyClient.Party("p-4", Me, Me, Ann, Bob, Cid));

            Assert.That(this.viewModel.Members.Count, Is.EqualTo(PartyViewModel.PartyMaxMembers));
            Assert.That(this.viewModel.MemberCountLabel, Is.EqualTo("4/4"));
        }

        [Test]
        public void NoRow_IsYou_BeforeSignIn()
        {
            this.client.UserId = null;

            this.OpenInParty(FakePartyClient.Party("p-1", Ann, Ann, Bob));

            Assert.That(this.viewModel.Members.Any(r => r.IsYou), Is.False);
        }

        [Test]
        public void Changed_ReRendersFromTheServiceState()
        {
            this.Open();

            this.client.Current = FakePartyClient.Party("p-9", Ann, Ann, Me);
            this.client.RaiseChanged();

            Assert.That(this.viewModel.InParty, Is.True);
            Assert.That(this.viewModel.PartyId, Is.EqualTo("p-9"));
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me }));

            this.client.Current = FakePartyClient.Party("p-9", Ann, Ann, Me, Bob);
            this.client.RaiseChanged();
            Assert.That(this.viewModel.MemberCountLabel, Is.EqualTo("3/4"));

            this.client.Current = null;
            this.client.RaiseChanged();

            Assert.That(this.viewModel.InParty, Is.False);
            Assert.That(this.viewModel.Members, Is.Empty);
            Assert.That(this.client.Calls, Is.Empty, "Changed only re-renders; it calls nothing");
        }

        // ---- Errors ----

        [Test]
        public void ARefusal_ShowsTheServerMessage_OnOneLine()
        {
            this.Open();
            this.client.Failure = Refusal("party is full\n  at PartyRpc.Join()");
            this.viewModel.JoinPartyId = "p-full";

            this.Run(this.viewModel.Join);

            Assert.That(this.viewModel.Error, Is.EqualTo("party is full"));
            Assert.That(this.viewModel.HasError, Is.True);
            Assert.That(this.viewModel.InParty, Is.False, "a refusal changes no party state");
            Assert.That(this.viewModel.JoinPartyId, Is.EqualTo("p-full"), "the typed id stays for a retry");
        }

        [Test]
        public void ARefusal_ShowsOnlyTheServerMessage_NeverTheDiagnostic()
        {
            this.Open();
            this.client.Failure = new PartyClientException(
                "Nakama RPC 'party_join' was refused: party is full (HTTP 400, gRPC 9)",
                refused: true,
                serverMessage: "party is full",
                inner: null);
            this.viewModel.JoinPartyId = "p-full";

            this.Run(this.viewModel.Join);

            Assert.That(this.viewModel.Error, Is.EqualTo("party is full"));
            Assert.That(this.viewModel.Error, Does.Not.Contain("party_join"), "no RPC name on the screen");
            Assert.That(this.viewModel.Error, Does.Not.Contain("HTTP"), "no status code on the screen");
            Assert.That(this.logs, Has.Count.EqualTo(1));
            Assert.That(this.logs[0], Does.Contain("party_join").And.Contain("HTTP 400"), "the diagnostic goes to the log");
        }

        [Test]
        public void ALongRefusal_IsCutToTheMaximumLength()
        {
            var message = new string('x', PartyViewModel.MaxErrorLength * 2);

            var line = PartyViewModel.DescribeError(Refusal(message));

            Assert.That(line.Length, Is.EqualTo(PartyViewModel.MaxErrorLength));
            Assert.That(line, Does.EndWith("..."));
        }

        [Test]
        public void ARefusal_WithNoServerMessage_ShowsTheGenericRefusal()
        {
            Assert.That(PartyViewModel.DescribeError(Refusal("  ")), Is.EqualTo(PartyViewModel.RefusedText));
            Assert.That(
                PartyViewModel.DescribeError(new PartyClientException("Nakama RPC 'party_get' returned no party_id", refused: true)),
                Is.EqualTo("The party request was refused."),
                "a refusal detected on the client has no server message, so its diagnostic is not shown");
        }

        [Test]
        public void AnUnreachableService_ShowsTheUnreachableLine()
        {
            this.Open();
            this.client.Failure = new PartyClientException("socket closed by the peer", refused: false);

            this.Run(this.viewModel.Create);

            Assert.That(this.viewModel.Error, Is.EqualTo("Party service is unreachable. Try again."));
            Assert.That(this.viewModel.Error, Does.Not.Contain("socket"), "an unreachable failure never shows its diagnostic");
            Assert.That(this.viewModel.InParty, Is.False);
            Assert.That(this.logs, Has.Count.EqualTo(1));
            Assert.That(this.logs[0], Does.Contain("socket closed by the peer"), "the diagnostic goes to the log");
        }

        [Test]
        public void AnyOtherException_CountsAsUnreachable()
        {
            Assert.That(PartyViewModel.DescribeError(new InvalidOperationException("no session")), Is.EqualTo(PartyViewModel.UnreachableText));
            Assert.That(PartyViewModel.DescribeError(new OperationCanceledException()), Is.EqualTo(PartyViewModel.UnreachableText));
            Assert.That(PartyViewModel.DescribeError(null), Is.Empty);
        }

        [Test]
        public void TheNextAnsweredCall_ClearsTheError()
        {
            this.Open();
            this.client.Failure = Refusal("nope");
            this.Run(this.viewModel.Create);
            Assert.That(this.viewModel.HasError, Is.True);

            this.client.Failure = null;
            this.client.Answer = FakePartyClient.Party("p-2", Me, Me);
            this.Run(this.viewModel.Create);

            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.HasError, Is.False);
        }

        [Test]
        public void ARefusedLeave_KeepsTheParty()
        {
            this.OpenInParty(FakePartyClient.Party("p-1", Ann, Ann, Me));
            this.client.Failure = Refusal("not a member");

            this.Run(this.viewModel.Leave);

            Assert.That(this.viewModel.InParty, Is.True);
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me }));
            Assert.That(this.viewModel.Error, Is.EqualTo("not a member"));
        }

        // ---- The server answers first ----

        [Test]
        public void Create_ChangesNothing_UntilTheSeamAnswers()
        {
            this.Open();
            this.client.Hold = new UniTaskCompletionSource<PartySnapshot>();

            this.viewModel.Create.Execute();

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "create" }));
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.InParty, Is.False);
            Assert.That(this.viewModel.Members, Is.Empty);
            Assert.That(this.viewModel.Create.CanExecute, Is.False, "no second create while one is in flight");
            this.viewModel.JoinPartyId = "p-x";
            Assert.That(this.viewModel.Join.CanExecute, Is.False, "no join while a call is in flight");

            this.client.Hold.TrySetResult(FakePartyClient.Party("p-new", Me, Me));

            Assert.That(this.viewModel.InParty, Is.True);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.client.Calls, Is.EqualTo(new[] { "create" }), "exactly one call");
        }

        [Test]
        public void Leave_KeepsTheMembers_UntilTheSeamAnswers()
        {
            this.OpenInParty(FakePartyClient.Party("p-1", Ann, Ann, Me));
            this.client.HoldLeave = new UniTaskCompletionSource();

            this.viewModel.Leave.Execute();

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.InParty, Is.True);
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me }), "no local member edit");
            Assert.That(this.viewModel.Leave.CanExecute, Is.False);

            this.client.HoldLeave.TrySetResult();

            Assert.That(this.viewModel.InParty, Is.False);
            Assert.That(this.viewModel.Members, Is.Empty);
        }

        // ---- Enabled states ----

        [Test]
        public void InAParty_CreateAndJoinAreDisabled_LeaveAndRefreshEnabled()
        {
            this.OpenInParty(FakePartyClient.Party("p-1", Me, Me));
            this.viewModel.JoinPartyId = "p-other";

            Assert.That(this.viewModel.Create.CanExecute, Is.False);
            Assert.That(this.viewModel.Join.CanExecute, Is.False);
            Assert.That(this.viewModel.Leave.CanExecute, Is.True);
            Assert.That(this.viewModel.Refresh.CanExecute, Is.True);

            this.Run(this.viewModel.Create);
            this.Run(this.viewModel.Join);

            Assert.That(this.client.Calls, Is.EqualTo(new[] { "get:p-1" }), "disabled commands call nothing");
        }

        [Test]
        public void OutsideAParty_LeaveAndRefreshAreDisabled_CreateEnabled()
        {
            this.Open();

            Assert.That(this.viewModel.Create.CanExecute, Is.True);
            Assert.That(this.viewModel.Leave.CanExecute, Is.False);
            Assert.That(this.viewModel.Refresh.CanExecute, Is.False);

            this.Run(this.viewModel.Leave);
            this.Run(this.viewModel.Refresh);

            Assert.That(this.client.Calls, Is.Empty);
        }

        [Test]
        public void BeforeOpening_EveryCommandIsDisabled()
        {
            Assert.That(this.viewModel.Create.CanExecute, Is.False);
            Assert.That(this.viewModel.Join.CanExecute, Is.False);
            Assert.That(this.viewModel.Leave.CanExecute, Is.False);
            Assert.That(this.viewModel.Refresh.CanExecute, Is.False);
        }

        // ---- Lifetime ----

        [Test]
        public void Dispose_Unsubscribes_AndDisablesTheCommands()
        {
            this.Open();
            Assert.That(this.client.ChangedHandlers, Is.EqualTo(1));

            this.subscriptions.Dispose();

            Assert.That(this.client.ChangedHandlers, Is.EqualTo(0));
            this.client.Current = FakePartyClient.Party("p-1", Ann, Ann, Me);
            this.client.RaiseChanged();
            Assert.That(this.viewModel.InParty, Is.False, "a closed screen hears nothing");

            Assert.That(this.viewModel.Create.CanExecute, Is.False);
            this.Run(this.viewModel.Create);
            Assert.That(this.client.Calls, Is.Empty, "a command after closing calls nothing");
        }

        [Test]
        public void Dispose_CancelsThePendingCall_AndDropsItsAnswer()
        {
            this.client.Current = FakePartyClient.Party("p-1", Ann, Ann, Me);
            this.client.Hold = new UniTaskCompletionSource<PartySnapshot>();
            this.Open();
            var token = this.client.LastToken;
            Assert.That(token.IsCancellationRequested, Is.False);

            this.subscriptions.Dispose();

            Assert.That(token.IsCancellationRequested, Is.True, "closing the screen cancels the call");
            Assert.That(this.viewModel.Busy, Is.False);

            this.client.Hold.TrySetResult(FakePartyClient.Party("p-1", Ann, Ann, Me, Bob));
            Assert.That(this.MemberIds(), Is.EqualTo(new[] { Ann, Me }), "a late answer is not rendered");
        }

        [Test]
        public void CancellingTheLifetime_CancelsThePendingCall()
        {
            this.client.Current = FakePartyClient.Party("p-1", Ann, Ann, Me);
            this.client.Hold = new UniTaskCompletionSource<PartySnapshot>();
            this.Open();

            this.lifetime.Cancel();

            Assert.That(this.client.LastToken.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Reopening_EndsThePreviousSession()
        {
            this.Open();
            var first = this.subscriptions;
            this.subscriptions = new ScreenSubscriptions();

            this.Open();

            Assert.That(this.client.ChangedHandlers, Is.EqualTo(1), "one subscription per open screen");
            first.Dispose();
            Assert.That(this.client.ChangedHandlers, Is.EqualTo(1), "disposing the old session leaves the new one alone");
        }

        [Test]
        public void Close_PopsTheScreenOnce()
        {
            this.Open();

            this.viewModel.Close.Execute();

            Assert.That(this.pops, Is.EqualTo(1));
            Assert.That(this.client.Calls, Is.Empty);
        }

        // ---- Helpers ----

        private void Open()
        {
            this.viewModel.OpenAsync(this.subscriptions, this.lifetime.Token).Forget();
        }

        /// <summary>Opens on <paramref name="party"/> as the service's current party; the refresh answers with the same snapshot.</summary>
        private void OpenInParty(PartySnapshot party)
        {
            this.client.Current = party;
            this.client.Answer = party;
            this.Open();
            Assert.That(this.viewModel.InParty, Is.True);
        }

        private void Run(Cuvara.UIToolkit.ViewModel.AsyncUICommand command)
        {
            command.ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        private string[] MemberIds()
        {
            return this.viewModel.Members.Select(r => r.UserId).ToArray();
        }

        /// <summary>A refusal whose server message is <paramref name="serverMessage"/>, with a separate diagnostic.</summary>
        private static PartyClientException Refusal(string serverMessage)
        {
            return new PartyClientException("diagnostic: refused", refused: true, serverMessage: serverMessage, inner: null);
        }
    }
}
