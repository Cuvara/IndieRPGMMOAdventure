namespace Tests.Editor.UI.Settings
{
    using Cuvara.UIToolkit.Flow;
    using NUnit.Framework;

    public sealed class SettingsPersistenceTests : SettingsTestContext
    {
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
