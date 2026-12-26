namespace Scripts.UI.Settings
{
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Flow;
    using UnityEngine;

    /// <summary>Runtime seam so ViewModel tests do not change the Editor's quality or audio.</summary>
    public interface ISettingsRuntime
    {
        IReadOnlyList<string> QualityNames { get; }
        float CurrentMasterVolume { get; }
        int CurrentQualityLevel { get; }
        void ApplyMasterVolume(float masterVolume);
        void ApplyQualityLevel(int qualityLevel);
    }

    /// <summary>Applies only the audio and graphics values exposed by the client screen.</summary>
    public sealed class SettingsRuntime : ISettingsRuntime
    {
        // Mirrors SettingsModel's private keys; SettingsPersistenceTests guards this coupling.
        private const string MasterVolumeKey = "settings.master_volume";
        private const string GraphicsQualityKey = "settings.graphics_quality";

        public IReadOnlyList<string> QualityNames => QualitySettings.names;
        public float CurrentMasterVolume => AudioListener.volume;
        public int CurrentQualityLevel => QualitySettings.GetQualityLevel();

        public void ApplyMasterVolume(float masterVolume) => AudioListener.volume = masterVolume;

        public void ApplyQualityLevel(int qualityLevel) => QualitySettings.SetQualityLevel(qualityLevel, true);

        /// <summary>Loads display values without saving preferences or changing the runtime.</summary>
        public static void LoadPreferences(SettingsModel settings, ISettingsRuntime runtime)
        {
            settings.Load();
            // SettingsModel's defaults are not the active platform's audio or quality defaults.
            var volume = PlayerPrefs.HasKey(MasterVolumeKey) ? settings.MasterVolume : runtime.CurrentMasterVolume;
            settings.SetMasterVolume(float.IsNaN(volume) || float.IsInfinity(volume) ? 1f : volume);
            var quality = PlayerPrefs.HasKey(GraphicsQualityKey) ? settings.GraphicsQuality : runtime.CurrentQualityLevel;
            var maxQuality = Mathf.Max(0, Mathf.Min(runtime.QualityNames.Count, 4) - 1);
            settings.SetGraphicsQuality(Mathf.Clamp(quality, 0, maxQuality));
            settings.SetLanguage("en");
        }

        /// <summary>Restores saved choices at scene startup; missing values retain their live defaults.</summary>
        public static void ApplySavedPreferences(SettingsModel settings, ISettingsRuntime runtime)
        {
            if (!PlayerPrefs.HasKey(MasterVolumeKey) && !PlayerPrefs.HasKey(GraphicsQualityKey)) return;
            LoadPreferences(settings, runtime);
            runtime.ApplyMasterVolume(settings.MasterVolume);
            runtime.ApplyQualityLevel(settings.GraphicsQuality);
        }
    }
}
