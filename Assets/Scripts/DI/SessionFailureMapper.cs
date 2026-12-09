namespace Scripts.DI
{
    using System;
    using Cuvara.Netcode.Client;
    using Scripts.Session;

    /// <summary>
    /// The networking-aware half of the join-failure path: turns the exceptions Netcode raises into
    /// the line the session overlay shows. It lives here, not in <c>NDC.Scripts.Session</c>, because
    /// that assembly has no references on purpose; <see cref="SessionRecovery"/> takes
    /// <see cref="Describe"/> as a delegate.
    /// </summary>
    /// <remarks>
    /// Only the Shared.GameLogic mismatch (<see cref="NetworkException.IsSglVersionMismatch"/>) is
    /// worded here. Every other failure keeps the exception's own message and keeps Retry, exactly
    /// as before.
    /// </remarks>
    public static class SessionFailureMapper
    {
        /// <summary>What the player reads when the game server refuses this build.</summary>
        public const string UpdateClientMessage = "Your game version is out of date. Please update your client.";

        /// <summary>Prefix of the one error line that names both ids, consistent with the other <c>[DOTSNet]</c> lines.</summary>
        public const string SglMismatchLogPrefix = MainSessionFlow.Tag + " SGL version mismatch: ";

        /// <summary>
        /// The player-facing text for <paramref name="exception"/>, and whether Retry may be offered.
        /// A build mismatch never succeeds on retry (Netcode does not retry it either), so it says
        /// to update and offers no Retry.
        /// </summary>
        public static SessionFailure Describe(Exception exception)
        {
            return FindSglMismatch(exception) != null
                ? new SessionFailure(UpdateClientMessage, canRetry: false)
                : new SessionFailure(exception?.Message, canRetry: true);
        }

        /// <summary>
        /// The Shared.GameLogic mismatch behind <paramref name="exception"/>, or null. Looks through
        /// the inner exceptions because an exhausted reconnect wraps the refusal that ended it
        /// (<c>ReconnectExhaustedException.InnerException</c>).
        /// </summary>
        public static NetworkException FindSglMismatch(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
            {
                if (current is NetworkException network && network.IsSglVersionMismatch)
                {
                    return network;
                }
            }

            return null;
        }

        /// <summary>
        /// Writes the one error line that names both ids when <paramref name="exception"/> is a
        /// mismatch, so a support log says which build met which server. Returns whether it logged.
        /// </summary>
        public static bool LogSglMismatch(Exception exception, Action<string> logError)
        {
            var mismatch = FindSglMismatch(exception);
            if (mismatch == null || logError == null) return false;

            logError(FormatSglMismatch(mismatch));
            return true;
        }

        /// <summary>The line <see cref="LogSglMismatch"/> writes.</summary>
        public static string FormatSglMismatch(NetworkException mismatch)
        {
            if (mismatch == null) throw new ArgumentNullException(nameof(mismatch));
            return $"{SglMismatchLogPrefix}client={IdOrNone(mismatch.ClientSglId)} " +
                   $"server={IdOrNone(mismatch.ServerSglId)}; the player is told to update the client";
        }

        private static string IdOrNone(string id) => string.IsNullOrEmpty(id) ? "(none)" : id;
    }
}
