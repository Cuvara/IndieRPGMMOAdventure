namespace Scripts.UI.Account
{
    using System;

    /// <summary>
    /// An <see cref="IAccountService"/> failure the player can act on, classified by
    /// <see cref="Failure"/>.
    /// </summary>
    /// <remarks>
    /// The message never contains the email or the password: it may reach a log through an
    /// unobserved-exception reporter. Without a message it is the failure's name.
    /// </remarks>
    public sealed class AccountException : Exception
    {
        public AccountException(AccountFailure failure, string message = null, Exception innerException = null)
            : base(string.IsNullOrEmpty(message) ? "Account request failed: " + failure : message, innerException)
        {
            this.Failure = failure;
        }

        /// <summary>Why the call failed.</summary>
        public AccountFailure Failure { get; }
    }
}
