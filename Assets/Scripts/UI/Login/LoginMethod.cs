namespace Scripts.UI.Login
{
    /// <summary>How the player chose to sign in on the login screen.</summary>
    public enum LoginMethod
    {
        /// <summary>Device authentication: a guest account bound to this device.</summary>
        Guest,

        /// <summary>Email and password sign-in to an existing account (never creates one).</summary>
        Email,
    }
}
