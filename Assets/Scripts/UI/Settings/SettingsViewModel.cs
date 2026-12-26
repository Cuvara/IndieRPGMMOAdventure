namespace Scripts.UI.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>Settings state and actions. Persistence belongs exclusively to SettingsModel.</summary>
    public sealed class SettingsViewModel : BaseScreenViewModel
    {
        private readonly SettingsModel settings;
        private readonly ISettingsSession session;
        private readonly ISettingsRuntime runtime;
        private readonly List<string> qualityChoices = new List<string>();
        private CancellationTokenSource screenLifetime;
        private bool open;
        private bool hasPendingChanges;
        private bool busy;
        private bool confirmingLogout;
        private string error = string.Empty;

        public SettingsViewModel(SettingsModel settings, ISettingsSession session, ISettingsRuntime runtime)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            // SettingsModel supports indices 0..3. Preserve Unity's actual level names/order.
            var names = runtime.QualityNames;
            for (var i = 0; i < Math.Min(names.Count, 4); i++) this.qualityChoices.Add(names[i]);
            this.Close = this.AsyncCommand(this.CloseAsync, () => !this.Busy);
            this.RequestLogout = new UICommand(() => this.ConfirmingLogout = true, () => this.open && !this.Busy);
            this.CancelLogout = new UICommand(() => this.ConfirmingLogout = false, () => !this.Busy);
            this.Logout = this.AsyncCommand(this.LogoutAsync, () => this.open && this.ConfirmingLogout && !this.Busy);
        }

        public IReadOnlyList<string> QualityChoices => this.qualityChoices;
        // The shipped UXML is English; locale-provider mappings and test fixtures are not translations.
        public IReadOnlyList<string> LanguageChoices { get; } = Array.AsReadOnly(new[] { "English" });

        [CreateProperty]
        public float MasterVolume
        {
            get => this.open ? this.settings.MasterVolume : 1f;
            set
            {
                if (!this.CanEdit || float.IsNaN(value) || float.IsInfinity(value)) return;
                var clamped = Math.Max(0f, Math.Min(1f, value));
                if (this.settings.MasterVolume.Equals(clamped)) return;
                this.settings.SetMasterVolume(clamped);
                this.hasPendingChanges = true;
                this.runtime.ApplyMasterVolume(this.settings.MasterVolume);
                this.NotifyAlso(nameof(this.MasterVolume));
            }
        }

        [CreateProperty]
        public string GraphicsQuality
        {
            get => this.qualityChoices.Count == 0 ? string.Empty : this.qualityChoices[this.ClampQuality(this.settings.GraphicsQuality)];
            set
            {
                if (!this.CanEdit) return;
                var index = this.qualityChoices.IndexOf(value);
                if (index < 0 || index == this.settings.GraphicsQuality) return;
                this.settings.SetGraphicsQuality(index);
                this.runtime.ApplyQualityLevel(this.settings.GraphicsQuality);
                this.Persist();
                this.NotifyAlso(nameof(this.GraphicsQuality), nameof(this.GraphicsQualityIndex));
            }
        }

        [CreateProperty]
        public int GraphicsQualityIndex
        {
            get => this.ClampQuality(this.settings.GraphicsQuality);
            set
            {
                if (value >= 0 && value < this.qualityChoices.Count) this.GraphicsQuality = this.qualityChoices[value];
            }
        }

        [CreateProperty]
        public string Language
        {
            get => "English";
            set
            {
                if (!this.CanEdit || value != "English" || this.settings.Language == "en") return;
                this.settings.SetLanguage("en");
                this.Persist();
                this.NotifyAlso(nameof(this.Language));
            }
        }

        [CreateProperty]
        public int LanguageIndex
        {
            get => 0;
            set { if (value == 0) this.Language = "English"; }
        }

        [CreateProperty] public bool Busy => this.busy;
        [CreateProperty] public bool CanEdit => this.open && !this.busy && !this.confirmingLogout;
        [CreateProperty] public bool CanChooseQuality => this.CanEdit && this.qualityChoices.Count > 1;
        [CreateProperty] public bool HasError => this.error.Length > 0;
        [CreateProperty] public string Error => this.error;
        [CreateProperty]
        public bool ConfirmingLogout
        {
            get => this.confirmingLogout;
            private set
            {
                if (this.Set(ref this.confirmingLogout, value)) this.RefreshCommands();
            }
        }

        public AsyncUICommand Close { get; }
        public UICommand RequestLogout { get; }
        public UICommand CancelLogout { get; }
        public AsyncUICommand Logout { get; }

        protected override UniTask OnInitializeAsync(ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            this.Open(subscriptions, cancellationToken);
            return UniTask.CompletedTask;
        }

        /// <summary>Loads display values only; public for isolated EditMode tests.</summary>
        public void Open(ScreenSubscriptions subscriptions, CancellationToken cancellationToken = default)
        {
            if (subscriptions == null) throw new ArgumentNullException(nameof(subscriptions));
            cancellationToken.ThrowIfCancellationRequested();
            SettingsRuntime.LoadPreferences(this.settings, this.runtime);
            this.screenLifetime?.Cancel();
            this.screenLifetime?.Dispose();
            var currentLifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            this.screenLifetime = currentLifetime;
            this.open = true;
            this.confirmingLogout = false;
            this.SetError(string.Empty);
            subscriptions.AddAction(() =>
            {
                if (!ReferenceEquals(this.screenLifetime, currentLifetime)) return;
                this.screenLifetime = null;
                this.open = false;
                currentLifetime.Cancel();
                currentLifetime.Dispose();
                this.RefreshCommands();
                // Commit the final slider value on every close path, including navigator Back.
                if (this.hasPendingChanges) this.Persist();
            });
            this.NotifyAlso(nameof(this.MasterVolume), nameof(this.GraphicsQuality), nameof(this.GraphicsQualityIndex),
                nameof(this.Language), nameof(this.LanguageIndex), nameof(this.ConfirmingLogout));
            this.RefreshCommands();
        }

        protected override bool OnBackRequested()
        {
            if (this.Busy) return true;
            if (!this.ConfirmingLogout) return false;
            this.ConfirmingLogout = false;
            return true;
        }

        private int ClampQuality(int value) => Math.Max(0, Math.Min(value, Math.Max(0, this.qualityChoices.Count - 1)));

        private void Persist()
        {
            this.settings.Save();
            this.hasPendingChanges = false;
        }

        private async UniTask CloseAsync(CancellationToken cancellationToken)
        {
            try { await this.Nav.PopAsync(); }
            catch (OperationCanceledException) { }
            catch (Exception) { this.SetError("Settings could not close. Try Back again."); }
        }

        private async UniTask LogoutAsync(CancellationToken cancellationToken)
        {
            if (!this.open || this.Busy || !this.ConfirmingLogout) return;
            var currentLifetime = this.screenLifetime;
            if (currentLifetime == null || currentLifetime.IsCancellationRequested) return;
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, currentLifetime.Token);
            this.busy = true;
            this.SetError(string.Empty);
            this.RefreshCommands();
            try { await this.session.LogoutAsync(linked.Token); }
            catch (OperationCanceledException) when (linked.IsCancellationRequested) { }
            catch (Exception)
            {
                if (this.open && !linked.IsCancellationRequested) this.SetError("Logout failed. Please try again.");
            }
            finally
            {
                this.busy = false;
                this.RefreshCommands();
            }
        }

        private void SetError(string value)
        {
            if (this.Set(ref this.error, value, nameof(this.Error))) this.NotifyAlso(nameof(this.HasError));
        }

        private void RefreshCommands()
        {
            this.NotifyAlso(nameof(this.Busy), nameof(this.CanEdit), nameof(this.CanChooseQuality));
            this.Close.RaiseCanExecuteChanged();
            this.RequestLogout.RaiseCanExecuteChanged();
            this.CancelLogout.RaiseCanExecuteChanged();
            this.Logout.RaiseCanExecuteChanged();
        }
    }
}
