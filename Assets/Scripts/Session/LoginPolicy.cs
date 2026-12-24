namespace Scripts.Session
{
    /// <summary>
    /// Decides whether MainScene logs in by itself (device authentication, straight on to the
    /// gateway hop) or waits for the player's choice on the login screen.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every automated path that boots MainScene today - testlab S01, a headless batchmode
    /// player, <c>Tools/run-clients.sh</c> and <c>Tools/verify-multiclient.sh</c> - relies on
    /// the automatic device login and asserts on the markers that follow it. None of them can
    /// click a button, so the login screen is only for a player a person launched by hand.
    /// This class is where that line is drawn, so it is tested rather than believed.
    /// </para>
    /// <para>
    /// Pure: no Unity calls. The caller passes <see cref="TestLabBuild"/> and
    /// <c>Application.isBatchMode</c>, which keeps every clause reachable from an EditMode test.
    /// </para>
    /// </remarks>
    public static class LoginPolicy
    {
        /// <summary>
        /// True in a player compiled with <c>CUVARA_TESTLAB</c> (the testlab build), false in
        /// every other build.
        /// </summary>
        public static bool TestLabBuild
        {
            get
            {
#if CUVARA_TESTLAB
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Whether MainScene should log in automatically instead of showing the login screen.
        /// </summary>
        /// <remarks>
        /// The first clause that applies decides:
        /// <list type="number">
        /// <item><description>
        /// <see cref="BackendCommandLine.Settings.AutoLogin"/> has a value
        /// (<c>-cuvara-auto-login</c>, <c>-autoLogin</c> or <c>CUVARA_AUTO_LOGIN</c>): that value,
        /// true or false. An operator who says what they want gets it, and <c>false</c> is how a
        /// harness run or a testlab build is made to show the login screen on purpose.
        /// </description></item>
        /// <item><description>
        /// <paramref name="testLabBuild"/>: true. Testlab S01 boots MainScene and expects the
        /// automatic login markers; a scripted run has nobody to press a button.
        /// </description></item>
        /// <item><description>
        /// <paramref name="isBatchMode"/>: true. A headless <c>-batchmode</c> player has no
        /// screen to show, so waiting for a choice would hang it forever.
        /// </description></item>
        /// <item><description>
        /// <see cref="BackendCommandLine.Settings.DeviceId"/> is non-empty: true. The multi-client
        /// harness (<c>run-clients.sh</c>, <c>verify-multiclient.sh</c>) always passes
        /// <c>-cuvara-device</c> to give each instance its own account and asserts on
        /// <c>[DOTSNet] Auth OK</c> / <c>IN WORLD</c>; it passes no auto-login flag, so the device
        /// id is what identifies it.
        /// </description></item>
        /// <item><description>
        /// Otherwise false: an ordinary player a person launched shows the login screen.
        /// </description></item>
        /// </list>
        /// </remarks>
        /// <param name="settings">The resolved backend settings.</param>
        /// <param name="testLabBuild">Normally <see cref="TestLabBuild"/>.</param>
        /// <param name="isBatchMode">Normally <c>UnityEngine.Application.isBatchMode</c>.</param>
        public static bool ShouldAutoLogin(in BackendCommandLine.Settings settings, bool testLabBuild, bool isBatchMode)
        {
            if (settings.AutoLogin.HasValue) return settings.AutoLogin.Value;
            if (testLabBuild) return true;
            if (isBatchMode) return true;
            if (!string.IsNullOrEmpty(settings.DeviceId)) return true;
            return false;
        }
    }
}
