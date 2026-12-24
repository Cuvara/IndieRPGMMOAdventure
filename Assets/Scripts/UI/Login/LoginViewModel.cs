namespace Scripts.UI.Login
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Account;
    using Unity.Properties;

    /// <summary>
    /// The login screen's ViewModel (MVVM, com.cuvara.uitoolkit 0.12): play as a guest, or sign
    /// in to an existing account with email and password. The screen has no model.
    /// </summary>
    /// <remarks>
    /// <para><b>The result leaves through <see cref="LoginGate"/>.</b> A successful sign-in
    /// completes the gate with the method and user id, then pops the screen; the session flow
    /// waiting on the gate continues with the gateway hop. A failure shows in
    /// <see cref="Error"/> and leaves the gate open, so the player can try again.</para>
    /// <para><b>Closing the screen cancels a pending request.</b> The commands run on the
    /// screen's lifetime token; a cancelled request sets no error and completes nothing.</para>
    /// <para>Every command is disabled while <see cref="Busy"/>. No UI Toolkit type is used
    /// here: <see cref="LoginView"/> is the only layer that knows UI Toolkit.</para>
    /// </remarks>
    public sealed class LoginViewModel : BaseScreenViewModel
    {
        /// <summary>Shown when Sign in is pressed with the email or password empty.</summary>
        public const string MissingCredentials = "Enter your email and password.";

        private readonly ILoginService service;
        private readonly LoginGate gate;
        private readonly Func<Exception, string> describe;
        private string email = string.Empty;
        private string password = string.Empty;
        private string error = string.Empty;
        private bool busy;

        /// <param name="service">Performs the authentication.</param>
        /// <param name="gate">Receives the result on success.</param>
        /// <param name="describe">
        /// Turns an authentication failure into the player-facing <see cref="Error"/> text. Null
        /// means <see cref="Exception.Message"/>. The session layer supplies its own wording,
        /// because this assembly cannot reference it.
        /// </param>
        public LoginViewModel(ILoginService service, LoginGate gate, Func<Exception, string> describe = null)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.gate = gate ?? throw new ArgumentNullException(nameof(gate));
            this.describe = describe ?? (exception => exception.Message);
            this.PopScreen = () => this.Nav.PopAsync();
            this.OpenRecover = () => this.Nav.PushAsync<RecoverAccountViewModel>();

            this.PlayAsGuest = this.AsyncCommand(this.PlayAsGuestAsync, () => !this.busy);
            this.SignInWithEmail = this.AsyncCommand(this.SignInWithEmailAsync, () => !this.busy);
            this.Recover = new UICommand(() => this.OpenRecover().Forget(), () => !this.busy);
        }

        /// <summary>The email field (two-way).</summary>
        [CreateProperty]
        public string Email
        {
            get => this.email;
            set => this.Set(ref this.email, value ?? string.Empty);
        }

        /// <summary>The password field (two-way). Never logged, never shown in <see cref="Error"/>.</summary>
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

        /// <summary>True while an authentication request is in flight.</summary>
        [CreateProperty]
        public bool Busy
        {
            get => this.busy;
            private set
            {
                if (!this.Set(ref this.busy, value)) return;

                this.NotifyAlso(nameof(this.Idle));
                this.PlayAsGuest.RaiseCanExecuteChanged();
                this.SignInWithEmail.RaiseCanExecuteChanged();
                this.Recover.RaiseCanExecuteChanged();
            }
        }

        /// <summary>The inverse of <see cref="Busy"/>: the input fields are editable while true.</summary>
        [CreateProperty]
        public bool Idle => !this.busy;

        /// <summary>Signs in as a guest (device authentication).</summary>
        public AsyncUICommand PlayAsGuest { get; }

        /// <summary>Signs in with <see cref="Email"/> and <see cref="Password"/> (existing accounts only).</summary>
        public AsyncUICommand SignInWithEmail { get; }

        /// <summary>
        /// "Forgot password / recover account": pushes the "Recover your account" screen
        /// (<see cref="RecoverAccountViewModel"/>) over this one. Enabled while not
        /// <see cref="Busy"/>. The recover screen completes the same <see cref="LoginGate"/> and
        /// pops both screens on success; it never creates an account
        /// (<c>docs/ACCOUNT-RECOVERY.md</c>).
        /// </summary>
        public UICommand Recover { get; }

        /// <summary>
        /// Closes the screen after a successful sign-in. Defaults to the navigator's
        /// <c>PopAsync</c>; internal so EditMode tests replace it and run without a navigator.
        /// </summary>
        internal Func<UniTask> PopScreen { get; set; }

        /// <summary>
        /// Opens the recover screen (<see cref="Recover"/>). Defaults to the navigator's
        /// <c>PushAsync&lt;RecoverAccountViewModel&gt;</c>; internal so EditMode tests replace it
        /// and run without a navigator.
        /// </summary>
        internal Func<UniTask> OpenRecover { get; set; }

        private UniTask PlayAsGuestAsync(CancellationToken cancellationToken)
        {
            return this.AuthenticateAsync(LoginMethod.Guest, () => this.service.AuthenticateGuestAsync(cancellationToken), cancellationToken);
        }

        private UniTask SignInWithEmailAsync(CancellationToken cancellationToken)
        {
            var address = this.email.Trim();
            if (address.Length == 0 || this.password.Length == 0)
            {
                this.Error = MissingCredentials;
                return UniTask.CompletedTask;
            }

            var secret = this.password;
            return this.AuthenticateAsync(LoginMethod.Email, () => this.service.AuthenticateEmailAsync(address, secret, cancellationToken), cancellationToken);
        }

        private async UniTask AuthenticateAsync(LoginMethod method, Func<Task<string>> authenticate, CancellationToken cancellationToken)
        {
            if (this.busy || cancellationToken.IsCancellationRequested) return;

            this.Error = string.Empty;
            this.Busy = true;
            string userId;
            try
            {
                userId = await authenticate();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The screen closed mid-request: nothing to report and nothing to complete.
                this.Busy = false;
                return;
            }
            catch (Exception exception)
            {
                this.Error = this.describe(exception);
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
                this.Error = "Sign-in returned no user id.";
                this.Busy = false;
                return;
            }

            // Busy stays true: the screen is closing, so no second request may start.
            this.gate.TryComplete(new LoginResult(method, userId));
            this.PopScreen().Forget();
        }
    }
}
