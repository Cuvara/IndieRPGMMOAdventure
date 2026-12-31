namespace Tests.Editor.EntityCap
{
    using System;
    using System.Linq;
    using NUnit.Framework;
    using Scripts.Benchmark.EntityCap;

    /// <summary>The run-time plan: baked defaults, and each desktop flag over them.</summary>
    public sealed class EntityCapArgsTests
    {
        [Test]
        public void NoArgs_RunsTheBakedPlan()
        {
            var plan = EntityCapArgs.Resolve(Array.Empty<string>(), new EntityCapBakedSettings());

            Assert.That(plan.IsValid, Is.True, plan.Error);
            Assert.That(plan.Arm, Is.EqualTo(EntityCapArm.GameObject));
            Assert.That(plan.Label, Is.EqualTo("entitycap-gameobject"));
            Assert.That(plan.Phases.Select(p => p.EntityCount), Is.EqualTo(new[] { 50, 100, 200, 400, 800 }));
            Assert.That(plan.Phases.Select(p => p.Seconds), Is.All.EqualTo(30f));
            Assert.That(plan.Phases[0].Label, Is.EqualTo("ramp-50"));
            Assert.That(plan.PeakCount, Is.EqualTo(800));
            Assert.That(plan.SnapshotHz, Is.EqualTo(15));
            Assert.That(plan.Seed, Is.EqualTo(EntityCapBakedSettings.DefaultSeed));
            Assert.That(plan.WarmupSeconds, Is.EqualTo(10f));
            Assert.That(plan.SettleSeconds, Is.EqualTo(3f));
            Assert.That(plan.AutoQuit, Is.True);
        }

        [Test]
        public void BakedDots_WithoutFlags_IsTheDotsArm()
        {
            var plan = EntityCapArgs.Resolve(null, new EntityCapBakedSettings { Arm = "dots" });

            Assert.That(plan.IsValid, Is.True, plan.Error);
            Assert.That(plan.Arm, Is.EqualTo(EntityCapArm.Dots));
            Assert.That(plan.Label, Is.EqualTo("entitycap-dots"));
        }

        [TestCase("dots", EntityCapArm.Dots)]
        [TestCase("DOTS", EntityCapArm.Dots)]
        [TestCase("gameobject", EntityCapArm.GameObject)]
        [TestCase("GameObject", EntityCapArm.GameObject)]
        public void ArmFlag_OverridesTheBakedArm(string value, EntityCapArm expected)
        {
            var baked = new EntityCapBakedSettings { Arm = expected == EntityCapArm.Dots ? "gameobject" : "dots" };

            var plan = EntityCapArgs.Resolve(new[] { "player.exe", "-benchArm", value }, baked);

            Assert.That(plan.IsValid, Is.True, plan.Error);
            Assert.That(plan.Arm, Is.EqualTo(expected));
            Assert.That(plan.Label, Is.EqualTo(EntityCapArgs.LabelPrefix + EntityCapArgs.NameOf(expected)));
        }

        [TestCase("hybrid")]
        [TestCase("go")]
        public void ArmFlag_Unknown_IsAnError_NotAFallback(string value)
        {
            var plan = EntityCapArgs.Resolve(new[] { "-benchArm", value }, new EntityCapBakedSettings());

            Assert.That(plan.IsValid, Is.False);
            Assert.That(plan.Error, Does.Contain(value));
        }

        [Test]
        public void BakedArm_Unknown_IsAnError()
        {
            var plan = EntityCapArgs.Resolve(null, new EntityCapBakedSettings { Arm = "both" });

            Assert.That(plan.IsValid, Is.False);
        }

        [Test]
        public void PhasesFlag_OverridesTheBakedRamp()
        {
            var plan = EntityCapArgs.Resolve(new[] { "-benchPhases", "10:5,20:6" }, new EntityCapBakedSettings());

            Assert.That(plan.IsValid, Is.True, plan.Error);
            Assert.That(plan.Phases.Select(p => p.EntityCount), Is.EqualTo(new[] { 10, 20 }));
            Assert.That(plan.Phases.Select(p => p.Seconds), Is.EqualTo(new[] { 5f, 6f }));
            Assert.That(plan.PeakCount, Is.EqualTo(20));
            Assert.That(plan.PhasesText, Is.EqualTo("10:5,20:6"));
        }

        [TestCase("50,100")]
        [TestCase("50:0")]
        [TestCase("-5:10")]
        public void PhasesFlag_Malformed_IsAnError_NotTheBakedRamp(string value)
        {
            var plan = EntityCapArgs.Resolve(new[] { "-benchPhases", value }, new EntityCapBakedSettings());

            Assert.That(plan.IsValid, Is.False);
            Assert.That(plan.Error, Does.Contain(value));
        }

        [Test]
        public void SeedFlag_IsUsed_AndAMalformedSeedIsAnError()
        {
            Assert.That(EntityCapArgs.Resolve(new[] { "-benchSeed", "42" }, null).Seed, Is.EqualTo(42));
            Assert.That(EntityCapArgs.Resolve(new[] { "-benchSeed", "4x2" }, null).IsValid, Is.False);
        }

        [Test]
        public void SnapshotHzFlag_IsUsed_AndBelowOneIsAnError()
        {
            Assert.That(EntityCapArgs.Resolve(new[] { "-benchSnapshotHz", "30" }, null).SnapshotHz, Is.EqualTo(30));
            Assert.That(EntityCapArgs.Resolve(new[] { "-benchSnapshotHz", "0" }, null).IsValid, Is.False);
            Assert.That(EntityCapArgs.Resolve(null, new EntityCapBakedSettings { SnapshotHz = 0 }).IsValid, Is.False);
        }

        [Test]
        public void MaxFps_DefaultsTo5000OnDesktop_AndToTheRecorderDefaultOnMobile()
        {
            Assert.That(EntityCapArgs.Resolve(null, new EntityCapBakedSettings()).MaxExpectedFps, Is.EqualTo(5000));
            Assert.That(EntityCapArgs.Resolve(null, new EntityCapBakedSettings(), desktop: true).MaxExpectedFps, Is.EqualTo(5000));
            Assert.That(EntityCapArgs.Resolve(null, new EntityCapBakedSettings(), desktop: false).MaxExpectedFps, Is.Zero,
                "0 hands the recorder no config, so it keeps its own default");
        }

        [Test]
        public void MaxFps_BakedValue_WinsOverThePlatformDefault()
        {
            var baked = new EntityCapBakedSettings { MaxExpectedFps = 2000 };

            Assert.That(EntityCapArgs.Resolve(null, baked, desktop: false).MaxExpectedFps, Is.EqualTo(2000));
            Assert.That(EntityCapArgs.Resolve(null, baked, desktop: true).MaxExpectedFps, Is.EqualTo(2000));
        }

        [Test]
        public void MaxFpsFlag_OverridesBakedAndDefault()
        {
            var plan = EntityCapArgs.Resolve(new[] { "-benchMaxFps", "8000" }, new EntityCapBakedSettings { MaxExpectedFps = 2000 });

            Assert.That(plan.IsValid, Is.True, plan.Error);
            Assert.That(plan.MaxExpectedFps, Is.EqualTo(8000));
        }

        [TestCase("fast")]
        [TestCase("29")]
        [TestCase("0")]
        public void MaxFpsFlag_MalformedOrBelow30_IsAnError(string value)
        {
            var plan = EntityCapArgs.Resolve(new[] { "-benchMaxFps", value }, new EntityCapBakedSettings());

            Assert.That(plan.IsValid, Is.False);
            Assert.That(plan.Error, Does.Contain(value));
        }

        [Test]
        public void RecorderFlags_KeepTheirMeaning()
        {
            var plan = EntityCapArgs.Resolve(
                new[] { "-benchWarmup", "4", "-benchSettle", "1.5", "-benchNoQuit" },
                new EntityCapBakedSettings());

            Assert.That(plan.WarmupSeconds, Is.EqualTo(4f));
            Assert.That(plan.SettleSeconds, Is.EqualTo(1.5f));
            Assert.That(plan.AutoQuit, Is.False);
        }
    }
}
