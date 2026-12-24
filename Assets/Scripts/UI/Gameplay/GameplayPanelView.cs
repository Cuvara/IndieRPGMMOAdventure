namespace Scripts.UI.Gameplay
{
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The gameplay panel view: binds the captions, the inventory list and the buttons to
    /// <see cref="GameplayPanelViewModel"/>. The ONLY layer here that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// The other half of this <c>partial</c> is <c>Resources/Generated/GameplayPanelView.uxml.g.cs</c>,
    /// regenerated from the UXML by the uitoolkit codegen. MVVM (com.cuvara.uitoolkit 0.12,
    /// <c>Documentation~/MVVM.md</c>): <see cref="BaseBindableView{TViewModel}.Bind"/> wires
    /// everything once and <see cref="BaseBindableView{TViewModel}.Unbind"/> (also run by
    /// <c>DestroySelf</c>) releases it. The inventory is a virtualized <see cref="ListView"/>
    /// fed by the ViewModel's <c>BindableList</c>: one <see cref="InventoryRowView"/> per
    /// visible slot, re-pointed at a row on bind, so nothing is subscribed per bind and
    /// nothing leaks when the list recycles.
    /// </remarks>
    public sealed partial class GameplayPanelView : BaseBindableView<GameplayPanelViewModel>
    {
        public GameplayPanelView(VisualTreeAsset visualTreeAsset) : base(visualTreeAsset)
        {
            this.StretchToParent();
            this.Root.pickingMode = PickingMode.Ignore;
            this.AssignQueries(this.Root);
            this.GameplayInventoryList.selectionType = SelectionType.None;
        }

        protected override void OnBind(GameplayPanelViewModel viewModel, ViewBindings bindings)
        {
            bindings.Text(this.GameplayLevel, nameof(GameplayPanelViewModel.LevelCaption));
            bindings.Text(this.GameplayMana, nameof(GameplayPanelViewModel.ManaCaption));
            bindings.Text(this.GameplayStatuses, nameof(GameplayPanelViewModel.StatusCaption));
            bindings.Text(this.GameplayInventoryCaption, nameof(GameplayPanelViewModel.InventoryCaption));
            bindings.Visible(this.GameplayInventory, nameof(GameplayPanelViewModel.InventoryVisible));

            // Same list instance, new contents: the binding refreshes, it never rebuilds the pool.
            bindings.List(this.GameplayInventoryList, viewModel.Rows, () => new InventoryRowView(viewModel));

            bindings.Command(this.GameplayPickup, viewModel.Pickup);
            bindings.Command(this.GameplayRefresh, viewModel.Refresh);
        }
    }
}
