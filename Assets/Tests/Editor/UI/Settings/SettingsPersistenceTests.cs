namespace Tests.Editor.UI.Settings
{
    using Cuvara.UIToolkit.Flow;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEngine;

    public sealed class SettingsPersistenceTests : SettingsTestContext
    {
        [Test]
        public void Startup_WithoutSavedPreferences_DoesNotApplyOrCreatePreferences()
        {
            SettingsRuntime.ApplySavedPreferences(this.Model, this.Runtime);
            Assert.That(this.Runtime.Applies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.master_volume"), Is.False);
            Assert.That(PlayerPrefs.HasKey("settings.graphics_quality"), Is.False);
        }

        [Test]
        public void Startup_RestoresSavedVolumeAndQualityWithoutSavingOrApplyingAgainOnOpen()
        {
            PlayerPrefs.SetFloat("settings.master_volume", 0.375f);
            PlayerPrefs.SetInt("settings.graphics_quality", 1);
            SettingsRuntime.ApplySavedPreferences(this.Model, this.Runtime);
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.AppliedMasterVolume, Is.EqualTo(0.375f));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(1));
            this.Open();
            Assert.That(this.ViewModel.MasterVolume, Is.EqualTo(0.375f));
            Assert.That(this.ViewModel.GraphicsQualityIndex, Is.EqualTo(1));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey("settings.fullscreen"), Is.False, "startup must not call Save");
            Assert.That(PlayerPrefs.HasKey("settings.vsync"), Is.False);
        }

        [Test]
        public void Startup_WithSavedVolumeOnly_KeepsLiveMobileQualityAndDoesNotSaveIt()
        {
            PlayerPrefs.SetFloat("settings.master_volume", 0.25f);
            SettingsRuntime.ApplySavedPreferences(this.Model, this.Runtime);
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.AppliedMasterVolume, Is.EqualTo(0.25f));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.graphics_quality"), Is.False);
        }

        [Test]
        public void Startup_WithSavedQualityOnly_KeepsLiveVolumeAndDoesNotSaveIt()
        {
            this.Runtime.CurrentMasterVolume = 0.6f;
            PlayerPrefs.SetInt("settings.graphics_quality", 1);
            SettingsRuntime.ApplySavedPreferences(this.Model, this.Runtime);
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.AppliedMasterVolume, Is.EqualTo(0.6f));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey("settings.master_volume"), Is.False);
        }

        [Test]
        public void PackageSave_CreatesExpectedKeysUsedToRestoreRuntimePreferences()
        {
            this.Model.Load();
            this.Model.SetMasterVolume(0.375f);
            this.Model.SetGraphicsQuality(1);
            this.Model.Save();
            foreach (var key in new[] { "settings.master_volume", "settings.music_volume", "settings.sfx_volume",
                         "settings.graphics_quality", "settings.fullscreen", "settings.vsync", "settings.language" })
                Assert.That(PlayerPrefs.HasKey(key), Is.True, "SettingsModel.Save must create " + key);
            // Different live defaults detect either private key drifting in SettingsRuntime.
            this.Runtime.CurrentMasterVolume = 0.9f;
            this.Runtime.CurrentQualityLevel = 0;
            SettingsRuntime.ApplySavedPreferences(new SettingsModel(), this.Runtime);
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.AppliedMasterVolume, Is.EqualTo(0.375f));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(1));
        }

        [Test]
        public void SaveThenFreshLoad_RoundTripsVolumeQualityAndLanguage()
        {
            this.Model.Load();
            this.Model.SetMasterVolume(0.375f);
            this.Model.SetGraphicsQuality(3);
            this.Model.SetLanguage("en");
            this.Model.Save();
            var loaded = new SettingsModel();
            loaded.Load();
            Assert.That(loaded, Is.Not.SameAs(this.Model));
            Assert.That(loaded.MasterVolume, Is.EqualTo(0.375f));
            Assert.That(loaded.GraphicsQuality, Is.EqualTo(3));
            Assert.That(loaded.Language, Is.EqualTo("en"));
            // Change every target value and reload the SAME reader to rule out default-only coverage.
            this.Model.SetMasterVolume(0.625f);
            this.Model.SetGraphicsQuality(0);
            this.Model.SetLanguage("vi"); // Package persistence is locale-agnostic; the client restricts selection.
            this.Model.Save();
            loaded.Load();
            Assert.That(loaded.MasterVolume, Is.EqualTo(0.625f));
            Assert.That(loaded.GraphicsQuality, Is.Zero);
            Assert.That(loaded.Language, Is.EqualTo("vi"));
        }
    }
}
