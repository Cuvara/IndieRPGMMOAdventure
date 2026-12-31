namespace Tests.Editor.EntityCap
{
    using System;
    using System.IO;
    using NUnit.Framework;
    using Scripts.Benchmark.EntityCap;
    using Scripts.Benchmark.EntityCap.Editor;
    using UnityEditor;

    /// <summary>The builder's command line and the plan it bakes into the boot scene.</summary>
    public sealed class EntityCapBuildArgsTests
    {
        [Test]
        public void NoFlags_BakesTheDefaultPlan()
        {
            Assert.That(EntityCapBuildArgs.TryParse(Array.Empty<string>(), out var baked, out var error), Is.True, error);

            Assert.That(baked.Arm, Is.EqualTo("gameobject"));
            Assert.That(baked.Phases, Is.EqualTo(EntityCapBakedSettings.DefaultPhases));
            Assert.That(baked.SnapshotHz, Is.EqualTo(15));
            Assert.That(baked.AutoQuit, Is.True);
        }

        [Test]
        public void EveryFlag_LandsInTheBakedPlan()
        {
            var args = new[]
            {
                "-entityCapArm", "DOTS", "-entityCapPhases", "50:10,100:10", "-entityCapWarmup", "5",
                "-entityCapSettle", "2", "-entityCapSeed", "7", "-entityCapSnapshotHz", "20", "-entityCapNoQuit",
            };

            Assert.That(EntityCapBuildArgs.TryParse(args, out var baked, out var error), Is.True, error);

            Assert.That(baked.Arm, Is.EqualTo("dots"), "normalised to the flag spelling");
            Assert.That(baked.Phases, Is.EqualTo("50:10,100:10"));
            Assert.That(baked.WarmupSeconds, Is.EqualTo(5f));
            Assert.That(baked.SettleSeconds, Is.EqualTo(2f));
            Assert.That(baked.Seed, Is.EqualTo(7));
            Assert.That(baked.SnapshotHz, Is.EqualTo(20));
            Assert.That(baked.AutoQuit, Is.False);
        }

        [TestCase("-entityCapArm", "both")]
        [TestCase("-entityCapPhases", "50;100")]
        [TestCase("-entityCapWarmup", "-1")]
        [TestCase("-entityCapSeed", "seven")]
        [TestCase("-entityCapSnapshotHz", "0")]
        public void AnInvalidValue_RefusesTheBuild(string flag, string value)
        {
            Assert.That(EntityCapBuildArgs.TryParse(new[] { flag, value }, out _, out var error), Is.False);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
        [Test]
        public void LocationFor_OnePlayerPerTargetAndArm()
        {
            Assert.That(
                EntityCapPlayerBuilder.LocationFor(BuildTarget.StandaloneWindows64, "Builds/EntityCap", "dots"),
                Is.EqualTo(Path.Combine("Builds/EntityCap", "StandaloneWindows64-dots", "EntityCap-dots.exe")));
            Assert.That(
                EntityCapPlayerBuilder.LocationFor(BuildTarget.Android, "Builds/EntityCap", "gameobject"),
                Is.EqualTo(Path.Combine("Builds/EntityCap", "Android-gameobject", "EntityCap-gameobject.apk")));
        }

        [Test]
        public void GeneratedScene_LivesUnderTheHarnessFolder()
        {
            Assert.That(EntityCapPlayerBuilder.ScenePath, Does.StartWith("Assets/Scripts/Benchmark/EntityCap/Generated/"));
            Assert.That(EntityCapPlayerBuilder.ScenePath, Does.EndWith(".unity"));
        }
#endif
    }
}
