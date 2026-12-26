namespace Scripts.UI.Social
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Social.Report;
    using Unity.Properties;

    /// <summary>Zone chat screen state and commands.</summary>
    /// <remarks>
    /// <para>The channel is built once from the driver model, and subscriptions end with the screen lifetime.</para>
    /// <para><b>Report.</b> Each message not sent by the player offers <see cref="Report"/>, which pushes
    /// the report-player screen with the sender, the channel's join target and the message id
    /// (<see cref="CanReport"/> decides the row's button; the player's id comes from
    /// <see cref="IReportPlayerClient.UserId"/>).</para>
    /// </remarks>
    public sealed class SocialChatViewModel : BaseScreenViewModel<SocialChatModel>
    {
        private readonly IChatService chat;
        private readonly IReportPlayerClient reports;
        private readonly BindableList<ChatMessage> messages = new BindableList<ChatMessage>();
        private ChatChannelId channel;
        private string input = string.Empty;
        private string error = string.Empty;

        /// <summary>Creates the chat screen.</summary>
        /// <param name="chat">The chat service.</param>
        /// <param name="reports">The report seam; only its <see cref="IReportPlayerClient.UserId"/> is read here.</param>
        public SocialChatViewModel(IChatService chat, IReportPlayerClient reports)
        {
            this.chat = chat ?? throw new ArgumentNullException(nameof(chat));
            this.reports = reports ?? throw new ArgumentNullException(nameof(reports));
            this.OpenReport = request => this.Nav.PushAsync<ReportPlayerViewModel, ReportPlayerRequest>(request);
            this.Send = new UICommand(this.SendMessage);
            this.Report = new UICommand<ChatMessage>(this.ReportMessage);
            this.Close = new UICommand(() => this.Nav.PopAsync().Forget());
        }

        /// <summary>Messages received for the current zone.</summary>
        public BindableList<ChatMessage> Messages => this.messages;

        /// <summary>Current input text.</summary>
        [CreateProperty]
        public string Input
        {
            get => this.input;
            set => this.Set(ref this.input, value ?? string.Empty);
        }

        /// <summary>The last service error, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>Sends the trimmed input.</summary>
        public UICommand Send { get; }

        /// <summary>Opens the report-player screen for a message. Does nothing for the player's own messages.</summary>
        public UICommand<ChatMessage> Report { get; }

        /// <summary>Closes the screen.</summary>
        public UICommand Close { get; }

        /// <summary>
        /// Pushes the report screen. Defaults to the navigator; internal so EditMode tests run without one.
        /// </summary>
        internal Func<ReportPlayerRequest, UniTask> OpenReport { get; set; }

        /// <summary>
        /// True when <paramref name="message"/> can be reported from this screen: it has a sender and
        /// the sender is not the signed-in player.
        /// </summary>
        public bool CanReport(ChatMessage message)
        {
            return message != null
                && !string.IsNullOrWhiteSpace(message.SenderUserId)
                && !string.Equals(message.SenderUserId, this.reports.UserId, StringComparison.Ordinal);
        }

        /// <summary>The channel selected during initialization.</summary>
        public ChatChannelId Channel => this.channel;

        /// <inheritdoc />
        protected override async UniTask OnInitializeAsync(
            SocialChatModel model,
            ScreenSubscriptions subscriptions,
            CancellationToken cancellationToken)
        {
            this.channel = ChatChannelId.Zone(model.GameId, model.MapId);
            this.chat.MessageReceived += this.OnMessageReceived;
            subscriptions.AddAction(() => this.chat.MessageReceived -= this.OnMessageReceived);
            subscriptions.AddAction(() => this.LeaveAsync().Forget());
            try
            {
                await this.chat.JoinAsync(this.channel, cancellationToken);
                var history = await this.chat.GetHistoryAsync(this.channel, 100, cancellationToken);
                this.messages.ReplaceAll(history);
                this.Error = string.Empty;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                this.Error = exception.Message;
            }
        }

        private async UniTask LeaveAsync()
        {
            try
            {
                await this.chat.LeaveAsync(this.channel);
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("[Social] zone chat leave failed: " + exception.Message);
            }
        }

        private void OnMessageReceived(ChatMessage message)
        {
            if (message != null && message.Channel == this.channel)
            {
                this.messages.Add(message);
            }
        }

        private void ReportMessage(ChatMessage message)
        {
            if (!this.CanReport(message))
            {
                return;
            }

            // ChatMessage carries only the chat join target (e.g. zone.<game>.<map>), not Nakama's
            // channel id, so the target is what the report sends as channel_id. It pairs with message_id.
            var request = new ReportPlayerRequest(
                message.SenderUserId,
                message.SenderUsername,
                channelId: message.Channel.Target,
                messageId: message.MessageId);
            this.OpenReportAsync(request).Forget();
        }

        private async UniTask OpenReportAsync(ReportPlayerRequest request)
        {
            try
            {
                await this.OpenReport(request);
            }
            catch (OperationCanceledException) when (this.Lifetime.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                this.Error = exception.Message;
            }
        }

        private void SendMessage()
        {
            var text = this.Input.Trim();
            if (text.Length == 0)
            {
                return;
            }

            this.SendAsync(text).Forget();
        }

        private async UniTask SendAsync(string text)
        {
            try
            {
                await this.chat.SendAsync(this.channel, text, this.Lifetime);
                this.Input = string.Empty;
                this.Error = string.Empty;
            }
            catch (OperationCanceledException) when (this.Lifetime.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                this.Error = exception.Message;
            }
        }
    }
}
