namespace Tests.Runtime
{
    using System.Collections;
    using NUnit.Framework;
    using Scripts;
    using UnityEngine;
    using UnityEngine.TestTools;

    public sealed class FrameRateCapPlayModeTests
    {
        [UnityTest]
        public IEnumerator RuntimeInitialisation_AppliesPlatformTargetAndKeepsVSyncOff()
        {
            yield return null;

            int resolved = FrameRateCap.ResolveFromCommandLine(
                System.Environment.GetCommandLineArgs(), FrameRateCap.DefaultTargetFpsFor(Application.platform));
            int expected = resolved > 0 ? resolved : -1;

            Assert.AreEqual(expected, Application.targetFrameRate);
            Assert.AreEqual(0, QualitySettings.vSyncCount);
        }
    }
}
