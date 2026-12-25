// The friends and chat ViewModel tests (NDC.Tests.Editor.Social) replace OpenReport, the
// internal seam that pushes the report screen, so they run without a navigator.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("NDC.Tests.Editor.Social")]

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

    /// <summary>Friends list screen state and commands.</summary>
    /// <remarks>
    /// <para>Server events refresh the complete list so presence and relationship state stay authoritative.</para>
    /// <para><b>Report.</b> Each row other than the player's own offers <see cref="Report"/>, which pushes
    /// the report-player screen with the row's user id and name (<see cref="CanReport"/> decides the
    /// row's button; the player's id comes from <see cref="IReportPlayerClient.UserId"/>).</para>
    /// </remarks>
    public sealed class FriendsViewModel : BaseScreenViewModel
    {
        private readonly IFriendsService friends;
        private readonly IReportPlayerClient reports;
        private string userId = string.Empty;
        private string error = string.Empty;
        private int refreshGeneration;

        /// <summary>Creates the friends screen.</summary>
        /// <param name="friends">The friends service.</param>
        /// <param name="reports">The report seam; only its <see cref="IReportPlayerClient.UserId"/> is read here.</param>
        public FriendsViewModel(IFriendsService friends, IReportPlayerClient reports)
        {
            this.friends = friends ?? throw new ArgumentNullException(nameof(friends));
            this.reports = reports ?? throw new ArgumentNullException(nameof(reports));
            this.OpenReport = request => this.Nav.PushAsync<ReportPlayerViewModel, ReportPlayerRequest>(request);
            this.Add = new UICommand(this.AddFriend);
            this.Accept = new UICommand<string>(this.AcceptFriend);
            this.Remove = new UICommand<string>(this.RemoveFriend);
            this.Report = new UICommand<Friend>(this.ReportFriend);
            this.Close = new UICommand(() => this.Nav.PopAsync().Forget());
        }

        /// <summary>Friend and invite rows.</summary>
        public BindableList<Friend> Items { get; } = new BindableList<Friend>();

        /// <summary>User id to add.</summary>
        [CreateProperty]
        public string UserId
        {
            get => this.userId;
            set => this.Set(ref this.userId, value ?? string.Empty);
        }

        /// <summary>The last service error, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>Adds the entered user.</summary>
        public UICommand Add { get; }

        /// <summary>Accepts an incoming invite.</summary>
        public UICommand<string> Accept { get; }

        /// <summary>Removes a friend or invite.</summary>
        public UICommand<string> Remove { get; }

        /// <summary>Opens the report-player screen for a row. Does nothing for the player's own row.</summary>
        public UICommand<Friend> Report { get; }

        /// <summary>Closes the screen.</summary>
        public UICommand Close { get; }

        /// <summary>
        /// Pushes the report screen. Defaults to the navigator; internal so EditMode tests run without one.
        /// </summary>
        internal Func<ReportPlayerRequest, UniTask> OpenReport { get; set; }

        /// <summary>
        /// True when <paramref name="friend"/> can be reported from this screen: it has a user id and
        /// it is not the signed-in player.
        /// </summary>
        public bool CanReport(Friend friend)
        {
            return friend != null
                && !string.IsNullOrWhiteSpace(friend.UserId)
                && !string.Equals(friend.UserId, this.reports.UserId, StringComparison.Ordinal);
        }

        /// <inheritdoc />
        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.friends.FriendChanged += this.OnFriendChanged;
            this.friends.PresenceChanged += this.OnPresenceChanged;
            subscriptions.AddAction(() =>
            {
                this.friends.FriendChanged -= this.OnFriendChanged;
                this.friends.PresenceChanged -= this.OnPresenceChanged;
            });
            this.RequestRefresh(cancellationToken);
            return UniTask.CompletedTask;
        }

        private void OnFriendChanged(Friend friend)
        {
            this.RequestRefresh(this.Lifetime);
        }

        private void OnPresenceChanged(string friendId, bool online)
        {
            this.RequestRefresh(this.Lifetime);
        }

        private void RequestRefresh(CancellationToken cancellationToken)
        {
            var generation = ++this.refreshGeneration;
            this.RefreshAsync(cancellationToken, generation).Forget();
        }

        private async UniTask RefreshAsync(CancellationToken cancellationToken, int generation)
        {
            try
            {
                var items = await this.friends.ListAsync(cancellationToken);
                if (generation != this.refreshGeneration || cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                this.Items.ReplaceAll(items);
                this.Error = string.Empty;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                if (generation == this.refreshGeneration)
                {
                    this.Error = exception.Message;
                }
            }
        }

        private void AddFriend()
        {
            var id = this.UserId.Trim();
            if (id.Length == 0)
            {
                return;
            }

            this.AddAsync(id).Forget();
        }

        private void AcceptFriend(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            this.AcceptAsync(id).Forget();
        }

        private void RemoveFriend(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            this.RemoveAsync(id).Forget();
        }

        private void ReportFriend(Friend friend)
        {
            if (!this.CanReport(friend))
            {
                return;
            }

            this.RunAsync(() => this.OpenReport(new ReportPlayerRequest(friend.UserId, friend.Username))).Forget();
        }

        private async UniTask AddAsync(string id)
        {
            await this.RunAsync(() => this.friends.AddAsync(id, this.Lifetime));
        }

        private async UniTask AcceptAsync(string id)
        {
            await this.RunAsync(() => this.friends.AcceptAsync(id, this.Lifetime));
        }

        private async UniTask RemoveAsync(string id)
        {
            await this.RunAsync(() => this.friends.RemoveAsync(id, this.Lifetime));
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
