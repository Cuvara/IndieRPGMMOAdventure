namespace Scripts.UI.Settings
{
    using System;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;

    public interface ISettingsScreenToggle
    {
        void Toggle();
    }

    /// <summary>Skips busy presses; never lets a navigation failure escape into the HUD tick.</summary>
    public sealed class SettingsScreenToggle : ISettingsScreenToggle
    {
        private readonly IScreenNavigator navigator;
        private bool running;
        private bool failureLogged;

        public SettingsScreenToggle(IScreenNavigator navigator)
        {
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        }

        public void Toggle()
        {
            if (!this.running && !this.navigator.IsBusy) this.ToggleAsync().Forget();
        }

        public async UniTask ToggleAsync()
        {
            if (this.running || this.navigator.IsBusy) return;
            this.running = true;
            try
            {
                if (this.navigator.Top is SettingsViewModel) await this.navigator.PopAsync();
                else await this.navigator.PushAsync<SettingsViewModel>();
            }
            catch (OperationCanceledException) { }
            catch (Exception exception)
            {
                if (!this.failureLogged)
                {
                    this.failureLogged = true;
                    UnityEngine.Debug.LogWarning($"[Settings] screen navigation failed ({exception.GetType().Name}).");
                }
            }
            finally { this.running = false; }
        }
    }
}
