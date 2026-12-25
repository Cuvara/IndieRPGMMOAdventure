namespace Scripts.UI.Social
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>Zone chat screen state and commands.</summary>
    /// <remarks>The channel is built once from the driver model, and subscriptions end with the screen lifetime.</remarks>
    public sealed class SocialChatViewModel : BaseScreenViewModel<SocialChatModel>
    {
        private readonly IChatService chat;
        private readonly BindableList<ChatMessage> messages = new BindableList<ChatMessage>();
        private ChatChannelId channel;
        private string input = string.Empty;
        private string error = string.Empty;

        /// <summary>Creates the chat screen.</summary>
        public SocialChatViewModel(IChatService chat)
        {
            this.chat = chat ?? throw new ArgumentNullException(nameof(chat));
            this.Send = new UICommand(this.SendMessage);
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

        /// <summary>Closes the screen.</summary>
        public UICommand Close { get; }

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
