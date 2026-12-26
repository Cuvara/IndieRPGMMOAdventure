namespace Scripts.UI.Settings
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    public sealed class SettingsEntryView : BaseBindableView<SettingsEntryViewModel>
    {
        public const string AssetKey = "Settings/SettingsEntry";

        public SettingsEntryView(VisualTreeAsset asset) : base(asset)
        {
            this.StretchToParent();
            this.Root.pickingMode = PickingMode.Ignore;
            this.Root.Require<VisualElement>("settings-entry").pickingMode = PickingMode.Ignore;
        }

        protected override void OnBind(SettingsEntryViewModel viewModel, ViewBindings bindings)
        {
            var open = this.Root.Require<Button>("open-settings");
            bindings.Visible(open, nameof(SettingsEntryViewModel.Visible));
            bindings.Command(open, viewModel.Open);
        }
    }
}
