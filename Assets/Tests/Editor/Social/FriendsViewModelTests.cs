namespace Tests.Editor.Social
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Social;
    using Scripts.UI.Social.Report;

    /// <summary>EditMode coverage for friends ViewModel behavior.</summary>
    public sealed class FriendsViewModelTests
    {
        /// <summary>Loads rows and forwards trimmed add, accept, and remove intents.</summary>
        [Test]
        public void FriendsLifecycleRefreshesAndForwardsCommands()
        {
            var service = new FakeFriendsService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new FriendsViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, subscriptions);
            Assert.That(viewModel.Items.Count, Is.EqualTo(1));
            viewModel.UserId = "  user-2  ";
            viewModel.Add.Execute();
            viewModel.Accept.Execute("incoming");
            viewModel.Remove.Execute("old");
            Assert.That(service.Added, Is.EqualTo("user-2"));
            Assert.That(service.Accepted, Is.EqualTo("incoming"));
            Assert.That(service.Removed, Is.EqualTo("old"));
            subscriptions.Dispose();
        }

        /// <summary>Relationship and presence events re-list; a failing list shows the error.</summary>
        [Test]
        public void EventsRefreshAndFailuresShowError()
        {
            var service = new FakeFriendsService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new FriendsViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, subscriptions);
            Assert.That(service.ListCalls, Is.EqualTo(1));
            service.RaiseFriendChanged();
            service.RaisePresenceChanged();
            Assert.That(service.ListCalls, Is.EqualTo(3));
            service.ListFailure = new InvalidOperationException("list_failed");
            service.RaiseFriendChanged();
            Assert.That(viewModel.Error, Is.EqualTo("list_failed"));
            subscriptions.Dispose();
            service.ListFailure = null;
            service.RaiseFriendChanged();
            Assert.That(service.ListCalls, Is.EqualTo(4));
        }

        /// <summary>An empty add input and an empty row id send nothing.</summary>
        [Test]
        public void EmptyIdsAreIgnored()
        {
            var service = new FakeFriendsService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new FriendsViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, subscriptions);
            viewModel.UserId = "   ";
            viewModel.Add.Execute();
            viewModel.Accept.Execute(" ");
            viewModel.Remove.Execute(null);
            Assert.That(service.Added, Is.Null);
            Assert.That(service.Accepted, Is.Null);
            Assert.That(service.Removed, Is.Null);
            subscriptions.Dispose();
        }

        /// <summary>Report on another player's row pushes the report screen with that row's id and name only.</summary>
        [Test]
        public void ReportPushesTheScreenWithTheRowTarget()
        {
            var service = new FakeFriendsService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new FriendsViewModel(service, new FakeReports("me"));
            var pushed = new List<ReportPlayerRequest>();
            viewModel.OpenReport = request =>
            {
                pushed.Add(request);
                return UniTask.CompletedTask;
            };
            InvokeInitialize(viewModel, subscriptions);
            var friend = viewModel.Items[0];
            Assert.That(viewModel.CanReport(friend), Is.True);
            viewModel.Report.Execute(friend);
            Assert.That(pushed.Count, Is.EqualTo(1));
            Assert.That(pushed[0].TargetUserId, Is.EqualTo("one"));
            Assert.That(pushed[0].TargetDisplayName, Is.EqualTo("One"));
            Assert.That(pushed[0].Reason, Is.Empty);
            Assert.That(pushed[0].Note, Is.Empty);
            Assert.That(pushed[0].ChannelId, Is.Empty);
            Assert.That(pushed[0].MessageId, Is.Empty);
            subscriptions.Dispose();
        }

        /// <summary>The player's own row, a row without an id and no row offer no Report and push nothing.</summary>
        [Test]
        public void OwnRowIsNotReportable()
        {
            var service = new FakeFriendsService();
            var viewModel = new FriendsViewModel(service, new FakeReports("me"));
            var pushes = 0;
            viewModel.OpenReport = request =>
            {
                pushes++;
                return UniTask.CompletedTask;
            };
            var own = new Friend("me", "Me", FriendState.Friend, DateTime.UtcNow, true);
            var blank = new Friend(" ", "Nobody", FriendState.Friend, DateTime.UtcNow, false);
            Assert.That(viewModel.CanReport(own), Is.False);
            Assert.That(viewModel.CanReport(blank), Is.False);
            Assert.That(viewModel.CanReport(null), Is.False);
            viewModel.Report.Execute(own);
            viewModel.Report.Execute(blank);
            viewModel.Report.Execute(null);
            Assert.That(pushes, Is.Zero);
        }

        /// <summary>A failed push shows its message in Error.</summary>
        [Test]
        public void FailedReportPushShowsError()
        {
            var service = new FakeFriendsService();
            var viewModel = new FriendsViewModel(service, new FakeReports("me"));
            viewModel.OpenReport = request => UniTask.FromException(new InvalidOperationException("push_failed"));
            viewModel.Report.Execute(new Friend("one", "One", FriendState.Friend, DateTime.UtcNow, true));
            Assert.That(viewModel.Error, Is.EqualTo("push_failed"));
        }

        private static void InvokeInitialize(FriendsViewModel viewModel, ScreenSubscriptions subscriptions)
        {
            var method = typeof(FriendsViewModel).GetMethod("OnInitializeAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            ((UniTask)method.Invoke(viewModel, new object[] { subscriptions, CancellationToken.None })).GetAwaiter().GetResult();
        }

        private sealed class FakeFriendsService : IFriendsService
        {
            public string Added { get; private set; }
            public string Accepted { get; private set; }
            public string Removed { get; private set; }
            public event Action<Friend> FriendChanged;
            public event Action<string, bool> PresenceChanged;

            public int ListCalls { get; private set; }
            public Exception ListFailure { get; set; }

            public void RaiseFriendChanged() => this.FriendChanged?.Invoke(null);

            public void RaisePresenceChanged() => this.PresenceChanged?.Invoke("one", false);

            public UniTask<IReadOnlyList<Friend>> ListAsync(CancellationToken cancellationToken = default)
            {
                this.ListCalls++;
                if (this.ListFailure != null)
                {
                    return UniTask.FromException<IReadOnlyList<Friend>>(this.ListFailure);
                }

                IReadOnlyList<Friend> rows = new[] { new Friend("one", "One", FriendState.Friend, DateTime.UtcNow, true) };
                return UniTask.FromResult(rows);
            }

            public UniTask AddAsync(string userId, CancellationToken cancellationToken = default)
            {
                this.Added = userId;
                return UniTask.CompletedTask;
            }

            public UniTask AcceptAsync(string userId, CancellationToken cancellationToken = default)
            {
                this.Accepted = userId;
                return UniTask.CompletedTask;
            }

            public UniTask RemoveAsync(string userId, CancellationToken cancellationToken = default)
            {
                this.Removed = userId;
                return UniTask.CompletedTask;
            }

            public UniTask BlockAsync(string userId, CancellationToken cancellationToken = default) => UniTask.CompletedTask;
        }

        private sealed class FakeReports : IReportPlayerClient
        {
            public FakeReports(string userId)
            {
                this.UserId = userId;
            }

            public string UserId { get; }

            public UniTask<string> ReportAsync(ReportPlayerRequest request, CancellationToken cancellationToken)
            {
                throw new NotSupportedException("The list screens only push the report screen; they never file a report.");
            }
        }
    }
}
