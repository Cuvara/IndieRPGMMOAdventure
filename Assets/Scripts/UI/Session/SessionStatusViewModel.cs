namespace Scripts.UI.Session
{
    using System;
    using System.Threading;
    using Cuvara.UIToolkit.ViewModel;
    using Scripts.Session;
    using Unity.Properties;

    /// <summary>
    /// The session-status overlay's ViewModel (MVVM, com.cuvara.uitoolkit): what the player is
    /// told about a session that is reconnecting or has ended, and the Retry command.
    /// <see cref="SessionStatusView"/> binds to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Plain C# — no UI Toolkit element — so it is tested without a panel. It follows
    /// <see cref="SessionRecovery.StatusChanged"/> and mirrors the status into notifying
    /// properties; a write of an unchanged value raises nothing (the <c>Set</c> guard).
    /// <see cref="Retry"/> starts a fresh session through <see cref="SessionRecovery.RetryAsync"/>.
    /// </para>
    /// <para>
    /// The overlay is not a navigator screen (it must show while no screen is open, including
    /// over the Login screen), so this derives <see cref="BindableViewModel"/> directly and the
    /// session driver owns its lifetime: <see cref="Dispose"/> unsubscribes.
    /// </para>
    /// </remarks>
    public sealed class SessionStatusViewModel : BindableViewModel, IDisposable
    {
        private readonly SessionRecovery recovery;
        private readonly CancellationToken lifetime;
        private SessionStatus status = SessionStatus.Active;
        private string caption = string.Empty;
        private bool isVisible;
        private bool canRetry;
        private bool disposed;

        /// <param name="recovery">Source of the status, and what Retry runs.</param>
        /// <param name="lifetime">Cancels a Retry in flight when the owning scope ends.</param>
        public SessionStatusViewModel(SessionRecovery recovery, CancellationToken lifetime)
        {
            this.recovery = recovery ?? throw new ArgumentNullException(nameof(recovery));
            this.lifetime = lifetime;

            // Before the first Show, so a bound view never sees a command that cannot yet answer.
            this.Retry = new UICommand(this.OnRetry, () => this.canRetry);

            this.Show(this.recovery.Status);
            this.recovery.StatusChanged += this.Show;
        }

        /// <summary>The status last shown. Read by tests and by the driver; the View binds the properties below.</summary>
        public SessionStatus Status => this.status;

        /// <summary>The cause (or progress) line; empty while the overlay is hidden.</summary>
        [CreateProperty]
        public string Caption
        {
            get => this.caption;
            private set => this.Set(ref this.caption, value);
        }

        /// <summary>False while the session is playing: the overlay is hidden.</summary>
        [CreateProperty]
        public bool IsVisible
        {
            get => this.isVisible;
            private set => this.Set(ref this.isVisible, value);
        }

        /// <summary>Whether Retry is on offer: only for an ended session with no retry already running.</summary>
        [CreateProperty]
        public bool CanRetry
        {
            get => this.canRetry;
            private set
            {
                if (this.Set(ref this.canRetry, value)) this.Retry.RaiseCanExecuteChanged();
            }
        }

        /// <summary>Starts a fresh session as the same user; ignored while <see cref="CanRetry"/> is false.</summary>
        public UICommand Retry { get; }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.recovery.StatusChanged -= this.Show;
        }

        private void Show(SessionStatus next)
        {
            next ??= SessionStatus.Active;
            var changed = !ReferenceEquals(this.status, next);
            this.status = next;

            var visible = next.IsVisible;
            this.Caption = visible ? next.Caption : string.Empty;
            this.CanRetry = visible && next.CanRetry;
            this.IsVisible = visible;

            // Last, so a listener that reads Status finds the properties already in step with it.
            if (changed) this.Notify(nameof(this.Status));
        }

        private async void OnRetry()
        {
            if (this.disposed) return;

            // async void: this is a command handler. RetryAsync reports its own failures through
            // the status, so nothing escapes.
            await this.recovery.RetryAsync(this.lifetime);
        }
    }
}
