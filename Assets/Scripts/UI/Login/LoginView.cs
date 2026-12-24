namespace Scripts.UI.Login
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The login screen's view: binds the email and password fields, the three buttons, the
    /// busy line and the error line to <see cref="LoginViewModel"/>. The ONLY login layer that
    /// knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// MVVM (com.cuvara.uitoolkit 0.12, <c>Documentation~/MVVM.md</c>): the navigator binds this
    /// view before the ViewModel initialises and unbinds it when the screen closes. The recover
    /// button opens the "Recover your account" screen and is enabled while the screen is idle.
    /// </remarks>
    public sealed class LoginView : BaseBindableView<LoginViewModel>
    {
        public const string AssetKey = "Login";

        private readonly TextField email;
        private readonly TextField password;
        private readonly Button guest;
        private readonly Button signIn;
        private readonly Button recover;
        private readonly Label busy;
        private readonly Label error;

        public LoginView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.email = this.Root.Require<TextField>("email");
            this.password = this.Root.Require<TextField>("password");
            this.guest = this.Root.Require<Button>("guest");
            this.signIn = this.Root.Require<Button>("sign-in");
            this.recover = this.Root.Require<Button>("recover");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");
            this.password.isPasswordField = true;
        }

        protected override void OnBind(LoginViewModel viewModel, ViewBindings bindings)
        {
            bindings.Value(this.email, nameof(LoginViewModel.Email));
            bindings.Value(this.password, nameof(LoginViewModel.Password));
            bindings.Enabled(this.email, nameof(LoginViewModel.Idle));
            bindings.Enabled(this.password, nameof(LoginViewModel.Idle));
            bindings.Visible(this.busy, nameof(LoginViewModel.Busy));
            bindings.Text(this.error, nameof(LoginViewModel.Error));
            bindings.Command(this.guest, viewModel.PlayAsGuest);
            bindings.Command(this.signIn, viewModel.SignInWithEmail);
            bindings.Command(this.recover, viewModel.Recover);
        }
    }
}
