namespace Scripts.UI.Settings
{
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>Presentation and scoped bindings only; no persistence or session logic.</summary>
    public sealed class SettingsView : BaseBindableView<SettingsViewModel>
    {
        public const string AssetKey = "Settings/Settings";

        public SettingsView(VisualTreeAsset asset) : base(asset) => this.StretchToParent();

        protected override void OnBind(SettingsViewModel viewModel, ViewBindings bindings)
        {
            var volume = this.Root.Require<Slider>("master-volume");
            var quality = this.Root.Require<RadioButtonGroup>("graphics-quality");
            var language = this.Root.Require<RadioButtonGroup>("language");
            quality.choices = new List<string>(viewModel.QualityChoices);
            language.choices = new List<string>(viewModel.LanguageChoices);
            bindings.Value(volume, nameof(SettingsViewModel.MasterVolume));
            bindings.Value(quality, nameof(SettingsViewModel.GraphicsQualityIndex));
            bindings.Value(language, nameof(SettingsViewModel.LanguageIndex));
            bindings.Enabled(volume, nameof(SettingsViewModel.CanEdit));
            bindings.Enabled(quality, nameof(SettingsViewModel.CanChooseQuality));
            bindings.Enabled(language, nameof(SettingsViewModel.CanEdit));
            bindings.Command(this.Root.Require<Button>("close"), viewModel.Close);
            bindings.Command(this.Root.Require<Button>("logout"), viewModel.RequestLogout);
            bindings.Command(this.Root.Require<Button>("confirm-logout"), viewModel.Logout);
            bindings.Command(this.Root.Require<Button>("cancel-logout"), viewModel.CancelLogout);
            bindings.Visible(this.Root.Require<VisualElement>("logout-confirmation"), nameof(SettingsViewModel.ConfirmingLogout));
            var error = this.Root.Require<Label>("error");
            bindings.Text(error, nameof(SettingsViewModel.Error));
            bindings.Visible(error, nameof(SettingsViewModel.HasError));
            bindings.Visible(this.Root.Require<Label>("busy"), nameof(SettingsViewModel.Busy));
        }
    }
}
