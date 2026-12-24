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

    /// <summary>Guild screen state and commands.</summary>
    /// <remarks>Guild details are refreshed from the service so the null guild state is explicit.</remarks>
    public sealed class GuildViewModel : BaseScreenViewModel
    {
        private readonly IGuildService guild;
        private GuildDetails details;
        private string inviteUserId = string.Empty;
        private string error = string.Empty;

        /// <summary>Creates the guild screen.</summary>
        public GuildViewModel(IGuildService guild)
        {
            this.guild = guild ?? throw new ArgumentNullException(nameof(guild));
            this.Invite = new UICommand(this.InviteUser);
            this.Leave = new UICommand(this.LeaveGuild);
            this.Close = new UICommand(() => this.Nav.PopAsync().Forget());
        }

        /// <summary>Current guild members.</summary>
        public BindableList<GuildMember> Members { get; } = new BindableList<GuildMember>();

        /// <summary>Current guild name or a no-guild label.</summary>
        [CreateProperty]
        public string GuildName => this.details?.Guild?.DisplayName ?? "No guild";

        /// <summary>Whether a guild is currently present.</summary>
        [CreateProperty]
        public bool HasGuild => this.details?.Guild != null;

        /// <summary>User id to invite.</summary>
        [CreateProperty]
        public string InviteUserId
        {
            get => this.inviteUserId;
            set => this.Set(ref this.inviteUserId, value ?? string.Empty);
        }

        /// <summary>The last service error, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>Invites the entered user.</summary>
        public UICommand Invite { get; }

        /// <summary>Leaves the current guild.</summary>
        public UICommand Leave { get; }

        /// <summary>Closes the screen.</summary>
        public UICommand Close { get; }

        /// <inheritdoc />
        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.guild.MyGuildChanged += this.OnGuildChanged;
            subscriptions.AddAction(() => this.guild.MyGuildChanged -= this.OnGuildChanged);
            this.RefreshAsync(cancellationToken).Forget();
            return UniTask.CompletedTask;
        }

        private void OnGuildChanged(Guild guildValue)
        {
            this.RefreshAsync(this.Lifetime).Forget();
        }

        private async UniTask RefreshAsync(CancellationToken cancellationToken)
        {
            try
            {
                this.details = await this.guild.GetMyGuildAsync(cancellationToken);
                this.Members.ReplaceAll(this.details?.Members ?? Array.Empty<GuildMember>());
                this.NotifyAlso(nameof(this.GuildName), nameof(this.HasGuild));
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

        private void InviteUser()
        {
            var id = this.InviteUserId.Trim();
            if (id.Length == 0)
            {
                return;
            }

            this.InviteAsync(id).Forget();
        }

        private void LeaveGuild()
        {
            this.LeaveAsync().Forget();
        }

        private async UniTask InviteAsync(string id)
        {
            await this.RunAsync(() => this.guild.InviteAsync(id, this.Lifetime));
        }

        private async UniTask LeaveAsync()
        {
            await this.RunAsync(() => this.guild.LeaveAsync(this.Lifetime));
        }

        private async UniTask RunAsync(Func<UniTask> operation)
        {
            try
            {
                await operation();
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
