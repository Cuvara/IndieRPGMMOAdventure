namespace Scripts.DI
{
    using System;
    using System.IO;
    using Cuvara.Netcode.Transport;
    using Scripts.Session;
    using UnityEngine;

    /// <summary>
    /// Says out loud, at startup, what each of the three hops is actually protected by.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The client talks to three things and each hop is protected differently — Nakama by
    /// the URL scheme, the gateway by TLS it terminates itself (ADR-23), the game server by
    /// message-layer sealing (ADR-22) over KCP/UDP, the only gameplay transport, optionally
    /// with a KCP datagram key (<c>-cuvara-transport-key</c>). They are configured independently, so "the
    /// connection is encrypted" is a sentence that is true of one hop and believed about
    /// all three.
    /// </para>
    /// <para>
    /// A plaintext hop to <c>127.0.0.1</c> is the normal dev case and says nothing. A
    /// plaintext hop to a <b>remote</b> host is a build shipping credentials in the clear,
    /// and that is worth a line in the log that is hard to miss — the Nakama hop carries
    /// the session token, which is reusable for hours.
    /// </para>
    /// <para>
    /// Lives in the DI assembly rather than next to <see cref="BackendCommandLine"/>
    /// because <c>NDC.Scripts.Session</c> references no assemblies at all — a
    /// <c>using Cuvara.Netcode.Transport</c> there compiles in a hand-written csproj and
    /// fails in Unity, which is a slow way to learn where an asmdef boundary is.
    /// </para>
    /// </remarks>
    public static class TransportSecurityReport
    {
        /// <summary>Logs one line per hop, escalating to an error for plaintext to a remote host.</summary>
        public static void Warn(BackendCommandLine.Settings backend)
        {
            var nakamaPin = PinSource(backend.NakamaTlsCertPath, backend.NakamaTlsPinPem);
            var gatewayPin = PinSource(backend.GatewayTlsCertPath, backend.GatewayTlsPinPem);
            if (backend.NakamaPinWithoutHttps)
            {
                var certificate = nakamaPin == CertificatePinSource.File
                    ? backend.NakamaTlsCertPath : "the baked certificate";
                Debug.LogError(
                    $"[transport-security] Nakama: a certificate was pinned ({certificate}) but " +
                    "-cuvara-nakama-scheme is http, so this hop is PLAINTEXT and the pin does nothing. " +
                    "Add -cuvara-nakama-scheme https, or drop the certificate.");
            }

            ReportHop(
                "Nakama (auth, meta)",
                backend.NakamaHost,
                secure: IsHttps(backend.NakamaScheme),
                secureDetail: nakamaPin == CertificatePinSource.None
                    ? "https, platform trust store — a self-signed Nakama will be REFUSED"
                    : "https, pinned to " + (nakamaPin == CertificatePinSource.File
                        ? backend.NakamaTlsCertPath : "the baked certificate"),
                plainDetail: "http — the session token crosses this hop in the clear",
                howToFix: "-cuvara-nakama-scheme https");

            ReportHop(
                "gateway",
                backend.GatewayHost,
                secure: backend.GatewayTls,
                secureDetail: gatewayPin == CertificatePinSource.None
                    ? "TLS, platform trust store"
                    : "TLS, pinned to " + (gatewayPin == CertificatePinSource.File
                        ? backend.GatewayTlsCertPath : "the baked certificate"),
                plainDetail: "plaintext — the join token crosses this hop in the clear",
                howToFix: "-cuvara-gateway-tls 1");

            ReportGameplayHop(backend);
        }

        /// <summary>
        /// Reports what the client will <b>request</b> for the gameplay hop, and says that the
        /// outcome is not this line's to report.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Whether the session ends up sealed is decided at the join, by what the server
        /// answers — <c>GAMESERVER_SEALED</c> is the server's setting and there is no
        /// negotiation. So this deliberately reports the <i>request</i> and nothing more.
        /// Until 0.36.1 it reported nothing at all, which was honest but unhelpful once the
        /// client could ask: the request is a real, knowable fact at startup and it is the
        /// one the operator just typed.
        /// </para>
        /// <para>
        /// The line that says the session <i>is</i> sealed comes from the netcode client after
        /// the handshake, and it carries the caveat this one cannot: the server's binding is
        /// not verified, so the session is confidential against a passive eavesdropper and
        /// offers nothing against an active one until ADR-22's pinned identity key lands.
        /// </para>
        /// <para>
        /// Two mismatches are worth naming here rather than leaving to a symptom:
        /// </para>
        /// <list type="bullet">
        /// <item><description>
        /// <b>Sealing asked for over JSON</b> cannot ever work — the sealed handshake messages
        /// are absent from the JSON message set — and the server refuses it at the join with
        /// <c>encoding_cannot_seal</c>, which reaches the client as nothing more informative
        /// than a closed connection. That is an error, not a warning.
        /// </description></item>
        /// <item><description>
        /// <b>Sealing asked for against a server that is not sealing</b> stalls the join until
        /// the handshake timeout. The netcode client names that cause itself when it fires;
        /// this line exists so the request is on the record <i>before</i> the stall, not only
        /// after it.
        /// </description></item>
        /// </list>
        /// </remarks>
        private static void ReportGameplayHop(BackendCommandLine.Settings backend)
        {
            ReportGameplayTransport(backend);

            var encoding = backend.EncodingIsProtobuf ? "protobuf" : "JSON";

            if (backend.SealedOverJsonIsImpossible)
            {
                Debug.LogError(
                    "[transport-security] game server: sealing was REQUESTED over JSON, which cannot " +
                    "work — the sealed handshake messages do not exist in the JSON message set, and a " +
                    "server running GAMESERVER_SEALED=require refuses a JSON client at the join " +
                    "(encoding_cannot_seal), which arrives here as a bare closed connection. " +
                    "Add -cuvara-encoding proto, or drop -cuvara-sealed.");
                return;
            }

            if (backend.Sealed)
            {
                Debug.Log(
                    "[transport-security] game server (address assigned at join): will REQUEST a sealed " +
                    $"session (ADR-22) over {encoding}. Whether it is sealed is decided at the join by " +
                    "the server's GAMESERVER_SEALED; there is no negotiation and no cleartext fallback, " +
                    "so against a server with sealing off the join will time out rather than downgrade.");
                return;
            }

            // Deliberately says what this client will REQUEST, and no more. As of
            // 2026-09-11 dev and staging run GAMESERVER_SEALED=require, so "not requesting"
            // no longer means "will not be sealed": the server refuses the first join by
            // name and the client reconnects WITH sealing (netcode v0.36.2). Claiming the
            // hop is in the clear here would therefore be wrong on exactly the environments
            // that matter -- which is what the previous wording did, one deploy after it
            // was written.
            Debug.Log(
                "[transport-security] game server (address assigned at join): will NOT request sealing " +
                $"up front — gameplay frames would cross this hop in the clear, over {encoding}. " +
                "A server running GAMESERVER_SEALED=require (dev and staging do) refuses that join " +
                "with no_sealed_session and this client then reconnects WITH sealing, so watch for " +
                "'sealed session established' below. Pass -cuvara-sealed 1 to seal the first join " +
                "instead of the second.");
        }

        /// <summary>
        /// Says which transport the gameplay hop uses — KCP over UDP, the only one there is —
        /// and whether its datagrams are keyed. Never prints the key.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Realtime gameplay moved to KCP/UDP only (netcode 0.47.0): there is no TCP gameplay
        /// transport and no fallback, so a game-server port that is not open for <b>UDP</b>
        /// shows up as a "KCP/UDP connect timeout" at the join. This line puts the transport on
        /// the record before that can happen.
        /// </para>
        /// <para>
        /// The key (<c>-cuvara-transport-key</c>, the server's <c>TRANSPORT_KEY</c>) is
        /// kcp-go-compatible AES-CFB: confidentiality against a passive observer, not
        /// authentication — that is the sealed session. A key that is not 64 hex characters is
        /// still accepted (it is stretched with HKDF, as the server does), but the contract is
        /// 32 bytes of hex, so it is flagged.
        /// </para>
        /// </remarks>
        private static void ReportGameplayTransport(BackendCommandLine.Settings backend)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                Debug.LogError(
                    "[transport-security] game server: realtime gameplay is KCP/UDP only and a WebGL " +
                    "player has no UDP sockets — this build cannot join a game server (no fallback).");
                return;
            }

            if (!backend.HasTransportKey)
            {
                Debug.Log(
                    "[transport-security] game server (address assigned at join): gameplay hop = KCP/UDP, " +
                    "transport key NOT set — datagrams are not AES-encrypted (fine in dev; set " +
                    "-cuvara-transport-key to the server's TRANSPORT_KEY otherwise). The game-server " +
                    "port must be open for UDP.");
                return;
            }

            if (!IsHex64(backend.TransportKey.Trim()))
            {
                Debug.LogWarning(
                    "[transport-security] game server: -cuvara-transport-key is set but is not 64 hex " +
                    "characters (32 bytes); it will be stretched with HKDF exactly as the server would, " +
                    "so it only works if the server's TRANSPORT_KEY is the same string.");
            }

            Debug.Log(
                "[transport-security] game server (address assigned at join): gameplay hop = KCP/UDP, " +
                "transport key set — datagrams are AES-encrypted (kcp-go compatible). A key that differs " +
                "from the server's TRANSPORT_KEY makes the join fail as a KCP/UDP connect timeout.");
        }

        private static bool IsHex64(string value)
        {
            if (value == null || value.Length != 64)
            {
                return false;
            }

            foreach (var c in value)
            {
                var hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Identifies a pin without reading a file or exposing its PEM in diagnostics.</summary>
        internal enum CertificatePinSource { None, File, Baked }

        /// <summary>An explicit path takes precedence over a baked PEM; empty inputs pin nothing.</summary>
        internal static CertificatePinSource PinSource(string path, string inlinePem)
        {
            if (!string.IsNullOrEmpty(path)) return CertificatePinSource.File;
            return string.IsNullOrEmpty(inlinePem) ? CertificatePinSource.None : CertificatePinSource.Baked;
        }

        /// <summary>
        /// Loads the pinned certificate from an explicit path or baked PEM, or returns null
        /// to leave the platform trust store deciding.
        /// </summary>
        /// <remarks>
        /// An explicit path wins over a baked PEM. A path that cannot be read or a baked PEM
        /// that cannot be decoded is an <b>error</b> and returns null,
        /// which means platform validation. That is the safe direction — it fails closed
        /// against a self-signed gateway rather than open — but it is not what the operator
        /// asked for, so it must not pass quietly.
        /// </remarks>
        public static byte[] LoadPinOrNull(BackendCommandLine.Settings backend)
        {
            var path = backend.GatewayTlsCertPath;
            var source = PinSource(path, backend.GatewayTlsPinPem);
            if (source == CertificatePinSource.None)
            {
                return null;
            }

            if (!backend.GatewayTls)
            {
                var certificate = source == CertificatePinSource.File ? path : "the baked certificate";
                Debug.LogWarning(
                    $"[transport-security] a gateway certificate was pinned ({certificate}) but -cuvara-gateway-tls " +
                    "is off, so the connection is PLAINTEXT and the pin is ignored.");
                return null;
            }

            if (source == CertificatePinSource.Baked)
                return LoadBakedPinOrNull("gateway", backend.GatewayTlsPinPem);

            try
            {
                return TlsOptions.FromPem(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    $"[transport-security] could not load the pinned gateway certificate from '{path}': " +
                    $"{ex.GetType().Name}: {ex.Message}. Falling back to the platform trust store, which " +
                    "will REFUSE a self-signed gateway — the refusal you see next is this, not the gateway.");
                return null;
            }
        }


        /// <summary>
        /// Loads the certificate from an explicit path or baked PEM to pin on the <b>Nakama</b>
        /// hop, or returns null to leave Unity's own validation deciding.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Same shape as <see cref="LoadPinOrNull"/> for the gateway, and separate from it for
        /// the same reason the flags are separate: two hops, two certificates, and one being
        /// pinned says nothing about the other.
        /// </para>
        /// <para>
        /// An explicit path wins over a baked PEM. A path that cannot be read or a baked PEM
        /// that cannot be decoded is an <b>error</b> and returns null, which means platform
        /// validation. That fails closed against a self-signed Nakama rather than open — but it
        /// is not what the operator asked for, so it must not pass quietly. The refusal that
        /// follows will be Unity's <c>Curl error 60</c>, which names the certificate and not the
        /// pin that was never loaded; this line is what connects the two.
        /// </para>
        /// </remarks>
        public static byte[] LoadNakamaPinOrNull(BackendCommandLine.Settings backend)
        {
            var path = backend.NakamaTlsCertPath;
            var source = PinSource(path, backend.NakamaTlsPinPem);
            if (source == CertificatePinSource.None)
            {
                return null;
            }

            if (!IsHttps(backend.NakamaScheme))
            {
                // Already reported as an error by Warn; no second shout, just no pin.
                return null;
            }

            if (source == CertificatePinSource.Baked)
                return LoadBakedPinOrNull("Nakama", backend.NakamaTlsPinPem);

            try
            {
                return TlsOptions.FromPem(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    $"[transport-security] could not load the pinned Nakama certificate from '{path}': " +
                    $"{ex.GetType().Name}: {ex.Message}. Falling back to the platform trust store, which " +
                    "will REFUSE a self-signed Nakama — the Curl error 60 you see next is this, not Nakama.");
                return null;
            }
        }

        private static byte[] LoadBakedPinOrNull(string hop, string pem)
        {
            try
            {
                return TlsOptions.FromPem(pem);
            }
            catch (Exception ex)
            {
                // Exception messages from a PEM parser may echo input. Log only the type.
                Debug.LogError(
                    $"[transport-security] could not load the baked certificate for {hop}: " +
                    $"{ex.GetType().Name}. Falling back to the platform trust store, which " +
                    $"will REFUSE a self-signed {hop}.");
                return null;
            }
        }

        private static void ReportHop(string hop, string host, bool secure,
            string secureDetail, string plainDetail, string howToFix)
        {
            if (secure)
            {
                Debug.Log($"[transport-security] {hop} → {host}: {secureDetail}");
                return;
            }

            if (IsLoopback(host))
            {
                Debug.Log($"[transport-security] {hop} → {host}: plaintext (loopback, expected in dev)");
                return;
            }

            Debug.LogError(
                $"[transport-security] {hop} → {host}: {plainDetail}. " +
                $"This is a REMOTE host, so anyone on the path can read it. Turn it on with {howToFix}.");
        }

        private static bool IsHttps(string scheme)
            => string.Equals(scheme, "https", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Loopback by literal address or name. Deliberately narrow: a host this does not
        /// recognise is reported as remote, so the failure direction is a warning too many
        /// rather than a silent plaintext link to a real server.
        /// </summary>
        private static bool IsLoopback(string host)
        {
            if (string.IsNullOrEmpty(host))
            {
                return false;
            }

            return host == "127.0.0.1"
                   || host == "::1"
                   || host == "[::1]"
                   || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                   || host.StartsWith("127.", StringComparison.Ordinal);
        }
    }
}
