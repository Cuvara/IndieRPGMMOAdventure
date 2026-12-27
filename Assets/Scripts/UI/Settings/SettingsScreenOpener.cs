namespace Scripts.UI.Settings
{
    using System;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;

    public interface ISettingsScreenOpener
    {
        void Open();
    }

    /// <summary>Opens once, skips duplicate/busy presses, and contains navigation failures.</summary>
    public sealed class SettingsScreenOpener : ISettingsScreenOpener
    {
        private readonly IScreenNavigator navigator;
        private bool running;
        private bool failureLogged;

        public SettingsScreenOpener(IScreenNavigator navigator)
        {
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        }

        public void Open() => this.OpenAsync().Forget();

        public async UniTask OpenAsync()
        {
            if (this.running)
            {
                UnityEngine.Debug.Log("[Settings] entry pressed: ignored (opening)");
                return;
            }
            if (this.navigator.IsBusy)
            {
                UnityEngine.Debug.Log("[Settings] entry pressed: ignored (busy)");
                return;
            }
            if (this.navigator.Top is SettingsViewModel)
            {
                UnityEngine.Debug.Log("[Settings] entry pressed: ignored (already open)");
                return;
            }
            this.running = true;
            try
            {
                // A duplicate click can arrive after the push completes. The HUD entry never
                // closes Settings; its own Back command (or navigator Back) owns that action.
                UnityEngine.Debug.Log("[Settings] entry pressed: opening");
                await this.navigator.PushAsync<SettingsViewModel>();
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
