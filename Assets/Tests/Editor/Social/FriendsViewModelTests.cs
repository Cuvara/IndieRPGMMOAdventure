namespace NDC.Tests.Editor.Social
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

    /// <summary>EditMode coverage for friends ViewModel behavior.</summary>
    public sealed class FriendsViewModelTests
    {
        /// <summary>Loads rows and forwards trimmed add, accept, and remove intents.</summary>
        [Test]
        public void FriendsLifecycleRefreshesAndForwardsCommands()
        {
            var service = new FakeFriendsService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new FriendsViewModel(service);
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
            var viewModel = new FriendsViewModel(service);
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
            var viewModel = new FriendsViewModel(service);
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
    }
}
