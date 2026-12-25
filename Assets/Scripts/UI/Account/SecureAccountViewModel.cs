namespace Scripts.UI.Account
{
    using System;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>
    /// The in-world "Secure your account" popup's ViewModel (MVVM, com.cuvara.uitoolkit 0.12):
    /// shows whether the account has a recovery email and links one with
    /// <see cref="IAccountService.LinkEmailAsync"/>. The popup has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>State is loaded on open.</b> <see cref="OnInitializeAsync"/> starts
    /// <see cref="LoadAsync"/> on the screen's lifetime token without awaiting it, so the popup
    /// shows at once with <see cref="Busy"/> set. A linked email sets <see cref="Linked"/>; a
    /// device-only account enables <see cref="Link"/>; no session shows
    /// <see cref="AccountMessages.NoSession"/>. When the load fails the state is unknown and
    /// <see cref="Link"/> stays disabled; reopening the popup retries.</para>
    /// <para><b>Credentials stay in two properties.</b> <see cref="Email"/> and
    /// <see cref="Password"/> are never logged and never copied into <see cref="Error"/> or
    /// <see cref="Status"/>; only the linked address, which belongs to the player, is shown in
    /// <see cref="Status"/>. The password is cleared after a successful link.</para>
    /// <para><b>Closing the popup cancels a pending request</b>: a cancelled request sets no
    /// error. No UI Toolkit type is used here: <see cref="SecureAccountView"/> is the only layer
    /// that knows UI Toolkit.</para>
    /// </remarks>
    public sealed class SecureAccountViewModel : BasePopupViewModel
    {
        public const string NotSecuredStatus =
            "Your account is not secured yet. Link an email and password to recover it on another device.";

        private const string SecuredPrefix = "Secured with ";
        private const string JustSecuredPrefix = "Account secured. You can recover it on any device with ";

        private readonly IAccountService service;
        private string email = string.Empty;
        private string password = string.Empty;
        private string status = string.Empty;
        private string error = string.Empty;
        private bool busy;
        private bool linked;
        private bool loaded;

        /// <param name="service">Reads and links the account's recovery email.</param>
        public SecureAccountViewModel(IAccountService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.ClosePopup = () => this.Close();

            this.Link = this.AsyncCommand(this.LinkAsync, this.CanLink);
            this.CloseCommand = new UICommand(() => this.ClosePopup());
        }

        /// <summary>The email field (two-way). Never logged, never shown in <see cref="Error"/>.</summary>
        [CreateProperty]
        public string Email
        {
            get => this.email;
            set => this.Set(ref this.email, value ?? string.Empty);
        }

        /// <summary>The password field (two-way). Never logged, never shown anywhere but the masked field.</summary>
        [CreateProperty]
        public string Password
        {
            get => this.password;
            set => this.Set(ref this.password, value ?? string.Empty);
        }

        /// <summary>Whether the account is secured, and with which address once it is.</summary>
        [CreateProperty]
        public string Status
        {
            get => this.status;
            private set => this.Set(ref this.status, value ?? string.Empty);
        }

        /// <summary>The last failure, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>True while the state loads or a link request is in flight.</summary>
        [CreateProperty]
        public bool Busy
        {
            get => this.busy;
            private set
            {
                if (!this.Set(ref this.busy, value)) return;

                this.NotifyAlso(nameof(this.Idle), nameof(this.CanEdit));
                this.Link.RaiseCanExecuteChanged();
            }
        }

        /// <summary>The inverse of <see cref="Busy"/>.</summary>
        [CreateProperty]
        public bool Idle => !this.busy;

        /// <summary>True once the account has a recovery email; <see cref="Link"/> is then disabled for good.</summary>
        [CreateProperty]
        public bool Linked
        {
            get => this.linked;
            private set
            {
                if (!this.Set(ref this.linked, value)) return;

                this.NotifyAlso(nameof(this.CanEdit));
                this.Link.RaiseCanExecuteChanged();
            }
        }

        /// <summary>True while the email and password fields are editable: the same condition as <see cref="Link"/>.</summary>
        [CreateProperty]
        public bool CanEdit => this.CanLink();

        /// <summary>Links <see cref="Email"/> and <see cref="Password"/> to the account. Enabled while idle, loaded and not <see cref="Linked"/>.</summary>
        public AsyncUICommand Link { get; }

        /// <summary>Closes the popup.</summary>
        public UICommand CloseCommand { get; }

        /// <summary>
        /// Closes the popup. Defaults to the navigator's pop; internal so EditMode tests replace
        /// it and run without a navigator.
        /// </summary>
        internal Action ClosePopup { get; set; }

        /// <summary>
        /// Loads the account's recovery-email state. Started by <see cref="OnInitializeAsync"/>;
        /// internal so EditMode tests run it without a navigator. Never throws.
        /// </summary>
        internal async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            if (this.busy || cancellationToken.IsCancellationRequested) return;

            this.Error = string.Empty;
            if (!this.service.HasSession)
            {
                this.ShowNoSession();
                return;
            }

            this.Busy = true;
            string recoveryEmail;
            try
            {
                recoveryEmail = await this.service.GetRecoveryEmailAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                this.Busy = false;
                return;
            }
            catch (AccountException exception) when (exception.Failure == AccountFailure.NoSession)
            {
                this.Busy = false;
                this.ShowNoSession();
                return;
            }
            catch (Exception exception)
            {
                this.Error = AccountMessages.For(exception);
                this.Busy = false;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                this.Busy = false;
                return;
            }

            this.loaded = true;
            if (string.IsNullOrEmpty(recoveryEmail))
            {
                this.Status = NotSecuredStatus;
                this.Linked = false;
            }
            else
            {
                this.Status = SecuredPrefix + recoveryEmail;
                this.Linked = true;
            }

            this.Busy = false;
            this.NotifyAlso(nameof(this.CanEdit));
            this.Link.RaiseCanExecuteChanged();
        }

        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.LoadAsync(cancellationToken).Forget();
            return UniTask.CompletedTask;
        }

        private bool CanLink()
        {
            return !this.busy && this.loaded && !this.linked;
        }

        private void ShowNoSession()
        {
            this.loaded = false;
            this.Status = string.Empty;
            this.Error = AccountMessages.NoSession;
            this.NotifyAlso(nameof(this.CanEdit));
            this.Link.RaiseCanExecuteChanged();
        }

        private async UniTask LinkAsync(CancellationToken cancellationToken)
        {
            if (!this.CanLink() || cancellationToken.IsCancellationRequested) return;

            var problem = CredentialRules.Validate(this.email, this.password);
            if (problem != null)
            {
                this.Error = problem;
                return;
            }

            var address = CredentialRules.NormalizeEmail(this.email);
            var secret = this.password;
            this.Error = string.Empty;
            this.Busy = true;
            try
            {
                await this.service.LinkEmailAsync(address, secret, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The popup closed mid-request: nothing to report.
                this.Busy = false;
                return;
            }
            catch (AccountException exception) when (exception.Failure == AccountFailure.NoSession)
            {
                this.Busy = false;
                this.ShowNoSession();
                return;
            }
            catch (Exception exception)
            {
                this.Error = AccountMessages.For(exception);
                this.Busy = false;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                // The request finished after the popup closed; nobody is looking.
                this.Busy = false;
                return;
            }

            this.Password = string.Empty;
            this.Status = JustSecuredPrefix + address + ".";
            this.Linked = true;
            this.Busy = false;
        }
    }
}
