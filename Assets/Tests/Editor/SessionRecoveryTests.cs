namespace Tests.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Session;
    using Scripts.UI.Session;
    using UnityEngine.UIElements;

    /// <summary>
    /// What the player is told when the session ends, and what Retry does (audit CN-02), without
    /// a panel: <see cref="SessionRecovery"/> and <see cref="SessionStatusViewModel"/> against a
    /// fake endpoint.
    /// </summary>
    public sealed class SessionRecoveryTests
    {
        private sealed class FakeEndpoint : MainSessionFlow.IEndpoint
        {
            public Exception ConnectError;
            public Task HoldConnect = Task.CompletedTask;
            public int Connects;

            public string UserId { get; private set; } = string.Empty;

            public Task<string> AuthenticateDeviceAsync(string deviceId, CancellationToken ct) =>
                Task.FromResult("user-1");

            public async Task ConnectAsync(string mapId, CancellationToken ct)
            {
                this.Connects++;
                await this.HoldConnect;
                if (this.ConnectError != null) throw this.ConnectError;
                this.UserId = "user-1";
            }

            public Task<string> EnsurePartyAsync(bool create, string partyIdToJoin, CancellationToken ct) =>
                Task.FromResult(string.Empty);

            public Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken ct) =>
                Task.FromResult(CharacterChoice.Default);

            public Task ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct) =>
                Task.CompletedTask;
        }

        private static (SessionRecovery recovery, FakeEndpoint endpoint) Recovery(FakeEndpoint endpoint = null)
        {
            endpoint = endpoint ?? new FakeEndpoint();
            var recovery = new SessionRecovery(async ct =>
            {
                var flow = new MainSessionFlow();
                await flow.RunAsync(endpoint, "dev", "map_01", false, null, null, _ => { }, _ => { }, ct);
                return flow;
            });
            return (recovery, endpoint);
        }

        [Test]
        public void ANewSession_ShowsNothing()
        {
            var (recovery, _) = Recovery();

            Assert.That(recovery.Status.IsVisible, Is.False);
        }

        [Test]
        public void EndedByTheServer_IsVisibleWithItsCauseAndOffersRetry()
        {
            var (recovery, _) = Recovery();

            recovery.Ended("Kicked (duplicate_login)");

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
            Assert.That(recovery.Status.IsVisible, Is.True);
            Assert.That(recovery.Status.CanRetry, Is.True);
            Assert.That(recovery.Status.Caption, Does.Contain("duplicate_login"));
        }

        [Test]
        public void AFailedSessionFlow_EndsTheSessionWithTheExceptionMessage()
        {
            var endpoint = new FakeEndpoint { ConnectError = new InvalidOperationException("gateway said no") };
            var (recovery, _) = Recovery(endpoint);
            var flow = new MainSessionFlow();
            flow.RunAsync(endpoint, "dev", "map_01", false, null, null, _ => { }, _ => { }, CancellationToken.None)
                .GetAwaiter().GetResult();

            recovery.FlowFinished(flow);

            Assert.That(flow.CurrentPhase, Is.EqualTo(MainSessionFlow.Phase.Failed));
            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
            Assert.That(recovery.Status.Cause, Is.EqualTo("gateway said no"));
        }

        [Test]
        public void ReconnectingIsShownWithoutRetry()
        {
            var (recovery, _) = Recovery();

            recovery.Reconnecting();

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Reconnecting));
            Assert.That(recovery.Status.CanRetry, Is.False);
        }

        [Test]
        public void Retry_RunsAFreshFlowThatReachesInWorld_AndClearsTheOverlay()
        {
            var (recovery, endpoint) = Recovery();
            recovery.Ended("Kicked (duplicate_login)");

            recovery.RetryAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(endpoint.Connects, Is.EqualTo(1));
            Assert.That(endpoint.UserId, Is.EqualTo("user-1"), "the fresh flow connected");
            Assert.That(recovery.Status.IsVisible, Is.False);
        }

        [Test]
        public void AFailedRetry_EndsAgainWithTheNewCauseAndCanBeRetried()
        {
            var endpoint = new FakeEndpoint { ConnectError = new InvalidOperationException("still down") };
            var (recovery, _) = Recovery(endpoint);
            recovery.Ended("first");

            recovery.RetryAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
            Assert.That(recovery.Status.Cause, Is.EqualTo("still down"));
            Assert.That(recovery.Status.CanRetry, Is.True);

            endpoint.ConnectError = null;
            recovery.RetryAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(recovery.Status.IsVisible, Is.False);
        }

        [Test]
        public void Retry_WhenNotEnded_DoesNothing()
        {
            var (recovery, endpoint) = Recovery();

            recovery.RetryAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(endpoint.Connects, Is.EqualTo(0));
        }

        [Test]
        public void ADoubleRetry_RunsOneFlow()
        {
            var hold = new TaskCompletionSource<bool>();
            var endpoint = new FakeEndpoint { HoldConnect = hold.Task };
            var (recovery, _) = Recovery(endpoint);
            recovery.Ended("lost");

            var first = recovery.RetryAsync(CancellationToken.None);
            var second = recovery.RetryAsync(CancellationToken.None);
            Assert.That(recovery.Status.CanRetry, Is.False, "the button is off while a retry runs");
            hold.SetResult(true);
            Task.WhenAll(first, second).GetAwaiter().GetResult();

            Assert.That(endpoint.Connects, Is.EqualTo(1));
        }

        // ── view model ───────────────────────────────────────────────────

        [Test]
        public void TheViewModel_MirrorsStatusChanges_AndRetryReachesInWorld()
        {
            var (recovery, endpoint) = Recovery();
            using (var model = new SessionStatusViewModel(recovery, CancellationToken.None))
            {
                Assert.That(model.IsVisible, Is.False, "the overlay starts hidden");
                Assert.That(model.Retry.CanExecute, Is.False, "nothing to retry while playing");

                recovery.Ended("Kicked (duplicate_login)");
                Assert.That(model.IsVisible, Is.True);
                Assert.That(model.Caption, Does.Contain("duplicate_login"));
                Assert.That(model.CanRetry, Is.True);
                Assert.That(model.Retry.CanExecute, Is.True);

                model.Retry.Execute();

                Assert.That(endpoint.Connects, Is.EqualTo(1));
                Assert.That(model.IsVisible, Is.False, "retry reached the world and hid the overlay");
                Assert.That(model.Retry.CanExecute, Is.False);
            }
        }

        [Test]
        public void ADisposedViewModel_NoLongerFollowsTheStatus_AndRetryDoesNothing()
        {
            var (recovery, endpoint) = Recovery();
            var model = new SessionStatusViewModel(recovery, CancellationToken.None);
            recovery.Ended("before");
            Assert.That(model.CanRetry, Is.True);
            model.Dispose();
            var shown = model.Status;
            var changes = 0;
            model.propertyChanged += (_, _) => changes++;

            recovery.Ended("late");
            model.Retry.Execute();

            Assert.That(model.Status, Is.SameAs(shown));
            Assert.That(model.Caption, Does.Contain("before"));
            Assert.That(changes, Is.EqualTo(0));
            Assert.That(endpoint.Connects, Is.EqualTo(0));
        }

        [Test]
        public void TheViewModel_RaisesOnlyForARealChange()
        {
            var (recovery, _) = Recovery();
            using (var model = new SessionStatusViewModel(recovery, CancellationToken.None))
            {
                var raised = new List<string>();
                model.propertyChanged += (_, e) => raised.Add(e.propertyName);

                recovery.ConnectRetrying(2, 5);
                CollectionAssert.AreEquivalent(
                    new[] { nameof(SessionStatusViewModel.Caption), nameof(SessionStatusViewModel.IsVisible), nameof(SessionStatusViewModel.Status) },
                    raised, "Connecting is shown, with no Retry on offer (CanRetry stays false)");

                raised.Clear();
                recovery.ConnectRetrying(3, 5);
                CollectionAssert.AreEquivalent(
                    new[] { nameof(SessionStatusViewModel.Caption), nameof(SessionStatusViewModel.Status) },
                    raised, "a new attempt changes the caption, not the visibility");
            }
        }

        [Test]
        public void TheView_BindsTheTree_AndReleasesEveryBindingWhenDestroyed()
        {
            var (recovery, _) = Recovery();
            using (var model = new SessionStatusViewModel(recovery, CancellationToken.None))
            {
                var view = new SessionStatusView();
                Assert.That(view.Root.name, Is.EqualTo(SessionStatusView.RootName));
                Assert.That(view.Root.Q<Label>(SessionStatusView.CaptionName), Is.Not.Null);
                Assert.That(view.Root.Q<Button>(SessionStatusView.RetryName), Is.Not.Null);

                view.Bind(model);
                var bindings = view.Bindings;
                Assert.That(view.IsBound, Is.True);
                Assert.That(bindings.LiveCount, Is.GreaterThan(0));

                view.DestroySelf();

                Assert.That(view.IsBound, Is.False);
                Assert.That(bindings.LiveCount, Is.EqualTo(0), "no binding outlives the view");
            }
        }

        // -- first-connect retry status ---------------------------------

        [Test]
        public void FirstConnectRetry_ShowsConnecting_ThenInWorldClears_ThenEndedOffersRetry()
        {
            var (recovery, _) = Recovery();
            using (var model = new SessionStatusViewModel(recovery, CancellationToken.None))
            {
                recovery.ConnectRetrying(2, 5);

                Assert.That(model.Status.Kind, Is.EqualTo(SessionStatusKind.Connecting));
                Assert.That(model.IsVisible, Is.True);
                Assert.That(model.CanRetry, Is.False);
                Assert.That(model.Caption, Is.EqualTo("Connecting... (attempt 2)"));

                recovery.ConnectRetrying(3, 5);
                Assert.That(model.Caption, Is.EqualTo("Connecting... (attempt 3)"));

                recovery.InWorld();
                Assert.That(model.Status.Kind, Is.EqualTo(SessionStatusKind.Active));
                Assert.That(model.IsVisible, Is.False);

                recovery.Ended("gateway unreachable");
                Assert.That(model.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
                Assert.That(model.CanRetry, Is.True);
            }
        }

        [Test]
        public void ConnectRetry_AfterTheSessionWasInWorld_IsLeftToTheReconnectStatus()
        {
            var (recovery, _) = Recovery();
            recovery.InWorld();
            recovery.Reconnecting();

            recovery.ConnectRetrying(1, 5);

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Reconnecting));
        }

        [Test]
        public void ConnectRetry_AfterInWorldWhileStillActive_StaysActive()
        {
            // The only state where wasInWorld decides: without it the Active kind would pass the
            // kind check and show Connecting over a session that is already playing.
            var (recovery, _) = Recovery();
            recovery.InWorld();

            recovery.ConnectRetrying(1, 5);

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Active));
            Assert.That(recovery.Status.IsVisible, Is.False);
        }

        [Test]
        public async Task ConnectRetry_DuringManualRetry_ShowsConnecting_ThenInWorldClears()
        {
            var (recovery, endpoint) = Recovery();
            recovery.InWorld();
            recovery.Ended("gateway unreachable");
            var gate = new TaskCompletionSource<bool>();
            endpoint.HoldConnect = gate.Task;

            var retry = recovery.RetryAsync(CancellationToken.None);
            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Reconnecting));

            recovery.ConnectRetrying(2, 5);
            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Connecting));
            Assert.That(recovery.Status.Caption, Is.EqualTo("Connecting... (attempt 2)"));
            Assert.That(recovery.Status.CanRetry, Is.False);

            recovery.ConnectRetrying(3, 5);
            Assert.That(recovery.Status.Caption, Is.EqualTo("Connecting... (attempt 3)"));

            gate.SetResult(true);
            await retry;
            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Active));
        }

        [Test]
        public void ConnectRetry_WhenEnded_DoesNotHideTheRetryButton()
        {
            var (recovery, _) = Recovery();
            recovery.Ended("refused");

            recovery.ConnectRetrying(1, 5);

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
            Assert.That(recovery.Status.CanRetry, Is.True);
        }
    }
}
