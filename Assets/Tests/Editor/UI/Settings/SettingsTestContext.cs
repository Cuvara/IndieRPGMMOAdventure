namespace Tests.Editor.UI.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEngine;

    // SettingsModel.Save writes all seven keys, even when only one setting changed.
    // Preserve both existence and the original typed value, including for failing tests.
    public abstract class SettingsTestContext
    {
        private readonly Dictionary<string, Action> restore = new Dictionary<string, Action>();
        private SynchronizationContext savedContext;
        protected SettingsModel Model;
        protected SettingsViewModel ViewModel;
        protected FakeSettingsSession Session;
        protected FakeSettingsRuntime Runtime;
        protected ScreenSubscriptions Subscriptions;

        [SetUp]
        public void SetUpSettings()
        {
            this.savedContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.restore.Clear();
            foreach (var key in new[] { "settings.master_volume", "settings.music_volume", "settings.sfx_volume" })
            {
                var value = PlayerPrefs.GetFloat(key);
                this.Preserve(key, () => PlayerPrefs.SetFloat(key, value));
            }
            foreach (var key in new[] { "settings.graphics_quality", "settings.fullscreen", "settings.vsync" })
            {
                var value = PlayerPrefs.GetInt(key);
                this.Preserve(key, () => PlayerPrefs.SetInt(key, value));
            }
            var language = PlayerPrefs.GetString("settings.language");
            this.Preserve("settings.language", () => PlayerPrefs.SetString("settings.language", language));
            this.Model = new SettingsModel();
            this.Session = new FakeSettingsSession();
            this.Runtime = new FakeSettingsRuntime();
            this.Subscriptions = new ScreenSubscriptions();
            this.ViewModel = new SettingsViewModel(this.Model, this.Session, this.Runtime);
        }

        [TearDown]
        public void TearDownSettings()
        {
            try
            {
                this.Session?.Pending?.TrySetResult();
                this.Subscriptions?.Dispose();
            }
            finally
            {
                foreach (var action in this.restore.Values) action();
                PlayerPrefs.Save();
                SynchronizationContext.SetSynchronizationContext(this.savedContext);
            }
        }

        protected void Open() => this.ViewModel.Open(this.Subscriptions);

        private void Preserve(string key, Action restoreValue)
        {
            this.restore.Add(key, PlayerPrefs.HasKey(key) ? restoreValue : () => PlayerPrefs.DeleteKey(key));
            PlayerPrefs.DeleteKey(key);
        }

        protected sealed class FakeSettingsRuntime : ISettingsRuntime
        {
            public IReadOnlyList<string> QualityNames { get; set; } = new[] { "Mobile", "PC" };
            public float CurrentMasterVolume { get; set; } = 1f;
            public int CurrentQualityLevel { get; set; }
            public int VolumeApplies;
            public int QualityApplies;
            public int Applies => this.VolumeApplies + this.QualityApplies;
            public float AppliedMasterVolume;
            public int AppliedQualityLevel;
            public void ApplyMasterVolume(float masterVolume)
            {
                this.VolumeApplies++;
                this.AppliedMasterVolume = this.CurrentMasterVolume = masterVolume;
            }
            public void ApplyQualityLevel(int qualityLevel)
            {
                this.QualityApplies++;
                this.AppliedQualityLevel = this.CurrentQualityLevel = qualityLevel;
            }
        }

        protected sealed class FakeSettingsSession : ISettingsSession
        {
            public bool HasSession => true;
            public int Calls;
            public UniTaskCompletionSource Pending;
            public CancellationToken SeenToken;
            public UniTask LogoutAsync(CancellationToken cancellationToken)
            {
                this.Calls++;
                this.SeenToken = cancellationToken;
                return this.Pending != null ? this.Pending.Task : UniTask.CompletedTask;
            }
        }

        protected sealed class FakeNavigator : IScreenNavigator
        {
            public readonly List<Type> Pushed = new List<Type>();
            public int Pops;
            public UniTaskCompletionSource Held;
            public IUIToolkitScreen NextScreen;
            public Exception PushException;
            public int Depth => this.Top == null ? 0 : 1;
            public IUIToolkitScreen Top { get; set; }
            public bool IsBusy { get; set; }
            public RootBackPolicy RootBackPolicy { get; set; }
            public event Action RootBackRequested { add { } remove { } }
            public event Action<IUIToolkitScreen> ScreenActivated { add { } remove { } }
            public event Action<IUIToolkitScreen> ScreenDeactivated { add { } remove { } }

            public async UniTask<TScreen> PushAsync<TScreen>() where TScreen : class, IUIToolkitScreen
            {
                this.Pushed.Add(typeof(TScreen));
                if (this.Held != null) await this.Held.Task;
                if (this.PushException != null) throw this.PushException;
                this.Top = this.NextScreen ?? this.Top;
                return this.Top as TScreen;
            }

            public UniTask<TScreen> PushAsync<TScreen, TModel>(TModel model)
                where TScreen : class, IUIToolkitScreen<TModel> => throw new NotSupportedException();
            public UniTask<TScreen> ReplaceAsync<TScreen>()
                where TScreen : class, IUIToolkitScreen => throw new NotSupportedException();
            public UniTask<TScreen> ReplaceAsync<TScreen, TModel>(TModel model)
                where TScreen : class, IUIToolkitScreen<TModel> => throw new NotSupportedException();
            public UniTask PopAsync() { this.Pops++; return UniTask.CompletedTask; }
            public UniTask PopToRootAsync() => throw new NotSupportedException();
            public UniTask PopAllAsync() => throw new NotSupportedException();
            public ScreenLifecycleState? StateOf<TScreen>() where TScreen : class, IUIToolkitScreen =>
                throw new NotSupportedException();
            public bool HandleBack() => false;
        }
    }
}
