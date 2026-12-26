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

    /// <summary>EditMode coverage for zone chat ViewModel behavior.</summary>
    public sealed class SocialChatViewModelTests
    {
        /// <summary>Joins the model channel, loads history, filters events, and trims sends.</summary>
        [Test]
        public void ChatLifecycleUsesOnlyTheModelChannel()
        {
            var service = new FakeChatService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, new SocialChatModel("g", "m"), subscriptions);
            Assert.That(service.Joined.Target, Is.EqualTo("zone.g.m"));
            Assert.That(viewModel.Messages.Count, Is.EqualTo(1));
            service.Raise(new ChatMessage("x", ChatChannelId.Zone("g", "other"), "u", "u", "ignored", DateTime.UtcNow));
            Assert.That(viewModel.Messages.Count, Is.EqualTo(1));
            service.Raise(new ChatMessage("y", service.Joined, "u", "u", "received", DateTime.UtcNow));
            Assert.That(viewModel.Messages.Count, Is.EqualTo(2));
            viewModel.Input = "  hello  ";
            viewModel.Send.Execute();
            Assert.That(service.SentText, Is.EqualTo("hello"));
            subscriptions.Dispose();
            Assert.That(service.Left.Target, Is.EqualTo("zone.g.m"));
            service.Raise(new ChatMessage("z", service.Joined, "u", "u", "after close", DateTime.UtcNow));
            Assert.That(viewModel.Messages.Count, Is.EqualTo(2));
        }

        /// <summary>Whitespace-only input sends nothing and keeps the input.</summary>
        [Test]
        public void WhitespaceInputIsNotSent()
        {
            var service = new FakeChatService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, new SocialChatModel("g", "m"), subscriptions);
            viewModel.Input = "   ";
            viewModel.Send.Execute();
            Assert.That(service.SentText, Is.Null);
            Assert.That(viewModel.Input, Is.EqualTo("   "));
            subscriptions.Dispose();
        }

        /// <summary>A successful send clears the input; a failed send shows the error and keeps it.</summary>
        [Test]
        public void SendClearsInputOrShowsError()
        {
            var service = new FakeChatService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, new SocialChatModel("g", "m"), subscriptions);
            viewModel.Input = "hello";
            viewModel.Send.Execute();
            Assert.That(viewModel.Input, Is.Empty);
            service.SendFailure = new InvalidOperationException("rate_limited");
            viewModel.Input = "again";
            viewModel.Send.Execute();
            Assert.That(viewModel.Error, Is.EqualTo("rate_limited"));
            Assert.That(viewModel.Input, Is.EqualTo("again"));
            subscriptions.Dispose();
        }

        /// <summary>A join failure shows in Error instead of escaping the screen lifecycle.</summary>
        [Test]
        public void JoinFailureShowsError()
        {
            var service = new FakeChatService { JoinFailure = new InvalidOperationException("join_failed") };
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            InvokeInitialize(viewModel, new SocialChatModel("g", "m"), subscriptions);
            Assert.That(viewModel.Error, Is.EqualTo("join_failed"));
            Assert.That(viewModel.Messages.Count, Is.Zero);
            subscriptions.Dispose();
        }

        /// <summary>Report on another player's message pushes the report screen with sender, channel target and message id.</summary>
        [Test]
        public void ReportPushesTheScreenWithTheMessage()
        {
            var service = new FakeChatService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            var pushed = new List<ReportPlayerRequest>();
            viewModel.OpenReport = request =>
            {
                pushed.Add(request);
                return UniTask.CompletedTask;
            };
            InvokeInitialize(viewModel, new SocialChatModel("g", "m"), subscriptions);
            var message = new ChatMessage("msg-7", service.Joined, "other", "Other", "rude", DateTime.UtcNow);
            service.Raise(message);
            Assert.That(viewModel.CanReport(message), Is.True);
            viewModel.Report.Execute(message);
            Assert.That(pushed.Count, Is.EqualTo(1));
            Assert.That(pushed[0].TargetUserId, Is.EqualTo("other"));
            Assert.That(pushed[0].TargetDisplayName, Is.EqualTo("Other"));
            Assert.That(pushed[0].ChannelId, Is.EqualTo("zone.g.m"));
            Assert.That(pushed[0].MessageId, Is.EqualTo("msg-7"));
            Assert.That(pushed[0].Reason, Is.Empty);
            Assert.That(pushed[0].Note, Is.Empty);
            subscriptions.Dispose();
        }

        /// <summary>The player's own messages, a message without a sender and no message offer no Report and push nothing.</summary>
        [Test]
        public void OwnMessagesAreNotReportable()
        {
            var service = new FakeChatService();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            var pushes = 0;
            viewModel.OpenReport = request =>
            {
                pushes++;
                return UniTask.CompletedTask;
            };
            var channel = ChatChannelId.Zone("g", "m");
            var own = new ChatMessage("a", channel, "me", "Me", "mine", DateTime.UtcNow);
            var system = new ChatMessage("b", channel, string.Empty, string.Empty, "system", DateTime.UtcNow);
            Assert.That(viewModel.CanReport(own), Is.False);
            Assert.That(viewModel.CanReport(system), Is.False);
            Assert.That(viewModel.CanReport(null), Is.False);
            viewModel.Report.Execute(own);
            viewModel.Report.Execute(system);
            viewModel.Report.Execute(null);
            Assert.That(pushes, Is.Zero);
        }

        /// <summary>A failed push shows its message in Error.</summary>
        [Test]
        public void FailedReportPushShowsError()
        {
            var service = new FakeChatService();
            var viewModel = new SocialChatViewModel(service, new FakeReports("me"));
            viewModel.OpenReport = request => UniTask.FromException(new InvalidOperationException("push_failed"));
            viewModel.Report.Execute(new ChatMessage("a", ChatChannelId.Zone("g", "m"), "other", "Other", "x", DateTime.UtcNow));
            Assert.That(viewModel.Error, Is.EqualTo("push_failed"));
        }

        /// <remarks>
        /// The model overload is selected by its parameter types: the base class also declares a
        /// sealed two-argument OnInitializeAsync, so a lookup by name alone is ambiguous.
        /// </remarks>
        private static void InvokeInitialize(SocialChatViewModel viewModel, SocialChatModel model, ScreenSubscriptions subscriptions)
        {
            var method = typeof(SocialChatViewModel).GetMethod(
                "OnInitializeAsync",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[] { typeof(SocialChatModel), typeof(ScreenSubscriptions), typeof(CancellationToken) },
                null);
            ((UniTask)method.Invoke(viewModel, new object[] { model, subscriptions, CancellationToken.None })).GetAwaiter().GetResult();
        }

        private sealed class FakeChatService : IChatService
        {
            public ChatChannelId Joined { get; private set; }
            public string SentText { get; private set; }
            public Exception JoinFailure { get; set; }
            public Exception SendFailure { get; set; }
            public ChatChannelId Left { get; private set; }
            public event Action<ChatMessage> MessageReceived;
            public event Action<ChatChannelId> ChannelLeft
            {
                add { }
                remove { }
            }

            public UniTask JoinAsync(ChatChannelId channel, CancellationToken cancellationToken = default)
            {
                this.Joined = channel;
                return this.JoinFailure != null ? UniTask.FromException(this.JoinFailure) : UniTask.CompletedTask;
            }

            public UniTask LeaveAsync(ChatChannelId channel, CancellationToken cancellationToken = default)
            {
                this.Left = channel;
                return UniTask.CompletedTask;
            }

            public UniTask<ChatMessage> SendAsync(ChatChannelId channel, string text, CancellationToken cancellationToken = default)
            {
                if (this.SendFailure != null)
                {
                    return UniTask.FromException<ChatMessage>(this.SendFailure);
                }

                this.SentText = text;
                return UniTask.FromResult(new ChatMessage("sent", channel, "me", "me", text, DateTime.UtcNow));
            }

            public UniTask<IReadOnlyList<ChatMessage>> GetHistoryAsync(
                ChatChannelId channel,
                int limit,
                CancellationToken cancellationToken = default)
            {
                IReadOnlyList<ChatMessage> history = new[] { new ChatMessage("history", channel, "u", "u", "history", DateTime.UtcNow) };
                return UniTask.FromResult(history);
            }

            public IReadOnlyCollection<ChatChannelId> JoinedChannels => new[] { this.Joined };

            public void Raise(ChatMessage message) => this.MessageReceived?.Invoke(message);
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
