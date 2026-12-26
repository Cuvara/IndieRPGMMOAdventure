namespace Scripts.Session
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using UnityEngine;

    /// <summary>
    /// Backend addresses for a player, resolved once at startup: command line first, then the
    /// <c>CUVARA_*</c> environment, backend.env, baked profile, then caller defaults. The same flags
    /// <c>Tools/run-clients.sh</c> passes and the netcode DOTS sample reads, so one harness drives
    /// both the sample player and the real MainScene player.
    /// </summary>
    /// <remarks>
    /// The game project's own copy of the sample's <c>BackendCommandLine</c>: the sample assembly
    /// is not a dependency the DI layer may take, and this one adds an injectable
    /// <see cref="Resolve(string[], Func{string, string}, string, int, string, string)"/> so the
    /// precedence rules are unit-tested rather than believed.
    /// <para>
    /// Inline TLS pins come only from the baked profile, never from flags, environment or backend.env.
    /// </para>
    /// </remarks>
    public static class BackendCommandLine
    {
        /// <summary>Legacy <c>{"type":N,...}</c> wire encoding. First body byte <c>0x7B</c>.</summary>
        public const string EncodingJson = "json";

        /// <summary>Protobuf wire encoding, the backend's default. First body byte <c>0x08</c>.</summary>
        public const string EncodingProtobuf = "proto";

        public struct Settings
        {
            public string ProfileName;
            public string GatewayHost;
            public int GatewayPort;
            public string MapId;
            public bool MapExplicit;

            /// <summary>
            /// <c>-cuvara-party</c> / <c>CUVARA_PARTY</c>. What to do about a party before
            /// entering the world: <c>create</c>, a party id to join, or absent for neither.
            /// </summary>
            /// <remarks>
            /// This exists so a BUILT player can be driven into a party from a script, the way
            /// Tools/run-clients.sh drives everything else. Without it the only way to test a
            /// two-player dungeon is two humans and two mice.
            /// </remarks>
            public string Party;

            /// <summary>
            /// <c>-cuvara-dungeon</c> / <c>CUVARA_DUNGEON</c>. When set, the client enters a
            /// DUNGEON INSTANCE of this content id for its party instead of a map.
            /// </summary>
            /// <remarks>
            /// Requires a party: a dungeon instance is keyed by one (ADR-26 decision 2), and a
            /// client asking for a dungeon with no party is a configuration mistake that must
            /// fail loudly rather than quietly entering a map.
            /// </remarks>
            public string DungeonContentId;

            /// <summary>Whether this client was told to enter a dungeon.</summary>
            public bool WantsDungeon => !string.IsNullOrEmpty(DungeonContentId);

            /// <summary>Whether this client was told to create a new party.</summary>
            public bool CreatesParty =>
                string.Equals(Party, "create", StringComparison.OrdinalIgnoreCase);

            /// <summary>The party id to join, or null when creating or not partying.</summary>
            public string PartyIdToJoin => CreatesParty || string.IsNullOrEmpty(Party) ? null : Party;
            public string NakamaScheme;
            public string NakamaHost;
            public int NakamaPort;
            public string NakamaServerKey;
            public bool NakamaExplicit;

            /// <summary>
            /// <c>-cuvara-nakama-tls-cert</c> / <c>CUVARA_NAKAMA_TLS_CERT</c>: path to a PEM
            /// certificate to PIN on the Nakama hop, for a Nakama terminating its own TLS
            /// (ADR-24) with a certificate no CA signed.
            /// </summary>
            /// <remarks>
            /// <para>
            /// Null uses <see cref="NakamaTlsPinPem"/> if supplied, otherwise leaves Unity's
            /// own validation deciding, which correctly REFUSES a self-signed Nakama. The
            /// gateway hop's <see cref="GatewayTlsCertPath"/> is the same idea; the two are
            /// separate flags because they are separate certificates on separate hops, and
            /// neither implies the other.
            /// </para>
            /// <para>
            /// There is no accept-anything option to go with it. Pinning is how a self-signed
            /// certificate is reached, and it is stricter than the trust store, not looser.
            /// </para>
            /// </remarks>
            public string NakamaTlsCertPath;

            /// <summary>
            /// Inline PEM certificate from the baked profile only; used when
            /// <see cref="NakamaTlsCertPath"/> is empty. Never logged.
            /// </summary>
            public string NakamaTlsPinPem;

            /// <summary>
            /// True for the combination that cannot work: a Nakama certificate pinned while
            /// the scheme is still <c>http</c>. Reported rather than corrected — flipping the
            /// scheme would guess which of the two the operator meant, and guessing wrong
            /// means a plaintext hop that reads as pinned.
            /// </summary>
            public bool NakamaPinWithoutHttps =>
                (!string.IsNullOrEmpty(NakamaTlsCertPath) || !string.IsNullOrEmpty(NakamaTlsPinPem)) &&
                !string.Equals(NakamaScheme, "https", StringComparison.OrdinalIgnoreCase);

            /// <summary><c>-cuvara-gateway-tls</c> / <c>CUVARA_GATEWAY_TLS</c>. The gateway
            /// terminates TLS itself (ADR-23); off unless the deployment turned it on.</summary>
            public bool GatewayTls;

            /// <summary><c>-cuvara-gateway-tls-cert</c> / <c>CUVARA_GATEWAY_TLS_CERT</c>: path to a
            /// PEM certificate to pin, for a gateway holding a self-signed one. Null uses
            /// <see cref="GatewayTlsPinPem"/> if supplied, otherwise the platform trust store.</summary>
            public string GatewayTlsCertPath;

            /// <summary>
            /// Inline PEM certificate from the baked profile only; used when
            /// <see cref="GatewayTlsCertPath"/> is empty. Never logged.
            /// </summary>
            public string GatewayTlsPinPem;

            /// <summary>
            /// <c>-cuvara-sealed</c> / <c>CUVARA_SEALED</c>. Ask the game server for a sealed
            /// session (ADR-22) instead of a cleartext one. <b>Off unless asked for</b>, and
            /// that default is not timidity: there is no negotiation and no fallback, so a
            /// client that seals against a server running <c>GAMESERVER_SEALED=off</c> waits
            /// for a hello that never comes and the join times out. Every deployed environment
            /// pins the server to <c>off</c> today, so defaulting this to on would break every
            /// dev run to make one environment work.
            /// </summary>
            public bool Sealed;

            /// <summary>
            /// <c>-cuvara-encoding</c> / <c>CUVARA_ENCODING</c>, normalised to
            /// <see cref="EncodingJson"/> or <see cref="EncodingProtobuf"/>.
            /// </summary>
            /// <remarks>
            /// <para>
            /// <b>Defaults to protobuf</b>, which is a deliberate change of what a plain run
            /// does. Three reasons, in order of weight:
            /// </para>
            /// <list type="number">
            /// <item><description>
            /// A JSON client can never seal. The sealed handshake messages are absent from the
            /// JSON message set on purpose, so a server running <c>GAMESERVER_SEALED=require</c>
            /// refuses a JSON client at the join with <c>encoding_cannot_seal</c>. Leaving the
            /// default at JSON would make <see cref="Sealed"/> a flag that cannot work unless a
            /// second flag is remembered alongside it.
            /// </description></item>
            /// <item><description>
            /// Protobuf is what the backend defaults to and what the package's golden vectors
            /// cover; it is ~81% smaller on the wire once id interning is counted.
            /// </description></item>
            /// <item><description>
            /// It costs no server change. Both servers sniff the first body byte
            /// (<c>0x08</c> protobuf, <c>0x7B</c> JSON) and answer in kind, so an <c>off</c>
            /// server serves a protobuf client exactly as it served a JSON one. That is the
            /// claim the unsealed acceptance run exists to check.
            /// </description></item>
            /// </list>
            /// <para>
            /// <c>-cuvara-encoding json</c> puts the old behaviour back for anyone who needs a
            /// readable capture.
            /// </para>
            /// </remarks>
            public string Encoding;

            /// <summary>True when <see cref="Encoding"/> resolved to protobuf.</summary>
            public bool EncodingIsProtobuf =>
                string.Equals(Encoding, EncodingProtobuf, StringComparison.Ordinal);

            /// <summary>
            /// True for the one combination that cannot work: sealing asked for over JSON.
            /// Reported rather than silently corrected — forcing protobuf here would be
            /// guessing which of the two flags the operator meant.
            /// </summary>
            public bool SealedOverJsonIsImpossible => Sealed && !EncodingIsProtobuf;

            public string StatusUrl;
            public bool StatusUrlExplicit;

            /// <summary><c>-cuvara-device</c> / <c>CUVARA_DEVICE_ID</c>, verbatim; null when not given.</summary>
            public string DeviceId;

            /// <summary><c>-cuvara-instance</c> / <c>CUVARA_INSTANCE</c>; null when not given.</summary>
            public string InstanceLabel;

            /// <summary>
            /// <c>-cuvara-character</c> / <c>CUVARA_CHARACTER</c>: the roster character to play
            /// (ADR-31), by id or by name; a valid name not yet on the roster is created. Null
            /// when not given: the last character this account played here, else the first slot,
            /// else a newly created default. See <see cref="CharacterSelection"/>.
            /// </summary>
            public string Character;

            /// <summary>
            /// <c>-cuvara-content-url</c> / <c>CUVARA_CONTENT_URL</c>: the game server's content
            /// origin (<c>http://host:metrics-port</c>; a trailing <c>/content</c> is accepted).
            /// Null when not given: the origin of <see cref="StatusUrl"/>, which the server serves
            /// beside <c>/content</c> on its metrics port.
            /// </summary>
            public string ContentUrl;

            /// <summary>
            /// <c>-cuvara-transport-key</c> / <c>CUVARA_TRANSPORT_KEY</c>: the pre-shared key for the
            /// gameplay hop's KCP datagram encryption, 64 hex characters, equal to the game
            /// server's <c>TRANSPORT_KEY</c>. Null when not given: plaintext datagrams (dev).
            /// Realtime gameplay is KCP/UDP only; this does not touch the TCP gateway hop.
            /// Never logged — <see cref="HasTransportKey"/> is what the startup report prints.
            /// </summary>
            public string TransportKey;

            /// <summary>True when <see cref="TransportKey"/> was given.</summary>
            public bool HasTransportKey => !string.IsNullOrWhiteSpace(TransportKey);

            /// <summary>
            /// <c>-cuvara-auto-login</c> / <c>CUVARA_AUTO_LOGIN</c>, or the bare switch
            /// <c>-autoLogin</c>: whether MainScene logs in by itself (device authentication, as
            /// every harness run does) instead of waiting for the login screen. <b>Null when
            /// none of them is given</b>, so <see cref="LoginPolicy"/> can tell "not asked" from
            /// "asked for false".
            /// </summary>
            /// <remarks>
            /// Precedence: <c>-cuvara-auto-login &lt;bool&gt;</c> on the command line, then the
            /// bare <c>-autoLogin</c> switch (present means true; it takes no value), then the
            /// <c>CUVARA_AUTO_LOGIN</c> environment or backend.env (no baked-profile field). The
            /// value accepts the same spellings as <see cref="Sealed"/>; an unrecognised one
            /// warns and resolves to null rather than to a guess.
            /// </remarks>
            public bool? AutoLogin;

            public string NakamaBaseUrl => $"{NakamaScheme}://{NakamaHost}:{NakamaPort}";
        }

        /// <summary>Resolves from the process command line and environment.</summary>
        public static Settings Resolve(string defaultGatewayHost, int defaultGatewayPort, string defaultMapId, string defaultStatusUrl)
        {
            var profile = LoadProfile(Resources.Load<TextAsset>(BackendProfile.ResourceName)?.text,
                "Resources/" + BackendProfile.ResourceName);
            var file = LoadConfigFile();
            return Resolve(SafeArgs(), Layer(SafeEnv,
                name => file.TryGetValue(name, out var value) ? value : null,
                profile, Application.persistentDataPath), defaultGatewayHost, defaultGatewayPort,
                defaultMapId, defaultStatusUrl, profile?.profileName, profile);
        }

        /// <summary>Resolves from explicit arguments and an environment lookup — the testable core.</summary>
        public static Settings Resolve(
            string[] args,
            Func<string, string> env,
            string defaultGatewayHost,
            int defaultGatewayPort,
            string defaultMapId,
            string defaultStatusUrl)
        {
            return Resolve(args, env, defaultGatewayHost, defaultGatewayPort, defaultMapId, defaultStatusUrl, null);
        }

        /// <summary>Explicit-input resolution with the selected baked profile's diagnostic name.</summary>
        public static Settings Resolve(string[] args, Func<string, string> env, string defaultGatewayHost,
            int defaultGatewayPort, string defaultMapId, string defaultStatusUrl, string profileName)
        {
            return Resolve(args, env, defaultGatewayHost, defaultGatewayPort, defaultMapId, defaultStatusUrl, profileName, null);
        }

        /// <summary>Explicit-input resolution with the baked profile and its diagnostic name.</summary>
        /// <remarks>Inline TLS pins are read directly from the profile, bypassing override lookups.</remarks>
        public static Settings Resolve(string[] args, Func<string, string> env, string defaultGatewayHost,
            int defaultGatewayPort, string defaultMapId, string defaultStatusUrl, string profileName, BackendProfile profile)
        {
            args ??= Array.Empty<string>();
            env ??= _ => null;

            var s = new Settings
            {
                ProfileName = profileName,
                GatewayHost = Str(args, env, "-cuvara-gateway-host", "CUVARA_GATEWAY_HOST", defaultGatewayHost),
                GatewayPort = Int(args, env, "-cuvara-gateway-port", "CUVARA_GATEWAY_PORT", defaultGatewayPort),
                NakamaScheme = Str(args, env, "-cuvara-nakama-scheme", "CUVARA_NAKAMA_SCHEME", "http"),
                NakamaHost = Str(args, env, "-cuvara-nakama-host", "CUVARA_NAKAMA_HOST", "127.0.0.1"),
                NakamaPort = Int(args, env, "-cuvara-nakama-port", "CUVARA_NAKAMA_PORT", 7350),
                NakamaServerKey = Str(args, env, "-cuvara-nakama-key", "CUVARA_NAKAMA_SERVER_KEY", "defaultkey"),
                NakamaTlsCertPath = Str(args, env, "-cuvara-nakama-tls-cert", "CUVARA_NAKAMA_TLS_CERT", null),
                NakamaTlsPinPem = profile?.Lookup("CUVARA_NAKAMA_TLS_PIN_PEM", null),
                GatewayTls = Bool(args, env, "-cuvara-gateway-tls", "CUVARA_GATEWAY_TLS", false),
                GatewayTlsCertPath = Str(args, env, "-cuvara-gateway-tls-cert", "CUVARA_GATEWAY_TLS_CERT", null),
                GatewayTlsPinPem = profile?.Lookup("CUVARA_GATEWAY_TLS_PIN_PEM", null),
                Sealed = Bool(args, env, "-cuvara-sealed", "CUVARA_SEALED", false),
                Encoding = EncodingOf(args, env, "-cuvara-encoding", "CUVARA_ENCODING", EncodingProtobuf),
                NakamaExplicit =
                    Str(args, env, "-cuvara-nakama-scheme", "CUVARA_NAKAMA_SCHEME", null) != null ||
                    Str(args, env, "-cuvara-nakama-host", "CUVARA_NAKAMA_HOST", null) != null ||
                    Str(args, env, "-cuvara-nakama-port", "CUVARA_NAKAMA_PORT", null) != null,
                Party = Str(args, env, "-cuvara-party", "CUVARA_PARTY", null),
                DungeonContentId = Str(args, env, "-cuvara-dungeon", "CUVARA_DUNGEON", null),
                DeviceId = Str(args, env, "-cuvara-device", "CUVARA_DEVICE_ID", null),
                InstanceLabel = Str(args, env, "-cuvara-instance", "CUVARA_INSTANCE", null),
                Character = Str(args, env, "-cuvara-character", "CUVARA_CHARACTER", null),
                ContentUrl = Str(args, env, "-cuvara-content-url", "CUVARA_CONTENT_URL", null),
                TransportKey = Str(args, env, "-cuvara-transport-key", "CUVARA_TRANSPORT_KEY", null),
                AutoLogin = AutoLoginOf(args, env),
            };

            var map = Str(args, env, "-cuvara-map", "CUVARA_MAP_ID", null);
            s.MapExplicit = !string.IsNullOrEmpty(map);
            s.MapId = s.MapExplicit ? map : defaultMapId;

            var status = Str(args, env, "-cuvara-status-url", "CUVARA_STATUS_URL", null);
            s.StatusUrlExplicit = !string.IsNullOrEmpty(status);
            s.StatusUrl = s.StatusUrlExplicit ? status : defaultStatusUrl;

            return s;
        }

        private static int generatedDeviceIds;

        /// <summary>
        /// The device id this process authenticates with, or null to let the Nakama layer use
        /// the machine's own identifier: an explicit <c>-cuvara-device</c> wins; an instance
        /// label alone yields a generated id so several instances on one machine are different
        /// accounts; neither means a single ordinary player.
        /// </summary>
        /// <remarks>
        /// Generated format: <c>{prefix}-{label}-{pid}-{ticks}-{n}</c>, where <c>n</c> is a
        /// process-wide counter. The guarantee is uniqueness per call within a process and per
        /// process on a machine (pid); two processes on different machines that share a pid and
        /// a tick are not a case this needs to cover. The id is NOT stable across launches —
        /// every launch is a fresh account — which is what a throwaway harness instance wants.
        /// </remarks>
        public static string ResolveDeviceIdOrNull(in Settings settings, string fallbackPrefix)
        {
            if (!string.IsNullOrEmpty(settings.DeviceId)) return settings.DeviceId;
            if (string.IsNullOrEmpty(settings.InstanceLabel)) return null;

            var pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            var sequence = System.Threading.Interlocked.Increment(ref generatedDeviceIds);
            return $"{fallbackPrefix}-{settings.InstanceLabel}-{pid}-{DateTime.UtcNow.Ticks}-{sequence}";
        }

        private static string[] SafeArgs()
        {
            try
            {
                return Environment.GetCommandLineArgs() ?? Array.Empty<string>();
            }
            catch (Exception)
            {
                // Some platforms (WebGL) deny the command line outright. The environment
                // fallback still works, so this must not be fatal.
                return Array.Empty<string>();
            }
        }

        private static string Str(string[] args, Func<string, string> env, string flag, string envName, string fallback)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.Ordinal) && !string.IsNullOrEmpty(args[i + 1]))
                {
                    return args[i + 1];
                }
            }

            var fromEnv = env(envName);
            return string.IsNullOrEmpty(fromEnv) ? fallback : fromEnv;
        }

        private static int Int(string[] args, Func<string, string> env, string flag, string envName, int fallback)
        {
            var raw = Str(args, env, flag, envName, null);
            if (string.IsNullOrEmpty(raw)) return fallback;

            if (int.TryParse(raw, out var parsed) && parsed > 0 && parsed <= 65535) return parsed;

            Debug.LogWarning($"[backend-args] {flag}='{raw}' is not a usable port — keeping {fallback}.");
            return fallback;
        }

        /// <summary>
        /// Reads a boolean flag. Accepts the spellings a shell script and a CI variable
        /// actually produce; anything else warns and keeps the fallback.
        /// </summary>
        /// <remarks>
        /// Deliberately does NOT treat an unrecognised value as true. This gates TLS, and
        /// "CUVARA_GATEWAY_TLS=maybe" quietly meaning "on" would be no better than it
        /// quietly meaning "off" — either way the operator's intent is guessed. Warning and
        /// keeping the documented default at least says so out loud.
        /// </remarks>
        private static bool Bool(string[] args, Func<string, string> env, string flag, string envName, bool fallback)
        {
            var raw = Str(args, env, flag, envName, null);
            if (string.IsNullOrEmpty(raw)) return fallback;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                    return true;
                case "0":
                case "false":
                case "no":
                case "off":
                    return false;
                default:
                    Debug.LogWarning($"[backend-args] {flag}='{raw}' is not a boolean — keeping {fallback}.");
                    return fallback;
            }
        }

        /// <summary>
        /// Resolves <see cref="Settings.AutoLogin"/>: the <c>-cuvara-auto-login</c> value, then
        /// the bare <c>-autoLogin</c> switch, then <c>CUVARA_AUTO_LOGIN</c>; null when none is
        /// given.
        /// </summary>
        /// <remarks>
        /// The command line is read before the environment, as for every other flag, so the
        /// bare switch beats an inherited <c>CUVARA_AUTO_LOGIN=0</c>. An explicit
        /// <c>-cuvara-auto-login 0</c> beats the bare switch because it is the more specific
        /// statement of intent.
        /// </remarks>
        private static bool? AutoLoginOf(string[] args, Func<string, string> env)
        {
            const string flag = "-cuvara-auto-login";
            var fromFlag = TriBool(flag, Str(args, NoEnv, flag, null, null));
            if (fromFlag.HasValue) return fromFlag;

            for (var i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-autoLogin", StringComparison.Ordinal)) return true;
            }

            return TriBool("CUVARA_AUTO_LOGIN", env("CUVARA_AUTO_LOGIN"));
        }

        private static string NoEnv(string name) => null;

        /// <summary>
        /// Tri-state counterpart of <see cref="Bool"/>: the same accepted spellings, but an
        /// absent value is null instead of a fallback, and an unrecognised one warns and is null.
        /// </summary>
        private static bool? TriBool(string source, string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                    return true;
                case "0":
                case "false":
                case "no":
                case "off":
                    return false;
                default:
                    Debug.LogWarning($"[backend-args] {source}='{raw}' is not a boolean — treating it as not given.");
                    return null;
            }
        }

        /// <summary>
        /// Reads the wire encoding, normalising the spellings a script or a CI variable
        /// actually produces. Same refusal-to-guess rule as <see cref="Bool"/>: an
        /// unrecognised value warns and keeps the fallback rather than being read as one of
        /// the two, because picking wrong here does not fail loudly — it fails at the join,
        /// several steps away from the typo.
        /// </summary>
        private static string EncodingOf(string[] args, Func<string, string> env, string flag, string envName, string fallback)
        {
            var raw = Str(args, env, flag, envName, null);
            if (string.IsNullOrEmpty(raw)) return fallback;

            switch (raw.Trim().ToLowerInvariant())
            {
                case "json":
                    return EncodingJson;
                case "proto":
                case "protobuf":
                case "pb":
                    return EncodingProtobuf;
                default:
                    Debug.LogWarning(
                        $"[backend-args] {flag}='{raw}' is not a known encoding (json|proto) — keeping {fallback}.");
                    return fallback;
            }
        }

        /// <summary>
        /// The file name, inside <see cref="Application.persistentDataPath"/>, that supplies
        /// <c>CUVARA_*</c> values on a platform with no command line and no settable environment.
        /// </summary>
        public const string ConfigFileName = "backend.env";

        private static Dictionary<string, string> _fileValues;

        /// <summary>
        /// Composes environment, <c>KEY=VALUE</c> file and baked profile lookups; empty values fall through.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Why this exists: an Android build could not be pointed at a backend at all.</b>
        /// Every override here is a command-line flag or a <c>CUVARA_*</c> environment variable,
        /// and an Android app has neither — no argv to read, and no way to set the process
        /// environment without a debuggable wrap.sh. The defaults are a developer loopback
        /// (<c>127.0.0.1:8000</c>, Nakama's published <c>defaultkey</c>), so an Android player
        /// could only ever reach a backend that happened to match them. It could be built and
        /// installed; it could not be aimed.
        /// </para>
        /// <para>
        /// <b>Same names, below the environment.</b> The file uses the <c>CUVARA_*</c> names rather
        /// than inventing a second vocabulary, and it is consulted only when the real environment
        /// has nothing — command line beats environment beats file beats baked profile beats default, and a
        /// desktop run is unaffected by a file someone forgot to delete.
        /// </para>
        /// <para>
        /// Read once. A missing file is the normal case and is silent; an unreadable one warns
        /// and is ignored, because a player that refuses to start over a config file is worse
        /// than one that starts on its defaults and says so.
        /// </para>
        /// <example>
        /// <code>
        /// adb push backend.env /sdcard/Android/data/&lt;package&gt;/files/backend.env
        /// </code>
        /// </example>
        /// </remarks>
        public static Func<string, string> Layer(Func<string, string> env, Func<string, string> file,
            BackendProfile profile, string certDirectory)
        {
            return name =>
            {
                string fromEnv = env?.Invoke(name);
                if (!string.IsNullOrEmpty(fromEnv)) return fromEnv;
                string fromFile = file?.Invoke(name);
                return !string.IsNullOrEmpty(fromFile) ? fromFile : profile?.Lookup(name, certDirectory);
            };
        }

        /// <summary>Loads optional build defaults, reporting invalid profiles without logging secrets.</summary>
        public static BackendProfile LoadProfile(string json, string source)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            if (!BackendProfile.TryParse(json, out var profile, out var error))
            {
                Debug.LogError($"[Backend] baked profile from {source} ignored: {error}");
                return null;
            }

            // Log field names only. Values (including credentials) never enter this diagnostic.
            var fields = new List<string>();
            if (!string.IsNullOrEmpty(profile.gatewayHost)) fields.Add("gatewayHost");
            if (profile.gatewayPort != 0) fields.Add("gatewayPort");
            if (!string.IsNullOrEmpty(profile.nakamaScheme)) fields.Add("nakamaScheme");
            if (!string.IsNullOrEmpty(profile.nakamaHost)) fields.Add("nakamaHost");
            if (profile.nakamaPort != 0) fields.Add("nakamaPort");
            if (!string.IsNullOrEmpty(profile.nakamaServerKey)) fields.Add("nakamaServerKey");
            if (!string.IsNullOrEmpty(profile.mapId)) fields.Add("mapId");
            if (!string.IsNullOrEmpty(profile.statusUrl)) fields.Add("statusUrl");
            if (profile.gatewayTls) fields.Add("gatewayTls");
            if (!string.IsNullOrEmpty(profile.gatewayTlsCertFile)) fields.Add("gatewayTlsCertFile");
            if (!string.IsNullOrEmpty(profile.nakamaTlsCertFile)) fields.Add("nakamaTlsCertFile");
            if (!string.IsNullOrEmpty(profile.gatewayTlsPinPem)) fields.Add("gatewayTlsPinPem");
            if (!string.IsNullOrEmpty(profile.nakamaTlsPinPem)) fields.Add("nakamaTlsPinPem");
            if (profile.@sealed) fields.Add("sealed");
            if (!string.IsNullOrEmpty(profile.transportKey)) fields.Add("transportKey");
            Debug.Log($"[Backend] baked profile '{profile.profileName}' from {source}; fields set: {string.Join(", ", fields)}");
            return profile;
        }

        private static Dictionary<string, string> LoadConfigFile()
        {
            if (_fileValues != null) return _fileValues;
            _fileValues = new Dictionary<string, string>(StringComparer.Ordinal);

            try
            {
                string path = Path.Combine(Application.persistentDataPath, ConfigFileName);
                if (!File.Exists(path)) return _fileValues;

                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        Debug.LogWarning($"[Backend] {ConfigFileName}: ignoring line without '=': {line}");
                        continue;
                    }

                    _fileValues[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }

                Debug.Log($"[Backend] read {_fileValues.Count} override(s) from {path}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Backend] could not read {ConfigFileName}: {e.Message}");
            }

            return _fileValues;
        }

        private static string SafeEnv(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
