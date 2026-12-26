namespace Tests.Editor
{
    using System;
    using NUnit.Framework;

    /// <summary>
    /// The decision logic of <see cref="BackendProfileBuildHook"/> and the environment selector it shares
    /// with <see cref="PlayerBuilder"/>. Nothing here bakes, cleans up or touches the AssetDatabase.
    /// </summary>
    public sealed class BackendProfileBuildHookTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t \n")]
        public void Decide_NoEnvironment_DoesNothing(string environment)
        {
            Assert.AreEqual(BackendProfileBuildHook.Action.None, BackendProfileBuildHook.Decide(environment, false));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void Decide_NoEnvironment_DoesNothingEvenWhenAlreadyBaked(string environment)
        {
            Assert.AreEqual(BackendProfileBuildHook.Action.None, BackendProfileBuildHook.Decide(environment, true));
        }

        [TestCase("cloud-test")]
        [TestCase("development")]
        public void Decide_EnvironmentSetAndAlreadyBaked_SkipsSoThereIsNoDoubleBake(string environment)
        {
            Assert.AreEqual(BackendProfileBuildHook.Action.SkipAlreadyBaked,
                BackendProfileBuildHook.Decide(environment, true));
        }

        [TestCase("cloud-test")]
        [TestCase("development")]
        public void Decide_EnvironmentSetAndNotBaked_Bakes(string environment)
        {
            Assert.AreEqual(BackendProfileBuildHook.Action.Bake,
                BackendProfileBuildHook.Decide(environment, false));
        }

        [Test]
        public void ResolveEnvironment_FlagWinsOverEnvironmentVariable()
        {
            string resolved = BackendProfileBaker.ResolveEnvironment(
                name => name == BackendProfileBaker.EnvironmentFlag ? "from-flag" : null,
                name => name == BackendProfileBaker.EnvironmentVariable ? "from-env" : null);

            Assert.AreEqual("from-flag", resolved);
        }

        [Test]
        public void ResolveEnvironment_UsesEnvironmentVariableWhenFlagAbsent()
        {
            string resolved = BackendProfileBaker.ResolveEnvironment(
                name => null,
                name => name == BackendProfileBaker.EnvironmentVariable ? "from-env" : null);

            Assert.AreEqual("from-env", resolved);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void ResolveEnvironment_BlankFlagFallsBackToEnvironmentVariable(string flagValue)
        {
            string resolved = BackendProfileBaker.ResolveEnvironment(
                name => name == BackendProfileBaker.EnvironmentFlag ? flagValue : null,
                name => name == BackendProfileBaker.EnvironmentVariable ? "from-env" : null);

            Assert.AreEqual("from-env", resolved);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void ResolveEnvironment_NeitherSource_ReturnsNull(string envValue)
        {
            string resolved = BackendProfileBaker.ResolveEnvironment(name => null, name => envValue);

            Assert.IsNull(resolved);
        }

        [Test]
        public void ResolveEnvironment_ReadsTheDocumentedNames()
        {
            var requestedArgs = new System.Collections.Generic.List<string>();
            var requestedEnv = new System.Collections.Generic.List<string>();

            BackendProfileBaker.ResolveEnvironment(
                name => { requestedArgs.Add(name); return null; },
                name => { requestedEnv.Add(name); return null; });

            CollectionAssert.AreEqual(new[] { "-backendProfile" }, requestedArgs);
            CollectionAssert.AreEqual(new[] { "BUILD_BACKEND_PROFILE" }, requestedEnv);
        }

        [Test]
        public void ResolveEnvironment_RejectsNullReaders()
        {
            Assert.Throws<ArgumentNullException>(() => BackendProfileBaker.ResolveEnvironment(null, name => null));
            Assert.Throws<ArgumentNullException>(() => BackendProfileBaker.ResolveEnvironment(name => null, null));
        }
    }
}
