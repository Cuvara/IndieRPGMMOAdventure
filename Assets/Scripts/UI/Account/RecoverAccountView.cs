namespace Scripts.UI.Account
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The "Recover your account" screen's view: binds the email and password fields, the busy
    /// and error lines and the Recover and Back buttons to <see cref="RecoverAccountViewModel"/>.
    /// The ONLY layer of the screen that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// MVVM (com.cuvara.uitoolkit 0.12, <c>Documentation~/MVVM.md</c>): the navigator binds this
    /// view before the ViewModel initialises and unbinds it when the screen closes. The password
    /// field is masked in code as well as in the UXML, so a layout edit cannot unmask it.
    /// </remarks>
    public sealed class RecoverAccountView : BaseBindableView<RecoverAccountViewModel>
    {
        /// <summary>The Addressables address of <c>Assets/UI/Account/RecoverAccount.uxml</c>.</summary>
        public const string AssetKey = "RecoverAccount";

        private readonly TextField email;
        private readonly TextField password;
        private readonly Button recover;
        private readonly Button back;
        private readonly Label busy;
        private readonly Label error;

        public RecoverAccountView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.email = this.Root.Require<TextField>("email");
            this.password = this.Root.Require<TextField>("password");
            this.recover = this.Root.Require<Button>("recover");
            this.back = this.Root.Require<Button>("back");
            this.busy = this.Root.Require<Label>("busy");
            this.error = this.Root.Require<Label>("error");
            this.password.isPasswordField = true;
        }

        protected override void OnBind(RecoverAccountViewModel viewModel, ViewBindings bindings)
        {
            bindings.Value(this.email, nameof(RecoverAccountViewModel.Email));
            bindings.Value(this.password, nameof(RecoverAccountViewModel.Password));
            bindings.Enabled(this.email, nameof(RecoverAccountViewModel.Idle));
            bindings.Enabled(this.password, nameof(RecoverAccountViewModel.Idle));
            bindings.Visible(this.busy, nameof(RecoverAccountViewModel.Busy));
            bindings.Text(this.error, nameof(RecoverAccountViewModel.Error));
            bindings.Command(this.recover, viewModel.Recover);
            bindings.Command(this.back, viewModel.Back);
        }
    }
}
