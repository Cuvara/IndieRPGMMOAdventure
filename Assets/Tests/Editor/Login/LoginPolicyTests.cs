namespace Tests.Editor
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using Scripts.Session;
    using UnityEngine;
    using UnityEngine.TestTools;

    /// <summary>
    /// <see cref="LoginPolicy.ShouldAutoLogin"/> and the <see cref="BackendCommandLine.Settings.AutoLogin"/>
    /// flag it reads: every clause of the ordered rule, and the three ways the flag is given.
    /// </summary>
    public sealed class LoginPolicyTests
    {
        private static BackendCommandLine.Settings Resolve(string[] args = null, Dictionary<string, string> env = null)
        {
            env ??= new Dictionary<string, string>();
            return BackendCommandLine.Resolve(
                args,
                name => env.TryGetValue(name, out var value) ? value : null,
                "gw.default", 8000, "map_01", "http://status.default");
        }

        private static Dictionary<string, string> Env(string name, string value) =>
            new Dictionary<string, string> { [name] = value };

        // ---- BackendCommandLine.Settings.AutoLogin ----

        [Test]
        public void AutoLogin_IsNull_WhenNoFlagOrEnvironmentIsGiven()
        {
            Assert.That(Resolve().AutoLogin, Is.Null);
            Assert.That(Resolve(new[] { "player.exe", "-cuvara-device", "d1" }).AutoLogin, Is.Null);
        }

        [Test]
        public void AutoLogin_ReadsTheFlagValue_TrueAndFalse()
        {
            Assert.That(Resolve(new[] { "x", "-cuvara-auto-login", "1" }).AutoLogin, Is.True);
            Assert.That(Resolve(new[] { "x", "-cuvara-auto-login", "on" }).AutoLogin, Is.True);
            Assert.That(Resolve(new[] { "x", "-cuvara-auto-login", "0" }).AutoLogin, Is.False);
            Assert.That(Resolve(new[] { "x", "-cuvara-auto-login", "false" }).AutoLogin, Is.False);
        }

        [Test]
        public void AutoLogin_BareSwitch_IsTrue()
        {
            Assert.That(Resolve(new[] { "x", "-autoLogin" }).AutoLogin, Is.True);
            Assert.That(Resolve(new[] { "x", "-autoLogin", "-cuvara-device", "d1" }).AutoLogin, Is.True);
        }

        [Test]
        public void AutoLogin_ReadsTheEnvironment_ThroughTheResolveOverload()
        {
            Assert.That(Resolve(null, Env("CUVARA_AUTO_LOGIN", "true")).AutoLogin, Is.True);
            Assert.That(Resolve(null, Env("CUVARA_AUTO_LOGIN", "0")).AutoLogin, Is.False);
        }

        [Test]
        public void AutoLogin_CommandLineBeatsEnvironment()
        {
            Assert.That(Resolve(new[] { "x", "-cuvara-auto-login", "0" }, Env("CUVARA_AUTO_LOGIN", "1")).AutoLogin,
                Is.False);
            Assert.That(Resolve(new[] { "x", "-autoLogin" }, Env("CUVARA_AUTO_LOGIN", "0")).AutoLogin, Is.True,
                "the bare switch is on the command line, so it beats an inherited environment value");
        }

        [Test]
        public void AutoLogin_ExplicitFlagValueBeatsTheBareSwitch()
        {
            Assert.That(Resolve(new[] { "x", "-autoLogin", "-cuvara-auto-login", "0" }).AutoLogin, Is.False);
        }

        [Test]
        public void AutoLogin_UnknownValue_WarnsAndIsNull()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not a boolean"));

            Assert.That(Resolve(new[] { "x", "-cuvara-auto-login", "maybe" }).AutoLogin, Is.Null,
                "an unrecognised value must not be guessed into true or false");
        }

        [Test]
        public void AutoLogin_LeavesTheExistingDefaultsUnchanged()
        {
            var plain = Resolve();
            var withFlag = Resolve(new[] { "x", "-autoLogin" });

            foreach (var field in typeof(BackendCommandLine.Settings).GetFields())
            {
                if (field.Name == nameof(BackendCommandLine.Settings.AutoLogin)) continue;
                Assert.That(field.GetValue(withFlag), Is.EqualTo(field.GetValue(plain)), field.Name);
            }
        }

        // ---- LoginPolicy.ShouldAutoLogin, clause by clause ----

        [Test]
        public void Policy_PlainPlayer_ShowsTheLoginScreen()
        {
            Assert.That(LoginPolicy.ShouldAutoLogin(Resolve(), testLabBuild: false, isBatchMode: false), Is.False);
        }

        [Test]
        public void Policy_ExplicitTrue_AutoLogsIn()
        {
            var settings = Resolve(new[] { "x", "-cuvara-auto-login", "1" });
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.True);
        }

        [Test]
        public void Policy_BareSwitch_AutoLogsIn()
        {
            var settings = Resolve(new[] { "x", "-autoLogin" });
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.True);
        }

        [Test]
        public void Policy_EnvironmentTrue_AutoLogsIn()
        {
            var settings = Resolve(null, Env("CUVARA_AUTO_LOGIN", "yes"));
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.True);
        }

        [Test]
        public void Policy_ExplicitFalse_OverridesEveryOtherClause()
        {
            var settings = Resolve(new[] { "x", "-cuvara-auto-login", "0", "-cuvara-device", "mc-1" });
            Assert.That(settings.DeviceId, Is.EqualTo("mc-1"));

            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.False,
                "explicit false beats a device id");
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: true, isBatchMode: true), Is.False,
                "explicit false beats a testlab build and batchmode");
        }

        [Test]
        public void Policy_EnvironmentFalse_OverridesADeviceId()
        {
            var settings = Resolve(new[] { "x", "-cuvara-device", "mc-1" }, Env("CUVARA_AUTO_LOGIN", "off"));
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.False);
        }

        [Test]
        public void Policy_TestLabBuild_AutoLogsIn()
        {
            Assert.That(LoginPolicy.ShouldAutoLogin(Resolve(), testLabBuild: true, isBatchMode: false), Is.True);
        }

        [Test]
        public void Policy_BatchMode_AutoLogsIn()
        {
            Assert.That(LoginPolicy.ShouldAutoLogin(Resolve(), testLabBuild: false, isBatchMode: true), Is.True);
        }

        [Test]
        public void Policy_DeviceIdFromTheHarness_AutoLogsIn()
        {
            var settings = Resolve(new[] { "x", "-cuvara-device", "mc-run-1" });
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.True);
        }

        [Test]
        public void Policy_DeviceIdFromTheEnvironment_AutoLogsIn()
        {
            var settings = Resolve(null, Env("CUVARA_DEVICE_ID", "mc-run-1"));
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.True);
        }

        [Test]
        public void Policy_InstanceLabelAlone_DoesNotAutoLogIn()
        {
            // The rule names DeviceId only; an instance label without a device id is a person's
            // second window, not the harness.
            var settings = Resolve(new[] { "x", "-cuvara-instance", "2" });
            Assert.That(LoginPolicy.ShouldAutoLogin(settings, testLabBuild: false, isBatchMode: false), Is.False);
        }

        [Test]
        public void Policy_TestLabBuild_MatchesTheCompileDefine()
        {
#if CUVARA_TESTLAB
            Assert.That(LoginPolicy.TestLabBuild, Is.True);
#else
            Assert.That(LoginPolicy.TestLabBuild, Is.False);
#endif
        }
    }
}
