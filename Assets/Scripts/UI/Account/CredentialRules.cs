namespace Scripts.UI.Account
{
    /// <summary>
    /// Client-side email and password checks run before any account request, so a malformed
    /// form never reaches the backend. The bounds are Nakama's: email 10 to 255 characters,
    /// password at least 8.
    /// </summary>
    /// <remarks>
    /// The email is trimmed before every check (<see cref="NormalizeEmail"/>); the password is
    /// checked as typed, never trimmed. The shape check is deliberately simple - one '@', a
    /// non-empty local part, a '.' inside the domain part, no whitespace - because the backend
    /// remains the authority.
    /// </remarks>
    public static class CredentialRules
    {
        public const int MinPasswordLength = 8;
        public const int MaxPasswordLength = 128;
        public const int MinEmailLength = 10;
        public const int MaxEmailLength = 255;

        public const string InvalidEmail = "Enter a valid email address.";
        public const string EmailLength = "Email must be 10 to 255 characters.";
        public const string PasswordTooShort = "Password must be at least 8 characters.";
        public const string PasswordTooLong = "Password must be at most 128 characters.";

        /// <summary>The email as it is checked and sent: trimmed, never null.</summary>
        public static string NormalizeEmail(string email)
        {
            return (email ?? string.Empty).Trim();
        }

        /// <summary>
        /// Null when <paramref name="email"/> and <paramref name="password"/> may be sent,
        /// otherwise the player-facing reason. The reason never contains either value.
        /// </summary>
        public static string Validate(string email, string password)
        {
            var address = NormalizeEmail(email);
            if (!HasEmailShape(address)) return InvalidEmail;
            if (address.Length < MinEmailLength || address.Length > MaxEmailLength) return EmailLength;

            var secret = password ?? string.Empty;
            if (secret.Length < MinPasswordLength) return PasswordTooShort;
            if (secret.Length > MaxPasswordLength) return PasswordTooLong;

            return null;
        }

        private static bool HasEmailShape(string address)
        {
            var at = address.IndexOf('@');
            if (at <= 0 || at != address.LastIndexOf('@')) return false;

            for (var i = 0; i < address.Length; ++i)
            {
                if (char.IsWhiteSpace(address[i])) return false;
            }

            // A '.' with something on both sides, inside the domain part.
            var dot = address.IndexOf('.', at + 1);
            return dot > at + 1 && dot < address.Length - 1;
        }
    }
}
