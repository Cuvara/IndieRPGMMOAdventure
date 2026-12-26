namespace Tests.Editor.UI.Settings
{
    using System;
    using NUnit.Framework;
    using Scripts.DI;
    using UnityEngine;

    public sealed class SettingsSceneEntryPointTests
    {
        [Test]
        public void DisposeBeforeStart_IsSafeAndNeverResolvesTheUiHost()
        {
            var resolutions = 0;
            var entry = new MainSceneInstaller.SettingsSceneEntryPoint(() =>
            {
                resolutions++;
                throw new InvalidOperationException("UI host must not be resolved after disposal");
            });
            Assert.That(resolutions, Is.Zero, "construction must also be lazy");
            Assert.DoesNotThrow(() =>
            {
                entry.Dispose();
                entry.Dispose();
                entry.Start();
                entry.Tick();
            });
            Assert.That(resolutions, Is.Zero);
        }

        [Test]
        public void StartInBatchmode_DoesNotResolveTheUiHost()
        {
            if (!Application.isBatchMode) Assert.Ignore("This branch is exercised by PR CI in batchmode.");
            var resolutions = 0;
            using var entry = new MainSceneInstaller.SettingsSceneEntryPoint(() =>
            {
                resolutions++;
                throw new InvalidOperationException("Batchmode must stay headless");
            });
            Assert.DoesNotThrow(() => { entry.Start(); entry.Start(); entry.Tick(); });
            Assert.That(resolutions, Is.Zero);
        }
    }
}
