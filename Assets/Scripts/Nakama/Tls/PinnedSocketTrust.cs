namespace Scripts.Nakama.Tls
{
    using System.Net.Security;
    using System.Security.Cryptography;
    using System.Security.Cryptography.X509Certificates;

    /// <summary>The leaf-certificate trust decision shared by pinned social connections.</summary>
    public static class PinnedSocketTrust
    {
        /// <summary>
        /// Accepts only a byte-for-byte match of the pinned leaf, regardless of platform
        /// policy errors. A trusted chain never substitutes for the configured pin.
        /// </summary>
        /// <param name="pinnedDer">DER bytes of the only allowed leaf certificate.</param>
        /// <param name="presented">The leaf presented by the WebSocket TLS handshake.</param>
        /// <param name="policyErrors">
        /// Intentionally ignored: an exact leaf pin replaces chain, name and expiry checks,
        /// just as <see cref="PinnedCertificateHandler"/> does for HTTP.
        /// </param>
        public static bool Accepts(byte[] pinnedDer, X509Certificate presented, SslPolicyErrors policyErrors)
        {
            if (pinnedDer == null || pinnedDer.Length == 0 || presented == null)
                return false;

            try
            {
                return PinnedCertificateHandler.Matches(pinnedDer, presented.GetRawCertData());
            }
            catch (CryptographicException)
            {
                // An absent or unusable native certificate handle cannot prove the pin.
                return false;
            }
        }
    }
}
