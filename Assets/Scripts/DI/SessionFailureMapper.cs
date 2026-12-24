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
    /// Only the two build-compatibility refusals are worded here: the Shared.GameLogic mismatch
    /// (<see cref="NetworkException.IsSglVersionMismatch"/>, raised by the gateway or the game server)
    /// and the engine contract mismatch (<see cref="NetworkException.IsEngineContractMismatch"/>,
    /// raised by the gateway). Both mean "update the client". Every other failure keeps the
    /// exception's own message and keeps Retry, exactly as before.
    /// </remarks>
    public static class SessionFailureMapper
    {
        /// <summary>What the player reads when the game server refuses this build.</summary>
        public const string UpdateClientMessage = "Your game version is out of date. Please update your client.";

        /// <summary>Prefix of the one error line that names both ids, consistent with the other <c>[DOTSNet]</c> lines.</summary>
        public const string SglMismatchLogPrefix = MainSessionFlow.Tag + " SGL version mismatch: ";

        /// <summary>Prefix of the one error line that names both engine contracts.</summary>
        public const string EngineContractMismatchLogPrefix = MainSessionFlow.Tag + " Engine contract mismatch: ";

        /// <summary>
        /// The player-facing text for <paramref name="exception"/>, and whether Retry may be offered.
        /// A build mismatch never succeeds on retry (Netcode does not retry it either), so it says
        /// to update and offers no Retry.
        /// </summary>
        public static SessionFailure Describe(Exception exception)
        {
            return FindBuildMismatch(exception) != null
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
        /// The build-compatibility refusal behind <paramref name="exception"/>, or null: a
        /// Shared.GameLogic mismatch or an engine contract mismatch (<see cref="NetworkException.Refusal"/>
        /// is not <see cref="NetworkRefusal.None"/>). Looks through inner exceptions like
        /// <see cref="FindSglMismatch"/>.
        /// </summary>
        public static NetworkException FindBuildMismatch(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
            {
                if (current is NetworkException network && network.Refusal != NetworkRefusal.None)
                {
                    return network;
                }
            }

            return null;
        }

        /// <summary>
        /// Writes the one error line that names client and server builds when
        /// <paramref name="exception"/> is a build-compatibility refusal (Shared.GameLogic id or
        /// engine contract), so a support log says which build met which server. Returns whether it
        /// logged. The name predates the engine contract refusal and is kept for its callers.
        /// </summary>
        public static bool LogSglMismatch(Exception exception, Action<string> logError)
        {
            var mismatch = FindBuildMismatch(exception);
            if (mismatch == null || logError == null) return false;

            logError(FormatMismatch(mismatch));
            return true;
        }

        /// <summary>
        /// The line <see cref="LogSglMismatch"/> writes: the Shared.GameLogic line for an SGL refusal,
        /// the engine contract line for an engine contract refusal.
        /// </summary>
        public static string FormatMismatch(NetworkException mismatch)
        {
            if (mismatch == null) throw new ArgumentNullException(nameof(mismatch));
            return mismatch.Refusal == NetworkRefusal.EngineContractMismatch
                ? FormatEngineContractMismatch(mismatch)
                : FormatSglMismatch(mismatch);
        }

        /// <summary>The Shared.GameLogic line: both ids.</summary>
        public static string FormatSglMismatch(NetworkException mismatch)
        {
            if (mismatch == null) throw new ArgumentNullException(nameof(mismatch));
            return $"{SglMismatchLogPrefix}client={IdOrNone(mismatch.ClientSglId)} " +
                   $"server={IdOrNone(mismatch.ServerSglId)}; the player is told to update the client";
        }

        /// <summary>The engine contract line: both contracts, plus the client's SGL id.</summary>
        public static string FormatEngineContractMismatch(NetworkException mismatch)
        {
            if (mismatch == null) throw new ArgumentNullException(nameof(mismatch));
            return $"{EngineContractMismatchLogPrefix}client={IdOrNone(mismatch.ClientEngineContract)} " +
                   $"server={IdOrNone(mismatch.ServerEngineContract)} " +
                   $"(client SGL id {IdOrNone(mismatch.ClientSglId)}); the player is told to update the client";
        }

        private static string IdOrNone(string id) => string.IsNullOrEmpty(id) ? "(none)" : id;
    }
}
