namespace Scripts.UI.Settings
{
    using System;
    using Cuvara.UIToolkit.ViewModel;
    using Unity.Properties;

    public sealed class SettingsEntryViewModel : BindableViewModel
    {
        private bool visible;

        public SettingsEntryViewModel(ISettingsScreenToggle toggle)
        {
            if (toggle == null) throw new ArgumentNullException(nameof(toggle));
            this.Open = new UICommand(toggle.Toggle, () => this.Visible);
        }

        [CreateProperty] public bool Visible => this.visible;
        public UICommand Open { get; }

        public void Refresh(bool hasSession)
        {
            if (this.Set(ref this.visible, hasSession, nameof(this.Visible))) this.Open.RaiseCanExecuteChanged();
        }
    }
}
