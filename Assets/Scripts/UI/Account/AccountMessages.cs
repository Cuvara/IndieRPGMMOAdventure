namespace Scripts.UI.Account
{
    using System;

    /// <summary>
    /// The player-facing wording per <see cref="AccountFailure"/>, following
    /// <c>docs/ACCOUNT-RECOVERY.md</c> "Failure modes worth handling in UI".
    /// </summary>
    public static class AccountMessages
    {
        public const string Unknown = "Something went wrong. Try again.";
        public const string InvalidInput = "Check your email and password.";
        public const string EmailInUse = "That email is already in use.";
        public const string UnknownAccount = "No account found for that email.";
        public const string WrongPassword = "Wrong email or password.";
        public const string NoSession = "Sign in before securing your account.";
        public const string Network = "Could not reach the server. Try again.";

        /// <summary>The wording for <paramref name="failure"/>; an unlisted value reads as <see cref="Unknown"/>.</summary>
        public static string For(AccountFailure failure)
        {
            switch (failure)
            {
                case AccountFailure.InvalidInput: return InvalidInput;
                case AccountFailure.EmailInUse: return EmailInUse;
                case AccountFailure.UnknownAccount: return UnknownAccount;
                case AccountFailure.WrongPassword: return WrongPassword;
                case AccountFailure.NoSession: return NoSession;
                case AccountFailure.Network: return Network;
                default: return Unknown;
            }
        }

        /// <summary>
        /// The wording for any exception an <see cref="IAccountService"/> call threw: an
        /// <see cref="AccountException"/> by its failure, anything else as <see cref="Unknown"/>.
        /// Never the exception's message, which is not written for players.
        /// </summary>
        public static string For(Exception exception)
        {
            return exception is AccountException account ? For(account.Failure) : Unknown;
        }
    }
}
