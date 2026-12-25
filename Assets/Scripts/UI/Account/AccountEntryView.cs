namespace Scripts.UI.Account
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The in-world "Secure account" entry: a single small button bound to
    /// <see cref="AccountEntryViewModel"/>. The ONLY layer of the entry that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// The layout is the Addressable <see cref="AssetKey"/>, loaded through the same
    /// <c>IVisualTreeAssetLoader</c> the navigator uses, so the DI host needs no scene object
    /// and no Resources folder. The root fills its parent but takes no picks; only the button
    /// does, so the entry never blocks the gameplay view under it.
    /// </remarks>
    public sealed class AccountEntryView : BaseBindableView<AccountEntryViewModel>
    {
        /// <summary>The Addressables address of <c>Assets/UI/Account/AccountEntry.uxml</c>.</summary>
        public const string AssetKey = "AccountEntry";

        private readonly Button open;

        public AccountEntryView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.Root.pickingMode = PickingMode.Ignore;
            this.open = this.Root.Require<Button>("open");
        }

        protected override void OnBind(AccountEntryViewModel viewModel, ViewBindings bindings)
        {
            bindings.Visible(this.open, nameof(AccountEntryViewModel.Visible));
            bindings.Command(this.open, viewModel.Open);
        }
    }
}
