namespace Tests.Editor
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor.Build;

    public sealed class SglIdentityBuildCheckTests
    {
        private static readonly string Actual = global::Shared.GameLogic.SglIdentity.Id;
        private static readonly string Version = global::Shared.GameLogic.SglIdentity.Version;
        private static readonly string Other = "sgl1-sha256:" + new string('a', 64);
        private static readonly string Third = "sgl1-sha256:" + new string('b', 64);

        private static Func<string, string> Configs(string baseJson, string overlayJson, string environment = "stack",
            string localJson = null) =>
            name => name == "base" ? baseJson : name == environment ? overlayJson :
                name == environment + ".local" ? localJson : null;

        private static string Metadata(string expected) =>
            "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\",\"backend.expectedSglId\":\"" + expected + "\"}}";

        private const string NoKey = "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\"}}";

        // ── Evaluate (pure) ──────────────────────────────────────────────────────

        [Test]
        public void Evaluate_Match_ReportsMatch()
        {
            var result = SglIdentityBuildCheck.Evaluate(Actual, Actual, Version, "the source");
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));
            StringAssert.Contains(Actual, result.Message);
        }

        [Test]
        public void Evaluate_Mismatch_NamesBothIdsTheSourceTheVersionAndTheFix()
        {
            var result = SglIdentityBuildCheck.Evaluate(Other, Actual, "0.9.0", "backend.expectedSglId in BuildConfig/stack.json");
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Mismatch));
            StringAssert.Contains(Other, result.Message);
            StringAssert.Contains(Actual, result.Message);
            StringAssert.Contains("BuildConfig/stack.json", result.Message);
            StringAssert.Contains("SglIdentity.Version 0.9.0", result.Message);
            StringAssert.Contains("com.rpgmmo.shared-gamelogic", result.Message);
            StringAssert.Contains("Packages/manifest.json AND Packages/packages-lock.json", result.Message);
            StringAssert.Contains("StudioHub", result.Message);
            StringAssert.Contains("backend.expectedSglId", result.Message);
        }

        [TestCase(null)]
        [TestCase("")]
        public void Evaluate_NoExpectedId_Skips(string expected)
        {
            var result = SglIdentityBuildCheck.Evaluate(expected, Actual, Version, "the source");
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Skipped));
        }

        [TestCase("sgl1-sha256:abc")]
        [TestCase("sha256:" + "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
        [TestCase("sgl1-sha256:0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF")]
        [TestCase("sgl1-sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdeg")]
        [TestCase(" sgl1-sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
        [TestCase("sgl1-sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef\n")]
        public void Evaluate_MalformedExpectedId_Throws(string expected)
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                SglIdentityBuildCheck.Evaluate(expected, Actual, Version, "the source"));
            StringAssert.Contains("not a valid SGL id", error.Message);
        }

        // ── Check: profile ───────────────────────────────────────────────────────

        [Test]
        public void Check_ProfileKeyMatches_ReportsMatch()
        {
            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", Metadata(Actual)));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));
        }

        [Test]
        public void Check_ProfileKeyDiffers_Mismatch_NamesTheProfileFile()
        {
            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", Metadata(Other)));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Mismatch));
            StringAssert.Contains(Other, result.Message);
            StringAssert.Contains(Actual, result.Message);
            StringAssert.Contains("BuildConfig/stack.json", result.Message);
        }

        [Test]
        public void Check_KeyInBase_AppliesAndOverlayWins()
        {
            var fromBase = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs(Metadata(Actual), NoKey));
            Assert.That(fromBase.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));

            var overlayWins = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs(Metadata(Other), Metadata(Actual)));
            Assert.That(overlayWins.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));
        }

        [Test]
        public void Check_LocalOverlayKey_WinsOverTheEnvironmentOverlay()
        {
            // <env>.json says Other (would mismatch); the local overlay says the real id.
            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", Metadata(Other), "stack", Metadata(Actual)));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));

            // And the other way round: <env>.json is right, the local overlay overrides it wrongly.
            var mismatch = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", Metadata(Actual), "stack", Metadata(Other)));
            Assert.That(mismatch.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Mismatch));
        }

        [Test]
        public void Check_AbsentLocalOverlay_KeepsTheEnvironmentOverlayBehaviour()
        {
            var requested = new List<string>();
            Func<string, string> read = name =>
            {
                requested.Add(name);
                return Configs("{\"metadata\":{}}", Metadata(Actual))(name);
            };

            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version, read);

            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));
            CollectionAssert.Contains(requested, "stack.local", "the check must look for the local overlay");
        }

        [Test]
        public void Check_KeyAbsent_Skips_WithOneLineNamingTheKey()
        {
            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", NoKey));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Skipped));
            StringAssert.Contains("backend.expectedSglId", result.Message);
            Assert.That(result.Message, Does.Not.Contain("\n"));
        }

        [Test]
        public void Check_EmptyKey_IsAbsent_EvenWhenBaseHasOne()
        {
            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, "stack", Actual, Version,
                Configs(Metadata(Other), Metadata("")));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Skipped));
        }

        [Test]
        public void Check_MalformedProfileKey_Throws_NamingTheKey()
        {
            var error = Assert.Throws<InvalidOperationException>(() => SglIdentityBuildCheck.Check(
                new[] { "Unity.exe" }, "stack", Actual, Version, Configs("{\"metadata\":{}}", Metadata("not-an-id"))));
            StringAssert.Contains("backend.expectedSglId", error.Message);
            StringAssert.Contains("not-an-id", error.Message);
        }

        [Test]
        public void Check_NoEnvironment_Skips_WithOneLine()
        {
            var result = SglIdentityBuildCheck.Check(new[] { "Unity.exe" }, null, Actual, Version, name => null);
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Skipped));
            StringAssert.Contains("skipped", result.Message);
            Assert.That(result.Message, Does.Not.Contain("\n"));
        }

        [Test]
        public void Check_UnknownProfile_Throws()
        {
            var error = Assert.Throws<InvalidOperationException>(() => SglIdentityBuildCheck.Check(
                new[] { "Unity.exe" }, "missing", Actual, Version, Configs("{\"metadata\":{}}", NoKey)));
            StringAssert.Contains("BuildConfig/missing.json", error.Message);
        }

        [TestCase("../stack")]
        [TestCase("a/b")]
        public void Check_EnvironmentIsAName_NeverAPath(string environment)
        {
            Assert.Throws<InvalidOperationException>(() => SglIdentityBuildCheck.Check(
                new[] { "Unity.exe" }, environment, Actual, Version, name => NoKey));
        }

        // ── Check: -expectedSglId override ───────────────────────────────────────

        [Test]
        public void Check_Override_WinsOverTheProfile()
        {
            // Profile says Other (would mismatch); the flag says the real id.
            var args = new[] { "Unity.exe", "-expectedSglId", Actual };
            var result = SglIdentityBuildCheck.Check(args, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", Metadata(Other)));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Match));
        }

        [Test]
        public void Check_Override_Mismatch_NamesTheFlagAsSource()
        {
            // Profile says the real id (would match); the flag says another one.
            var args = new[] { "Unity.exe", "-expectedSglId", Third };
            var result = SglIdentityBuildCheck.Check(args, "stack", Actual, Version,
                Configs("{\"metadata\":{}}", Metadata(Actual)));
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Mismatch));
            StringAssert.Contains(Third, result.Message);
            StringAssert.Contains(Actual, result.Message);
            StringAssert.Contains("-expectedSglId", result.Message);
        }

        [Test]
        public void Check_Override_WorksWithoutAnEnvironment()
        {
            var args = new[] { "Unity.exe", "-expectedSglId", Other };
            var result = SglIdentityBuildCheck.Check(args, null, Actual, Version, name => null);
            Assert.That(result.Outcome, Is.EqualTo(SglIdentityBuildCheck.Outcome.Mismatch));
        }

        [Test]
        public void Check_Override_Malformed_Throws_NamingTheFlag()
        {
            var args = new[] { "Unity.exe", "-expectedSglId", "sgl1-sha256:short" };
            var error = Assert.Throws<InvalidOperationException>(() =>
                SglIdentityBuildCheck.Check(args, "stack", Actual, Version, Configs("{\"metadata\":{}}", NoKey)));
            StringAssert.Contains("-expectedSglId", error.Message);
        }

        // ── Run: what the build sees ─────────────────────────────────────────────

        [Test]
        public void Run_NoProfile_NoFlag_LogsOneSkipLine_AndDoesNotThrow()
        {
            // The Editor test process carries no -expectedSglId; if one is ever added the
            // assertion below would be wrong, so say so instead of failing obscurely.
            Assume.That(PlayerBuilder.ReadArg(Environment.GetCommandLineArgs(), "-expectedSglId"), Is.Null);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, new System.Text.RegularExpressions.Regex(@"^\[SglIdentityBuildCheck\] skipped:[^\n]*$"));
            Assert.DoesNotThrow(() => SglIdentityBuildCheck.Run(null));
        }

        [Test]
        public void Run_UnknownProfile_FailsTheBuild()
        {
            Assume.That(PlayerBuilder.ReadArg(Environment.GetCommandLineArgs(), "-expectedSglId"), Is.Null);
            Assert.Throws<BuildFailedException>(() => SglIdentityBuildCheck.Run("no-such-profile"));
        }

        // ── BackendProfileBaker.ExpectedSglId ────────────────────────────────────

        [Test]
        public void ExpectedSglId_NoKey_IsNull()
        {
            Assert.That(BackendProfileBaker.ExpectedSglId("{\"metadata\":{}}", NoKey), Is.Null);
        }

        [Test]
        public void ExpectedSglId_OverlayWinsOverBase_AndEmptyIsAbsent()
        {
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), Metadata(Actual)), Is.EqualTo(Actual));
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), Metadata("")), Is.Null);
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), NoKey), Is.EqualTo(Other));
        }

        [Test]
        public void ExpectedSglId_LocalOverlayWinsOverOverlayAndBase_AndEmptyIsAbsent()
        {
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), Metadata(Third), Metadata(Actual)), Is.EqualTo(Actual));
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), Metadata(Third), Metadata("")), Is.Null);
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), Metadata(Third), NoKey), Is.EqualTo(Third));
            Assert.That(BackendProfileBaker.ExpectedSglId(Metadata(Other), Metadata(Third), null), Is.EqualTo(Third));
        }

        [Test]
        public void ExpectedSglId_Malformed_Throws_NamingTheKey()
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                BackendProfileBaker.ExpectedSglId("{\"metadata\":{}}", Metadata("sgl1-sha256:XYZ")));
            StringAssert.Contains("backend.expectedSglId", error.Message);
        }

        [Test]
        public void Shipped_BuildConfigProfiles_ComposeAndCarryAValidOrAbsentKey()
        {
            string root = System.IO.Path.Combine(UnityEngine.Application.dataPath, "../BuildConfig");
            string baseJson = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "base.json"));
            foreach (string environment in new List<string> { "cloud-test", "development", "staging", "production" })
            {
                string path = System.IO.Path.Combine(root, environment + ".json");
                if (!System.IO.File.Exists(path)) continue;
                string overlayJson = System.IO.File.ReadAllText(path);
                Assert.DoesNotThrow(() => SglIdentityBuildCheck.Check(
                    new[] { "Unity.exe" }, environment, Actual, Version,
                        name => name == "base" ? baseJson : name == environment ? overlayJson : null),
                    environment);
            }
        }
    }
}
