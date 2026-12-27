namespace Tests.Editor.UI.Social.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using NUnit.Framework;
    using Scripts.DI.Matchmaking;

    /// <summary>
    /// <see cref="ConfiguredMatchmakingContentCatalog"/>: the flag wins over the variable, ids are
    /// trimmed, de-duplicated and checked against <c>^[A-Za-z0-9_.-]{1,64}$</c>, one warning reports
    /// the dropped ones, and nothing configured gives an empty list.
    /// </summary>
    public sealed class ConfiguredMatchmakingContentCatalogTests
    {
        private List<string> warnings;

        [SetUp]
        public void SetUp()
        {
            this.warnings = new List<string>();
        }

        private ConfiguredMatchmakingContentCatalog Catalog(string[] args, string env) =>
            new ConfiguredMatchmakingContentCatalog(
                () => args,
                name => name == ConfiguredMatchmakingContentCatalog.EnvironmentVariable ? env : null,
                this.warnings.Add);

        private static string[] Flag(string value) =>
            new[] { "game.exe", ConfiguredMatchmakingContentCatalog.Flag, value };

        [Test]
        public void NothingConfigured_GivesAnEmptyList_AndNoWarning()
        {
            var catalog = this.Catalog(new[] { "game.exe" }, null);

            Assert.That(catalog.ContentIds, Is.Empty);
            Assert.That(this.warnings, Is.Empty);
        }

        [TestCase("-cuvara-auto-login 0 -cuvara-matchmaking-content dungeon_01,arena_duel")]
        [TestCase("-cuvara-matchmaking-content \"dungeon_01,arena_duel\"")]
        [TestCase("-cuvara-matchmaking-content 'dungeon_01,arena_duel'")]
        public void AndroidUnityIntentExtra_SuppliesTheCatalogFlag(string extra)
        {
            var catalog = new ConfiguredMatchmakingContentCatalog(
                () => ConfiguredMatchmakingContentCatalog.ReadLaunchArguments(() => new[] { "player" }, () => extra),
                _ => "from_env", this.warnings.Add);

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "dungeon_01", "arena_duel" }));
            Assert.That(this.warnings, Is.Empty);
        }

        [Test]
        public void AndroidIntent_StillWorksWhenProcessArgumentsAreUnavailable()
        {
            var args = ConfiguredMatchmakingContentCatalog.ReadLaunchArguments(
                () => throw new InvalidOperationException(), () => "-cuvara-matchmaking-content arena_duel");

            Assert.That(this.Catalog(args, null).ContentIds, Is.EqualTo(new[] { "arena_duel" }));
        }

        [Test]
        public void AndroidIntentFailure_KeepsProcessArguments()
        {
            var args = ConfiguredMatchmakingContentCatalog.ReadLaunchArguments(
                () => Flag("from_process"), () => throw new InvalidOperationException());

            Assert.That(this.Catalog(args, null).ContentIds, Is.EqualTo(new[] { "from_process" }));
        }

        [Test]
        public void ProcessFlag_WinsOverAndroidIntentFlag()
        {
            var args = ConfiguredMatchmakingContentCatalog.ReadLaunchArguments(
                () => Flag("from_process"), () => "-cuvara-matchmaking-content from_intent");

            Assert.That(this.Catalog(args, null).ContentIds, Is.EqualTo(new[] { "from_process" }));
        }

        [Test]
        public void TheFlag_IsSplitOnCommas_InOrder()
        {
            var catalog = this.Catalog(Flag("dungeon_01,arena.duel,raid-2"), null);

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "dungeon_01", "arena.duel", "raid-2" }));
        }

        [Test]
        public void TheVariable_IsUsed_WhenNoFlagIsGiven()
        {
            var catalog = this.Catalog(new[] { "game.exe" }, "dungeon_01,dungeon_02");

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "dungeon_01", "dungeon_02" }));
        }

        [Test]
        public void TheFlag_WinsOverTheVariable()
        {
            var catalog = this.Catalog(Flag("from_flag"), "from_env");

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "from_flag" }));
        }

        [Test]
        public void AnEmptyFlagValue_FallsBackToTheVariable()
        {
            var catalog = this.Catalog(Flag(string.Empty), "from_env");

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "from_env" }));
        }

        [Test]
        public void TheFlagAsTheLastArgument_WithNoValue_FallsBackToTheVariable()
        {
            var catalog = this.Catalog(
                new[] { "game.exe", ConfiguredMatchmakingContentCatalog.Flag }, "from_env");

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "from_env" }));
        }

        [Test]
        public void Ids_AreTrimmed_AndEmptyEntriesDropped_WithoutAWarning()
        {
            var catalog = this.Catalog(Flag(" a , ,b,, c ,"), null);

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(this.warnings, Is.Empty);
        }

        [Test]
        public void Duplicates_AreRemoved_KeepingTheFirst_CaseSensitively()
        {
            var catalog = this.Catalog(Flag("a,b,a, a ,B"), null);

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "a", "b", "B" }));
            Assert.That(this.warnings, Is.Empty);
        }

        [Test]
        public void InvalidIds_AreDropped_WithOneWarning_ThatDoesNotEchoThem()
        {
            var catalog = this.Catalog(Flag("good,bad id,also/bad,ok_2,<script>"), null);

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { "good", "ok_2" }));
            Assert.That(this.warnings.Count, Is.EqualTo(1));
            Assert.That(this.warnings[0], Does.Contain("3"));
            Assert.That(this.warnings[0], Does.Not.Contain("script"));
            Assert.That(this.warnings[0], Does.Not.Contain("bad id"));
        }

        [Test]
        public void AnIdOf64Characters_IsKept_AndOneOf65IsDropped()
        {
            var ok = new string('a', 64);
            var tooLong = new string('b', 65);

            var catalog = this.Catalog(Flag(ok + "," + tooLong), null);

            Assert.That(catalog.ContentIds, Is.EqualTo(new[] { ok }));
            Assert.That(this.warnings.Count, Is.EqualTo(1));
        }

        [TestCase("a", true)]
        [TestCase("A-z_0.9", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("a b", false)]
        [TestCase("a\n", false)]
        [TestCase("é", false)]
        [TestCase("a/b", false)]
        public void IsValidId_FollowsThePattern(string id, bool expected)
        {
            Assert.That(ConfiguredMatchmakingContentCatalog.IsValidId(id), Is.EqualTo(expected));
        }

        [Test]
        public void ContentIds_IsStable_AndNeverNull()
        {
            var catalog = this.Catalog(null, null);

            Assert.That(catalog.ContentIds, Is.Not.Null);
            Assert.That(catalog.ContentIds, Is.Empty);
            Assert.That(catalog.ContentIds, Is.SameAs(catalog.ContentIds));
        }

        [Test]
        public void ThrowingSources_AreTreatedAsNothingConfigured()
        {
            var catalog = new ConfiguredMatchmakingContentCatalog(
                () => throw new InvalidOperationException(),
                _ => throw new InvalidOperationException(),
                this.warnings.Add);

            Assert.That(catalog.ContentIds, Is.Empty);
        }

        [Test]
        public void NullSources_AreTreatedAsNothingConfigured()
        {
            var catalog = new ConfiguredMatchmakingContentCatalog(null, null, null);

            Assert.That(catalog.ContentIds.Count(), Is.EqualTo(0));
        }
    }
}
