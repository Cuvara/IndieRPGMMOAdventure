namespace Tests.Editor
{
    using NUnit.Framework;
    using Scripts;
    using UnityEngine;

    public sealed class FrameRateCapTests
    {
        [Test]
        public void Android_DefaultTargetIs30()
        {
            Assert.AreEqual(30, FrameRateCap.AndroidTargetFps);
            Assert.AreEqual(30, FrameRateCap.DefaultTargetFpsFor(RuntimePlatform.Android));
        }

        [TestCase(RuntimePlatform.WindowsPlayer)]
        [TestCase(RuntimePlatform.LinuxPlayer)]
        [TestCase(RuntimePlatform.OSXPlayer)]
        [TestCase(RuntimePlatform.WebGLPlayer)]
        [TestCase(RuntimePlatform.WindowsEditor)]
        public void OtherPlatforms_DefaultTargetIsUncapped(RuntimePlatform platform)
        {
            Assert.AreEqual(0, FrameRateCap.DefaultTargetFpsFor(platform));
        }

        [TestCase("60", 60)]
        [TestCase("0", 0)]
        [TestCase("-1", -1)]
        [TestCase("-30", -30)]
        public void CommandLine_OverridesAndroidDefault(string value, int expected)
        {
            Assert.AreEqual(expected, FrameRateCap.ResolveFromCommandLine(
                new[] { "-targetFps", value }, FrameRateCap.DefaultTargetFpsFor(RuntimePlatform.Android)));
        }

        [TestCase("invalid")]
        [TestCase("2147483648")]
        public void MalformedValue_UsesAndroidDefault(string value)
        {
            Assert.AreEqual(30, FrameRateCap.ResolveFromCommandLine(
                new[] { "-targetFps", value }, FrameRateCap.DefaultTargetFpsFor(RuntimePlatform.Android)));
        }

        [Test]
        public void MissingArguments_UseAndroidDefault()
        {
            int fallback = FrameRateCap.DefaultTargetFpsFor(RuntimePlatform.Android);
            Assert.AreEqual(30, FrameRateCap.ResolveFromCommandLine(null, fallback));
            Assert.AreEqual(30, FrameRateCap.ResolveFromCommandLine(new string[0], fallback));
            Assert.AreEqual(30, FrameRateCap.ResolveFromCommandLine(new[] { "player", "-other" }, fallback));
            Assert.AreEqual(30, FrameRateCap.ResolveFromCommandLine(new[] { "-targetFps" }, fallback));
        }

        [Test]
        public void CommandLineFlag_IsCaseInsensitive()
        {
            Assert.AreEqual(60, FrameRateCap.ResolveFromCommandLine(new[] { "-TARGETFPS", "60" }, 30));
        }

        [Test]
        public void OneArgumentOverload_KeepsUncappedFallback()
        {
            Assert.AreEqual(0, FrameRateCap.DefaultTargetFps);
            Assert.AreEqual(0, FrameRateCap.ResolveFromCommandLine(null));
            Assert.AreEqual(0, FrameRateCap.ResolveFromCommandLine(new string[0]));
            Assert.AreEqual(0, FrameRateCap.ResolveFromCommandLine(new[] { "player" }));
            Assert.AreEqual(0, FrameRateCap.ResolveFromCommandLine(new[] { "-targetFps", "invalid" }));
            Assert.AreEqual(0, FrameRateCap.ResolveFromCommandLine(new[] { "-targetFps" }));
            Assert.AreEqual(60, FrameRateCap.ResolveFromCommandLine(new[] { "-targetFps", "60" }));
            Assert.AreEqual(0, FrameRateCap.ResolveFromCommandLine(new[] { "-targetFps", "0" }));
            Assert.AreEqual(-1, FrameRateCap.ResolveFromCommandLine(new[] { "-targetFps", "-1" }));
        }
    }
}
