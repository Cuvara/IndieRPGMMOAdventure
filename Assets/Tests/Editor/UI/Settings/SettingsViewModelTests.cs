namespace Tests.Editor.UI.Settings
{
    using System.Collections.Generic;
    using System.Reflection;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEngine;

    public sealed class SettingsViewModelTests : SettingsTestContext
    {
        [Test]
        public void Open_ReadsPersistedModelValues()
        {
            PlayerPrefs.SetFloat("settings.master_volume", 0.35f);
            PlayerPrefs.SetInt("settings.graphics_quality", 1);
            PlayerPrefs.SetString("settings.language", "en");
            this.Open();
            Assert.That(this.ViewModel.MasterVolume, Is.EqualTo(this.Model.MasterVolume).And.EqualTo(0.35f));
            Assert.That(this.ViewModel.GraphicsQualityIndex, Is.EqualTo(this.Model.GraphicsQuality).And.EqualTo(1));
            Assert.That(this.ViewModel.GraphicsQuality, Is.EqualTo("PC"));
            Assert.That(this.Model.Language, Is.EqualTo("en"));
            Assert.That(this.ViewModel.Language, Is.EqualTo("English"));
            Assert.That(this.Runtime.Applies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.music_volume"), Is.False, "opening must not call SettingsModel.Save");
        }

        [Test]
        public void Open_WithoutSavedPreferences_ShowsLiveMobileAndVolumeWithoutSavingOrApplying()
        {
            this.Runtime.CurrentMasterVolume = 0.65f;
            this.Runtime.CurrentQualityLevel = 0;
            this.Open();
            Assert.That(this.ViewModel.QualityChoices, Is.EqualTo(new[] { "Mobile", "PC" }));
            Assert.That(this.ViewModel.GraphicsQualityIndex, Is.Zero);
            Assert.That(this.ViewModel.GraphicsQuality, Is.EqualTo("Mobile"));
            Assert.That(this.ViewModel.MasterVolume, Is.EqualTo(0.65f));
            Assert.That(this.Runtime.Applies, Is.Zero);
            foreach (var key in new[] { "settings.master_volume", "settings.music_volume", "settings.sfx_volume",
                         "settings.graphics_quality", "settings.fullscreen", "settings.vsync", "settings.language" })
                Assert.That(PlayerPrefs.HasKey(key), Is.False, key + " must remain absent after Open");
        }

        [Test]
        public void Open_WithoutSavedQuality_UsesLivePcLevelInsteadOfModelDefault()
        {
            this.Runtime.CurrentQualityLevel = 1;
            this.Open();
            Assert.That(this.ViewModel.GraphicsQualityIndex, Is.EqualTo(1));
            Assert.That(this.ViewModel.GraphicsQuality, Is.EqualTo("PC"));
            Assert.That(this.Runtime.Applies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.graphics_quality"), Is.False);
        }

        [Test]
        public void Reopen_ReloadsLiveUnsavedValuesWithoutSavingOrApplying()
        {
            this.Open();
            this.Subscriptions.Dispose();
            this.Runtime.CurrentMasterVolume = 0.45f;
            this.Runtime.CurrentQualityLevel = 1;
            this.Subscriptions = new ScreenSubscriptions();
            this.Open();
            Assert.That(this.ViewModel.MasterVolume, Is.EqualTo(0.45f));
            Assert.That(this.ViewModel.GraphicsQualityIndex, Is.EqualTo(1));
            Assert.That(this.Runtime.Applies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.master_volume"), Is.False);
            Assert.That(PlayerPrefs.HasKey("settings.graphics_quality"), Is.False);
        }

        [Test]
        public void EditingVolumeAndQuality_AppliesEachIndependentlyAndCommitsOnSelection()
        {
            this.Open();
            var changed = new List<string>();
            this.ViewModel.propertyChanged += (_, args) => changed.Add(args.propertyName);
            this.ViewModel.MasterVolume = 0.2f;
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.master_volume"), Is.False, "dragging must not save");
            this.ViewModel.GraphicsQualityIndex = 1;
            Assert.That(this.Model.MasterVolume, Is.EqualTo(0.2f));
            Assert.That(this.Model.GraphicsQuality, Is.EqualTo(1));
            Assert.That(changed, Does.Contain(nameof(SettingsViewModel.MasterVolume)));
            Assert.That(changed, Does.Contain(nameof(SettingsViewModel.GraphicsQuality)));
            Assert.That(changed, Does.Contain(nameof(SettingsViewModel.GraphicsQualityIndex)));
            var loaded = new SettingsModel();
            loaded.Load();
            Assert.That(loaded.MasterVolume, Is.EqualTo(0.2f));
            Assert.That(loaded.GraphicsQuality, Is.EqualTo(1));
            Assert.That(this.Runtime.Applies, Is.EqualTo(2));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1), "quality selection must not reapply audio");
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.AppliedMasterVolume, Is.EqualTo(0.2f));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(1));
        }

        [Test]
        public void VolumeDrag_AppliesOnlyAudioAndSavesFinalValueWhenScreenCloses()
        {
            PlayerPrefs.SetFloat("settings.master_volume", 0.8f);
            this.Open();
            foreach (var value in new[] { 0.2f, 0.4f, 0.6f })
            {
                this.ViewModel.MasterVolume = value;
                Assert.That(this.Runtime.CurrentMasterVolume, Is.EqualTo(value), "audio must change live");
                Assert.That(this.Runtime.QualityApplies, Is.Zero);
                Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(0.8f));
                Assert.That(PlayerPrefs.HasKey("settings.music_volume"), Is.False, "dragging must not call Save");
            }
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(3));
            this.Subscriptions.Dispose();
            var loaded = new SettingsModel();
            loaded.Load();
            Assert.That(loaded.MasterVolume, Is.EqualTo(0.6f));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(3), "closing must not reapply audio");
            Assert.That(this.Runtime.QualityApplies, Is.Zero);
            Assert.That(this.Subscriptions.LiveCount, Is.Zero);
            this.Subscriptions = new ScreenSubscriptions();
            this.Open();
            Assert.That(this.ViewModel.MasterVolume, Is.EqualTo(0.6f));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(3), "reopening must only load");
            Assert.That(this.Runtime.QualityApplies, Is.Zero);
        }

        [Test]
        public void VolumeEdit_AfterQualitySelection_RemainsUnsavedUntilScreenCloses()
        {
            this.Open();
            this.ViewModel.GraphicsQualityIndex = 1;
            Assert.That(this.Runtime.VolumeApplies, Is.Zero);
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetInt("settings.graphics_quality"), Is.EqualTo(1));
            this.ViewModel.MasterVolume = 0.25f;
            this.ViewModel.MasterVolume = 0.5f;
            Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(1f));
            this.Subscriptions.Dispose();
            Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(0.5f));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(2));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
        }

        [Test]
        public void Volume_ClampsBothBoundsAndRejectsNonFiniteInput()
        {
            this.Open();
            this.ViewModel.MasterVolume = -2f;
            Assert.That(this.Model.MasterVolume, Is.Zero);
            this.ViewModel.MasterVolume = 2f;
            Assert.That(this.Model.MasterVolume, Is.EqualTo(1f));
            this.ViewModel.MasterVolume = float.NaN;
            this.ViewModel.MasterVolume = float.PositiveInfinity;
            this.ViewModel.MasterVolume = float.NegativeInfinity;
            Assert.That(this.Model.MasterVolume, Is.EqualTo(1f));
            Assert.That(this.Runtime.Applies, Is.EqualTo(2));
        }

        [Test]
        public void Open_NormalizesDisplayWithoutRewritingOutOfRangePreferencesOrUnsupportedLocale()
        {
            PlayerPrefs.SetFloat("settings.master_volume", -3f);
            PlayerPrefs.SetInt("settings.graphics_quality", 99);
            PlayerPrefs.SetString("settings.language", "vi");
            this.Open();
            Assert.That(this.Model.MasterVolume, Is.Zero);
            Assert.That(this.Model.GraphicsQuality, Is.EqualTo(1));
            Assert.That(this.Model.Language, Is.EqualTo("en"));
            Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(-3f));
            Assert.That(PlayerPrefs.GetInt("settings.graphics_quality"), Is.EqualTo(99));
            Assert.That(PlayerPrefs.GetString("settings.language"), Is.EqualTo("vi"));
            Assert.That(this.Runtime.Applies, Is.Zero);
        }

        [Test]
        public void Open_NormalizesHighVolumeAndNegativeQuality()
        {
            PlayerPrefs.SetFloat("settings.master_volume", 4f);
            PlayerPrefs.SetInt("settings.graphics_quality", -10);
            this.Open();
            Assert.That(this.Model.MasterVolume, Is.EqualTo(1f));
            Assert.That(this.Model.GraphicsQuality, Is.Zero);
            Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(4f));
            Assert.That(PlayerPrefs.GetInt("settings.graphics_quality"), Is.EqualTo(-10));
            Assert.That(this.Runtime.Applies, Is.Zero);
        }

        [Test]
        public void Quality_RejectsUnknownNamesAndOutOfRangeIndices()
        {
            this.Open();
            this.ViewModel.GraphicsQuality = "Unknown";
            this.ViewModel.GraphicsQualityIndex = -1;
            this.ViewModel.GraphicsQualityIndex = 2;
            Assert.That(this.Model.GraphicsQuality, Is.Zero);
            Assert.That(this.Runtime.Applies, Is.Zero);
            this.ViewModel.GraphicsQuality = "PC";
            Assert.That(this.Model.GraphicsQuality, Is.EqualTo(1));
            Assert.That(this.Runtime.Applies, Is.EqualTo(1));
        }

        [Test]
        public void UnchangedInput_AndClose_DoNotSaveOrApply()
        {
            this.Open();
            this.ViewModel.MasterVolume = this.ViewModel.MasterVolume;
            this.ViewModel.GraphicsQualityIndex = this.ViewModel.GraphicsQualityIndex;
            this.ViewModel.LanguageIndex = this.ViewModel.LanguageIndex;
            this.Subscriptions.Dispose();
            Assert.That(this.Runtime.Applies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.master_volume"), Is.False);
            Assert.That(PlayerPrefs.HasKey("settings.graphics_quality"), Is.False);
            Assert.That(PlayerPrefs.HasKey("settings.language"), Is.False);
        }

        [Test]
        public void Language_OnlyAcceptsShippedEnglishAndNotifiesWhenCorrectingModel()
        {
            this.Open();
            Assert.That(this.ViewModel.LanguageChoices, Is.EqualTo(new[] { "English" }));
            this.Model.SetLanguage("invalid");
            var changed = new List<string>();
            this.ViewModel.propertyChanged += (_, args) => changed.Add(args.propertyName);
            this.ViewModel.Language = "Vietnamese";
            this.ViewModel.Language = null;
            this.ViewModel.LanguageIndex = 1;
            Assert.That(this.Model.Language, Is.EqualTo("invalid"));
            Assert.That(changed, Is.Empty);
            this.ViewModel.LanguageIndex = 0;
            Assert.That(this.Model.Language, Is.EqualTo("en"));
            Assert.That(changed, Does.Contain(nameof(SettingsViewModel.Language)));
            Assert.That(PlayerPrefs.GetString("settings.language"), Is.EqualTo("en"));
            Assert.That(this.Runtime.Applies, Is.Zero, "language selection must not reapply audio or quality");
        }

        [Test]
        public void LanguageSelection_CommitsPendingVolumeWithoutReapplyingRuntime()
        {
            this.Open();
            this.ViewModel.MasterVolume = 0.25f;
            Assert.That(PlayerPrefs.HasKey("settings.master_volume"), Is.False);
            this.Model.SetLanguage("invalid");
            this.ViewModel.LanguageIndex = 0;
            Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(0.25f));
            Assert.That(PlayerPrefs.GetString("settings.language"), Is.EqualTo("en"));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.Zero);
            // A committed selection leaves no pending save to overwrite a later preference write.
            PlayerPrefs.SetFloat("settings.master_volume", 0.75f);
            this.Subscriptions.Dispose();
            Assert.That(PlayerPrefs.GetFloat("settings.master_volume"), Is.EqualTo(0.75f));
            Assert.That(this.Runtime.VolumeApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.Zero);
        }

        [Test]
        public void Logout_RequiresConfirmationAndSkipsSecondPressWhileRunning()
        {
            this.Open();
            this.Session.Pending = new UniTaskCompletionSource();
            this.ViewModel.Logout.Execute();
            Assert.That(this.Session.Calls, Is.Zero);
            this.ViewModel.RequestLogout.Execute();
            Assert.That(this.ViewModel.ConfirmingLogout, Is.True);
            this.ViewModel.Logout.Execute();
            this.ViewModel.Logout.Execute();
            Assert.That(this.Session.Calls, Is.EqualTo(1));
            Assert.That(this.ViewModel.Busy, Is.True);
            Assert.That(this.ViewModel.Close.CanExecute, Is.False);
            Assert.That(this.ViewModel.Logout.CanExecute, Is.False);
            this.Session.Pending.TrySetResult();
            Assert.That(this.ViewModel.Busy, Is.False);
            Assert.That(this.ViewModel.Close.CanExecute, Is.True);
        }

        [Test]
        public void ConfirmationAndDisposal_PreventEditsAndReleaseSubscriptions()
        {
            this.Open();
            this.ViewModel.RequestLogout.Execute();
            this.ViewModel.MasterVolume = 0.1f;
            Assert.That(this.Model.MasterVolume, Is.EqualTo(1f));
            this.ViewModel.CancelLogout.Execute();
            Assert.That(this.ViewModel.CanEdit, Is.True);
            Assert.That(this.Subscriptions.LiveCount, Is.GreaterThan(0));
            this.Subscriptions.Dispose();
            Assert.That(this.Subscriptions.LiveCount, Is.Zero);
            Assert.That(this.ViewModel.CanEdit, Is.False);
            this.ViewModel.MasterVolume = 0.2f;
            Assert.That(this.Model.MasterVolume, Is.EqualTo(1f));
        }

        [Test]
        public void DisposingScreen_CancelsInFlightLogout()
        {
            this.Open();
            this.Session.Pending = new UniTaskCompletionSource();
            this.ViewModel.RequestLogout.Execute();
            this.ViewModel.Logout.Execute();
            Assert.That(this.Session.SeenToken.CanBeCanceled, Is.True);
            this.Subscriptions.Dispose();
            Assert.That(this.Session.SeenToken.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Close_RequestsNavigatorPop()
        {
            this.Open();
            var navigator = new FakeNavigator();
            // The package intentionally keeps its flow-driving seam internal. Exercise that
            // seam, rather than modifying production visibility solely for client tests.
            var flow = typeof(BaseScreenViewModel).Assembly.GetType("Cuvara.UIToolkit.Flow.IFlowDriven", true);
            flow.GetMethod("AttachNavigator").Invoke(this.ViewModel, new object[] { navigator });
            this.ViewModel.Close.ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(navigator.Pops, Is.EqualTo(1));
        }

        [Test]
        public void Back_AllowsNavigatorPopUnlessConfirmingOrBusy()
        {
            this.Open();
            Assert.That(this.BackConsumed(), Is.False, "false delegates the pop to ScreenNavigator");
            this.ViewModel.RequestLogout.Execute();
            Assert.That(this.BackConsumed(), Is.True);
            Assert.That(this.ViewModel.ConfirmingLogout, Is.False);
            Assert.That(this.BackConsumed(), Is.False);
            this.ViewModel.RequestLogout.Execute();
            this.Session.Pending = new UniTaskCompletionSource();
            this.ViewModel.Logout.Execute();
            Assert.That(this.BackConsumed(), Is.True);
            Assert.That(this.Session.Calls, Is.EqualTo(1));
        }

        private bool BackConsumed() => (bool)typeof(SettingsViewModel)
            .GetMethod("OnBackRequested", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(this.ViewModel, null);
    }
}
