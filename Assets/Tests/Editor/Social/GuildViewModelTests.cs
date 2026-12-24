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

    /// <summary>EditMode coverage for guild ViewModel behavior.</summary>
    public sealed class GuildViewModelTests
    {
        /// <summary>Loads members, exposes guild state, and forwards invite and leave intents.</summary>
        [Test]
        public void GuildLifecycleLoadsMembersAndForwardsCommands()
        {
            var service = new FakeGuildService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new GuildViewModel(service);
            InvokeInitialize(viewModel, subscriptions);
            Assert.That(viewModel.HasGuild, Is.True);
            Assert.That(viewModel.Members.Count, Is.EqualTo(1));
            viewModel.InviteUserId = "  user-2  ";
            viewModel.Invite.Execute();
            viewModel.Leave.Execute();
            Assert.That(service.Invited, Is.EqualTo("user-2"));
            Assert.That(service.Left, Is.True);
            subscriptions.Dispose();
        }

        /// <summary>No guild shows the no-guild state with an empty member list.</summary>
        [Test]
        public void NullGuildShowsNoGuildState()
        {
            var service = new FakeGuildService { NoGuild = true };
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new GuildViewModel(service);
            InvokeInitialize(viewModel, subscriptions);
            Assert.That(viewModel.HasGuild, Is.False);
            Assert.That(viewModel.GuildName, Is.EqualTo("No guild"));
            Assert.That(viewModel.Members.Count, Is.Zero);
            viewModel.InviteUserId = "  ";
            viewModel.Invite.Execute();
            Assert.That(service.Invited, Is.Null);
            subscriptions.Dispose();
        }

        /// <summary>A failing invite shows the service error.</summary>
        [Test]
        public void InviteFailureShowsError()
        {
            var service = new FakeGuildService { InviteFailure = new InvalidOperationException("not_admin") };
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new GuildViewModel(service);
            InvokeInitialize(viewModel, subscriptions);
            viewModel.InviteUserId = "user-2";
            viewModel.Invite.Execute();
            Assert.That(viewModel.Error, Is.EqualTo("not_admin"));
            subscriptions.Dispose();
        }

        private static void InvokeInitialize(GuildViewModel viewModel, ScreenSubscriptions subscriptions)
        {
            var method = typeof(GuildViewModel).GetMethod("OnInitializeAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            ((UniTask)method.Invoke(viewModel, new object[] { subscriptions, CancellationToken.None })).GetAwaiter().GetResult();
        }

        private sealed class FakeGuildService : IGuildService
        {
            public string Invited { get; private set; }
            public bool Left { get; private set; }
            public Guild MyGuild => new Guild("guild", "Guild", "", 1, 10);
            public event Action<Guild> MyGuildChanged;

            public UniTask<Guild> CreateAsync(string name, string description, CancellationToken cancellationToken = default)
                => UniTask.FromResult(this.MyGuild);

            public bool NoGuild { get; set; }
            public Exception InviteFailure { get; set; }

            public UniTask InviteAsync(string userId, CancellationToken cancellationToken = default)
            {
                if (this.InviteFailure != null)
                {
                    return UniTask.FromException(this.InviteFailure);
                }

                this.Invited = userId;
                return UniTask.CompletedTask;
            }

            public UniTask<Guild> AcceptInviteAsync(string guildId, CancellationToken cancellationToken = default)
                => UniTask.FromResult(this.MyGuild);

            public UniTask LeaveAsync(CancellationToken cancellationToken = default)
            {
                this.Left = true;
                return UniTask.CompletedTask;
            }

            public UniTask KickAsync(string userId, CancellationToken cancellationToken = default) => UniTask.CompletedTask;
            public UniTask PromoteAsync(string userId, CancellationToken cancellationToken = default) => UniTask.CompletedTask;
            public UniTask DemoteAsync(string userId, CancellationToken cancellationToken = default) => UniTask.CompletedTask;
            public UniTask<GuildPage> ListAsync(string namePrefix, int limit, string cursor, CancellationToken cancellationToken = default)
                => UniTask.FromResult(new GuildPage(Array.Empty<Guild>(), string.Empty));
            public UniTask<GuildDetails> GetAsync(string guildId, CancellationToken cancellationToken = default)
                => UniTask.FromResult(this.Details());
            public UniTask<GuildDetails> GetMyGuildAsync(CancellationToken cancellationToken = default)
                => UniTask.FromResult(this.NoGuild ? null : this.Details());

            private GuildDetails Details()
            {
                IReadOnlyList<GuildMember> members = new[] { new GuildMember("one", "One", GuildRole.Member, true) };
                return new GuildDetails(this.MyGuild, members);
            }
        }
    }
}
