namespace Scripts.UI.Account
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The "Secure your account" popup's view: binds the email and password fields, the status,
    /// busy and error lines and the Link and Close buttons to
    /// <see cref="SecureAccountViewModel"/>. The ONLY layer of the popup that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// MVVM (com.cuvara.uitoolkit 0.12, <c>Documentation~/MVVM.md</c>): the navigator binds this
    /// view before the ViewModel initialises and unbinds it when the popup closes. The password
    /// field is masked in code as well as in the UXML, so a layout edit cannot unmask it.
    /// </remarks>
    public sealed class SecureAccountView : BaseBindableView<SecureAccountViewModel>
    {
        /// <summary>The Addressables address of <c>Assets/UI/Account/SecureAccount.uxml</c>.</summary>
        public const string AssetKey = "SecureAccount";

        private readonly TextField email;
        private readonly TextField password;
        private readonly Button link;
        private readonly Button close;
        private readonly Label status;
        private readonly Label busy;
        private readonly Label error;

        public SecureAccountView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.email = this.Root.Require<TextField>("email");
            this.password = this.Root.Require<TextField>("password");
            this.link = this.Root.Require<Button>("link");
            this.close = this.Root.Require<Button>("close");
            this.status = this.Root.Require<Label>("status");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");
            this.password.isPasswordField = true;
        }

        protected override void OnBind(SecureAccountViewModel viewModel, ViewBindings bindings)
        {
            bindings.Value(this.email, nameof(SecureAccountViewModel.Email));
            bindings.Value(this.password, nameof(SecureAccountViewModel.Password));
            bindings.Enabled(this.email, nameof(SecureAccountViewModel.CanEdit));
            bindings.Enabled(this.password, nameof(SecureAccountViewModel.CanEdit));
            bindings.Text(this.status, nameof(SecureAccountViewModel.Status));
            bindings.Visible(this.busy, nameof(SecureAccountViewModel.Busy));
            bindings.Text(this.error, nameof(SecureAccountViewModel.Error));
            bindings.Command(this.link, viewModel.Link);
            bindings.Command(this.close, viewModel.CloseCommand);
        }
    }
}
