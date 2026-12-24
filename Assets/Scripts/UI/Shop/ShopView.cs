namespace Scripts.UI.Shop
{
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The vendor shop screen's view: binds the offer and bag lists, the error line and the
    /// close button to <see cref="ShopViewModel"/>. The ONLY shop layer that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// MVVM (com.cuvara.uitoolkit 0.12, <c>Documentation~/MVVM.md</c>): the navigator binds
    /// this view before the ViewModel loads, and unbinds it when the screen closes, which also
    /// disposes every row view (and with it the icon listeners each row holds).
    /// </remarks>
    public sealed class ShopView : BaseBindableView<ShopViewModel>
    {
        public const string AssetKey = "Shop";

        private readonly ListView offerList;
        private readonly ListView bagList;
        private readonly Label error;
        private readonly Button close;

        public ShopView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.offerList = this.Root.Q<ListView>("offers");
            this.bagList = this.Root.Q<ListView>("bag");
            this.error = this.Root.Q<Label>("error");
            this.close = this.Root.Q<Button>("close");
            this.offerList.selectionType = SelectionType.None;
            this.bagList.selectionType = SelectionType.None;
        }

        protected override void OnBind(ShopViewModel viewModel, ViewBindings bindings)
        {
            bindings.Text(this.error, nameof(ShopViewModel.Error));
            bindings.List(this.offerList, viewModel.Offers, () => new ShopRowView("Buy", viewModel.Buy));
            bindings.List(this.bagList, viewModel.Bag, () => new ShopRowView("Sell", viewModel.Sell));
            bindings.Command(this.close, viewModel.Close);
        }
    }
}
