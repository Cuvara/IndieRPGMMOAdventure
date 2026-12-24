namespace Scripts.UI.Account
{
    using System;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Login;
    using Unity.Properties;

    /// <summary>
    /// The "Recover your account" screen's ViewModel (MVVM, com.cuvara.uitoolkit 0.12), pushed
    /// over the Login screen by <see cref="LoginViewModel.Recover"/>: signs in to an existing
    /// account that linked an email, through <see cref="IAccountService.RecoverWithEmailAsync"/>
    /// only. The screen has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>The result leaves through the same <see cref="LoginGate"/> as the Login
    /// screen.</b> A recovery that returns a user id completes the gate with
    /// <see cref="LoginMethod.Email"/> (the recovered session is an email session), then pops
    /// both this screen and the Login screen beneath it (<see cref="PopScreens"/>). Any failure
    /// shows in <see cref="Error"/> and leaves the gate open, so the player can try again or go
    /// back. Recovery never creates an account: an unknown email is
    /// <see cref="AccountMessages.UnknownAccount"/>.</para>
    /// <para><b>Validation is the full <see cref="CredentialRules.Validate"/> except the
    /// password length cap.</b> The lower bounds cannot lock anyone out: they are Nakama's own
    /// (email 10 to 255 characters, password at least 8), and Nakama rejects an email sign-in
    /// outside them, so no account that can sign in fails them. The 128-character cap is this
    /// client's rule for new links only; an account linked elsewhere may carry a longer
    /// password, so <see cref="CredentialRules.PasswordTooLong"/> is not applied here.</para>
    /// <para><b>Credentials stay in two properties.</b> <see cref="Email"/> and
    /// <see cref="Password"/> are never logged and never copied into <see cref="Error"/>.</para>
    /// <para><b>Leaving cancels a pending request.</b> The commands run on the screen's
    /// lifetime token; <see cref="Back"/> stays enabled during a request, and a cancelled
    /// request sets no error and completes nothing. After a success both commands stay disabled,
    /// so nothing pops a third screen. No UI Toolkit type is used here:
    /// <see cref="RecoverAccountView"/> is the only layer that knows UI Toolkit.</para>
    /// </remarks>
    public sealed class RecoverAccountViewModel : BaseScreenViewModel
    {
        /// <summary>Shown when the recovery succeeds without a user id.</summary>
        public const string MissingUserId = "Recovery returned no user id.";

        private readonly IAccountService service;
        private readonly LoginGate gate;
        private string email = string.Empty;
        private string password = string.Empty;
        private string error = string.Empty;
        private bool busy;
        private bool closing;

        /// <param name="service">Performs the recovery sign-in.</param>
        /// <param name="gate">Receives the result on success; the Login screen's gate.</param>
        public RecoverAccountViewModel(IAccountService service, LoginGate gate)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.gate = gate ?? throw new ArgumentNullException(nameof(gate));
            this.PopSelf = () => this.Nav.PopAsync();
            this.PopScreens = async () =>
            {
                await this.Nav.PopAsync();
                await this.Nav.PopAsync();
            };

            this.Recover = this.AsyncCommand(this.RecoverAsync, () => !this.busy && !this.closing);
            this.Back = new UICommand(() => this.PopSelf().Forget(), () => !this.closing);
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

        /// <summary>The last failure, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set => this.Set(ref this.error, value ?? string.Empty);
        }

        /// <summary>True while a recovery request is in flight, and after a success while the screens close.</summary>
        [CreateProperty]
        public bool Busy
        {
            get => this.busy;
            private set
            {
                if (!this.Set(ref this.busy, value)) return;

                this.NotifyAlso(nameof(this.Idle));
                this.Recover.RaiseCanExecuteChanged();
            }
        }

        /// <summary>The inverse of <see cref="Busy"/>: the input fields are editable while true.</summary>
        [CreateProperty]
        public bool Idle => !this.busy;

        /// <summary>Recovers the account that owns <see cref="Email"/>. Enabled while idle.</summary>
        public AsyncUICommand Recover { get; }

        /// <summary>Returns to the Login screen, cancelling a pending request. Disabled once a recovery succeeded.</summary>
        public UICommand Back { get; }

        /// <summary>
        /// Pops this screen only (<see cref="Back"/>). Defaults to the navigator's
        /// <c>PopAsync</c>; internal so EditMode tests replace it and run without a navigator.
        /// </summary>
        internal Func<UniTask> PopSelf { get; set; }

        /// <summary>
        /// Pops this screen and the Login screen beneath it after a successful recovery.
        /// Defaults to two navigator <c>PopAsync</c> calls; internal so EditMode tests replace it
        /// and run without a navigator.
        /// </summary>
        internal Func<UniTask> PopScreens { get; set; }

        private async UniTask RecoverAsync(CancellationToken cancellationToken)
        {
            if (this.busy || this.closing || cancellationToken.IsCancellationRequested) return;

            var problem = CredentialRules.Validate(this.email, this.password);
            if (problem != null && problem != CredentialRules.PasswordTooLong)
            {
                this.Error = problem;
                return;
            }

            var address = CredentialRules.NormalizeEmail(this.email);
            var secret = this.password;
            this.Error = string.Empty;
            this.Busy = true;
            string userId;
            try
            {
                userId = await this.service.RecoverWithEmailAsync(address, secret, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The screen closed mid-request: nothing to report and nothing to complete.
                this.Busy = false;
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
                // The request finished after the screen closed; its result belongs to nobody.
                this.Busy = false;
                return;
            }

            if (string.IsNullOrEmpty(userId))
            {
                this.Error = MissingUserId;
                this.Busy = false;
                return;
            }

            // Busy stays true and closing disables Back: both screens are closing.
            this.closing = true;
            this.Password = string.Empty;
            this.Recover.RaiseCanExecuteChanged();
            this.Back.RaiseCanExecuteChanged();
            this.gate.TryComplete(new LoginResult(LoginMethod.Email, userId));
            this.PopScreens().Forget();
        }
    }
}
