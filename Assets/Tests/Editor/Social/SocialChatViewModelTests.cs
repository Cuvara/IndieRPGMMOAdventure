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

    /// <summary>EditMode coverage for zone chat ViewModel behavior.</summary>
    public sealed class SocialChatViewModelTests
    {
        /// <summary>Joins the model channel, loads history, filters events, and trims sends.</summary>
        [Test]
        public void ChatLifecycleUsesOnlyTheModelChannel()
        {
            var service = new FakeChatService();
            var subscriptions = new ScreenSubscriptions();
            var viewModel = new SocialChatViewModel(service);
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
            var viewModel = new SocialChatViewModel(service);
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
            var viewModel = new SocialChatViewModel(service);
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
            var viewModel = new SocialChatViewModel(service);
            InvokeInitialize(viewModel, new SocialChatModel("g", "m"), subscriptions);
            Assert.That(viewModel.Error, Is.EqualTo("join_failed"));
            Assert.That(viewModel.Messages.Count, Is.Zero);
            subscriptions.Dispose();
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
    }
}
