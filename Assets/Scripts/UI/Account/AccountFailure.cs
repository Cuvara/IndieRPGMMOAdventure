namespace Scripts.UI.Account
{
    /// <summary>
    /// Why an <see cref="IAccountService"/> call failed, in terms the account screens can word
    /// for the player (<see cref="AccountMessages"/>). The DI adapter maps backend errors into it.
    /// </summary>
    public enum AccountFailure
    {
        /// <summary>Anything not listed below.</summary>
        Unknown = 0,

        /// <summary>The backend rejected the email or password shape.</summary>
        InvalidInput,

        /// <summary>The email is already linked to another account (link only).</summary>
        EmailInUse,

        /// <summary>No account owns that email (recovery only; never creates one).</summary>
        UnknownAccount,

        /// <summary>The email exists but the password does not match.</summary>
        WrongPassword,

        /// <summary>No authenticated session to link to.</summary>
        NoSession,

        /// <summary>The backend could not be reached.</summary>
        Network,
    }
}
