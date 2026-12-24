namespace Scripts.UI.Login
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The authentication seam the login screen calls. The session layer implements it over
    /// Nakama; the screen never sees a Nakama type, so tests drive it with a fake.
    /// </summary>
    /// <remarks>
    /// Both calls return the authenticated user id, throw on failure and honour
    /// <paramref name="cancellationToken"/> (an <see cref="System.OperationCanceledException"/>
    /// when the screen closes mid-request).
    /// </remarks>
    public interface ILoginService
    {
        /// <summary>Device authentication: signs in, or creates, the guest account bound to this device.</summary>
        Task<string> AuthenticateGuestAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Email and password sign-in to an existing account only (<c>create = false</c>):
        /// an unknown email is a failure, never a new account.
        /// </summary>
        Task<string> AuthenticateEmailAsync(string email, string password, CancellationToken cancellationToken);
    }
}
