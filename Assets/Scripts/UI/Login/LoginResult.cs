namespace Scripts.UI.Login
{
    using System;

    /// <summary>The login screen's answer: which method succeeded and the authenticated user id.</summary>
    public sealed class LoginResult
    {
        public LoginResult(LoginMethod method, string userId)
        {
            this.Method = method;
            this.UserId = userId ?? throw new ArgumentNullException(nameof(userId));
        }

        /// <summary>The method that authenticated the player.</summary>
        public LoginMethod Method { get; }

        /// <summary>The user id the authentication returned.</summary>
        public string UserId { get; }
    }
}
