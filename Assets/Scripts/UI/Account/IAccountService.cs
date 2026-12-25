namespace Scripts.UI.Account
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The account seam the "Secure your account" popup and the login screen's recovery form
    /// call. The DI layer implements it over Nakama; the screens never see a Nakama type, so
    /// tests drive them with a fake.
    /// </summary>
    /// <remarks>
    /// <para>Every call honours <c>cancellationToken</c> (an
    /// <see cref="System.OperationCanceledException"/> when the screen closes mid-request).</para>
    /// <para>A failure the player can act on is an <see cref="AccountException"/> carrying an
    /// <see cref="AccountFailure"/>; the screens turn it into wording with
    /// <see cref="AccountMessages"/>. Any other exception reads as
    /// <see cref="AccountFailure.Unknown"/>.</para>
    /// <para>No implementation may log the email or the password it receives.</para>
    /// </remarks>
    public interface IAccountService
    {
        /// <summary>True while an authenticated session exists to link an email to.</summary>
        bool HasSession { get; }

        /// <summary>
        /// The email linked to the current account, or null when the account is device-only
        /// (not recoverable on another device).
        /// </summary>
        Task<string> GetRecoveryEmailAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Links <paramref name="email"/> and <paramref name="password"/> to the current account
        /// so it can be recovered on another device. An email already on another account is
        /// <see cref="AccountFailure.EmailInUse"/>; the accounts are never merged.
        /// </summary>
        Task LinkEmailAsync(string email, string password, CancellationToken cancellationToken);

        /// <summary>
        /// Signs in to the existing account that owns <paramref name="email"/> and returns its
        /// user id. Never creates an account: an unknown email is
        /// <see cref="AccountFailure.UnknownAccount"/>.
        /// </summary>
        Task<string> RecoverWithEmailAsync(string email, string password, CancellationToken cancellationToken);
    }
}
