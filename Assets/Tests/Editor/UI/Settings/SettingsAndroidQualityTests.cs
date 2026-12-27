namespace Tests.Editor.UI.Settings
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Cuvara.UIToolkit.Flow;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEngine;
    using UnityEngine.UIElements;

    public sealed class SettingsAndroidQualityTests : SettingsTestContext
    {
        private void UseAndroidChoices()
        {
            this.Runtime.QualityNames = new[] { "Mobile", "Low" };
            this.ViewModel = new SettingsViewModel(this.Model, this.Session, this.Runtime);
        }

        [Test]
        public void Open_ListsBothAndroidLevelsAndUsesUnsavedLowDefault()
        {
            this.UseAndroidChoices();
            this.Runtime.CurrentQualityLevel = 1;
            this.Open();
            Assert.That(this.ViewModel.QualityChoices, Is.EqualTo(new[] { "Mobile", "Low" }));
            Assert.That(this.ViewModel.CanChooseQuality, Is.True);
            Assert.That(this.ViewModel.GraphicsQuality, Is.EqualTo("Low"));
            Assert.That(this.Runtime.Applies, Is.Zero);
            Assert.That(PlayerPrefs.HasKey("settings.graphics_quality"), Is.False);
        }

        [Test]
        public void Startup_SavedMobileChoiceWinsOverAndroidLowDefault()
        {
            this.UseAndroidChoices();
            this.Runtime.CurrentQualityLevel = 1;
            PlayerPrefs.SetInt("settings.graphics_quality", 0);

            SettingsRuntime.ApplySavedPreferences(this.Model, this.Runtime);

            Assert.That(this.Model.GraphicsQuality, Is.Zero);
            Assert.That(this.Runtime.CurrentQualityLevel, Is.Zero);
            Assert.That(this.Runtime.AppliedQualityLevel, Is.Zero);
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
        }

        [Test]
        public void SelectLow_AppliesItsIndexAndRestoresFromPlayerPrefsOnFreshStartup()
        {
            this.UseAndroidChoices();
            this.Open();
            this.ViewModel.GraphicsQualityIndex = 1;
            Assert.That(this.ViewModel.GraphicsQuality, Is.EqualTo("Low"));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(1));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(this.Runtime.VolumeApplies, Is.Zero);
            Assert.That(PlayerPrefs.GetInt("settings.graphics_quality", -1), Is.EqualTo(1));

            var restoredModel = new SettingsModel();
            var restoredRuntime = new FakeSettingsRuntime { QualityNames = new[] { "Mobile", "Low" } };
            SettingsRuntime.ApplySavedPreferences(restoredModel, restoredRuntime);
            Assert.That(restoredModel.GraphicsQuality, Is.EqualTo(1));
            Assert.That(restoredRuntime.AppliedQualityLevel, Is.EqualTo(1));
            Assert.That(restoredRuntime.QualityApplies, Is.EqualTo(1));
            var restoredViewModel = new SettingsViewModel(restoredModel, this.Session, restoredRuntime);
            using var subscriptions = new ScreenSubscriptions();
            restoredViewModel.Open(subscriptions);
            Assert.That(restoredViewModel.GraphicsQuality, Is.EqualTo("Low"));
            Assert.That(restoredRuntime.QualityApplies, Is.EqualTo(1), "opening must not apply again");
        }

        [TestCase(-1, 0)]
        [TestCase(3, 1)]
        public void Startup_ClampsSavedIndexToTwoLevelsWithoutRewritingPreference(int saved, int expected)
        {
            this.UseAndroidChoices();
            PlayerPrefs.SetInt("settings.graphics_quality", saved);
            SettingsRuntime.ApplySavedPreferences(this.Model, this.Runtime);
            this.Open();
            Assert.That(this.Model.GraphicsQuality, Is.EqualTo(expected));
            Assert.That(this.ViewModel.GraphicsQualityIndex, Is.EqualTo(expected));
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(expected));
            Assert.That(this.Runtime.QualityApplies, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetInt("settings.graphics_quality"), Is.EqualTo(saved));
        }

        [Test]
        public void AppendedLow_PreservesExistingPcIndexAndUsesGlobalLowIndex()
        {
            this.Runtime.QualityNames = new[] { "Mobile", "PC", "Low" };
            this.ViewModel = new SettingsViewModel(this.Model, this.Session, this.Runtime);
            this.Open();
            Assert.That(this.ViewModel.QualityChoices[1], Is.EqualTo("PC"));
            this.ViewModel.GraphicsQuality = "Low";
            Assert.That(this.Runtime.AppliedQualityLevel, Is.EqualTo(2));
            Assert.That(PlayerPrefs.GetInt("settings.graphics_quality", -1), Is.EqualTo(2));
        }

        [Test]
        public void ProjectQualitySettings_IncludeLowOnAndroidAndDefaultToLow()
        {
            // Read the real serialized project asset, independent of the Editor's active build target.
            var yaml = File.ReadAllText(Path.Combine(Application.dataPath, "../ProjectSettings/QualitySettings.asset"));
            var levels = Regex.Matches(yaml, @"(?m)^    name: (.+)\r?$")
                .Cast<Match>().Select(match => match.Groups[1].Value.Trim()).ToArray();
            var lowIndex = Array.IndexOf(levels, "Low");
            Assert.That(lowIndex, Is.GreaterThanOrEqualTo(0), "Low must exist in the real quality asset");
            Assert.That(lowIndex, Is.GreaterThan(Array.IndexOf(levels, "PC")), "append Low to keep saved indices stable");
            var levelBlocks = Regex.Matches(yaml, @"(?ms)^  - serializedVersion: 4\r?$(.*?)(?=^  - serializedVersion: 4\r?$|^  m_TextureMipmapLimitGroupNames:)")
                .Cast<Match>().Select(match => match.Value).ToArray();
            var mobile = levelBlocks.Single(block => Regex.IsMatch(block, @"(?m)^    name: Mobile\r?$"));
            Assert.That(Regex.IsMatch(mobile, @"(?m)^    - Android\r?$"), Is.False,
                "Mobile must remain available on Android");
            foreach (var level in levelBlocks.Where(block => !Regex.IsMatch(block, @"(?m)^    - Android\r?$")))
            {
                Assert.That(Regex.IsMatch(level, @"(?m)^    vSyncCount: 0\r?$"), Is.True,
                    "every Android-available quality level must leave vSync disabled");
            }
            var androidDefault = Regex.Match(yaml, @"(?m)^    Android: (\d+)\r?$");
            Assert.That(androidDefault.Success, Is.True);
            var defaultIndex = int.Parse(androidDefault.Groups[1].Value);
            Assert.That(defaultIndex, Is.InRange(0, levels.Length - 1));
            Assert.That(levels[defaultIndex], Is.EqualTo("Low"));
            var standaloneDefault = Regex.Match(yaml, @"(?m)^    Standalone: (\d+)\r?$");
            Assert.That(standaloneDefault.Success, Is.True);
            Assert.That(levels[int.Parse(standaloneDefault.Groups[1].Value)], Is.EqualTo("PC"));
        }

        [Test]
        public void ProjectSettings_OptimizedFramePacingIsDisabled()
        {
            var yaml = File.ReadAllText(Path.Combine(Application.dataPath, "../ProjectSettings/ProjectSettings.asset"));
            Assert.That(Regex.IsMatch(yaml, @"(?m)^  androidUseSwappy: 0\r?$"), Is.True);
        }

        [Test]
        public void PickedDiagnostic_NamedElement_UsesNameAndPositionMode() =>
            Assert.That(SettingsTapDiagnostic.FormatPicked(new Button { name = "open-settings", pickingMode = PickingMode.Position }),
                Is.EqualTo("[Settings] picked open-settings (Position)"));

        [Test]
        public void PickedDiagnostic_UnnamedElement_UsesTypeName() =>
            Assert.That(SettingsTapDiagnostic.FormatPicked(new Label { pickingMode = PickingMode.Position }),
                Is.EqualTo("[Settings] picked Label (Position)"));

        [Test]
        public void PickedDiagnostic_NullElement_UsesNoneAndIgnoreMode() =>
            Assert.That(SettingsTapDiagnostic.FormatPicked(null),
                Is.EqualTo("[Settings] picked <none> (Ignore)"));

        [Test]
        public void PickedDiagnostic_IgnoreElement_ReportsIgnoreMode() =>
            Assert.That(SettingsTapDiagnostic.FormatPicked(new VisualElement { name = "overlay", pickingMode = PickingMode.Ignore }),
                Is.EqualTo("[Settings] picked overlay (Ignore)"));
    }
}
