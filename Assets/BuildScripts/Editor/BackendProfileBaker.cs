using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Scripts.Session;
using UnityEditor;
using UnityEngine;

/// <summary>Build-only backend defaults with host and HTTPS status URL overrides; generated resources are removed after the build.</summary>
public static class BackendProfileBaker
{
    private const string GeneratedRoot = "Assets/BuildScripts/BakedProfile";
    private const string ResourcesPath = GeneratedRoot + "/Resources";

    /// <summary>Build-time override of <c>backend.gatewayHost</c>; wins over every JSON source.</summary>
    public const string GatewayHostEnv = "CUVARA_GATEWAY_HOST";

    /// <summary>Build-time override of <c>backend.nakamaHost</c>; wins over every JSON source.</summary>
    public const string NakamaHostEnv = "CUVARA_NAKAMA_HOST";

    /// <summary>Build-time HTTPS override of <c>backend.statusUrl</c>; wins over every JSON source.</summary>
    public const string StatusUrlEnv = "CUVARA_STATUS_URL";

    /// <summary>Optional build-time Nakama server key; secrets are never read from JSON.</summary>
    public const string NakamaKeyEnv = "CUVARA_BUILD_NAKAMA_KEY";

    /// <summary>Optional build-time transport key; secrets are never read from JSON.</summary>
    public const string TransportKeyEnv = "CUVARA_BUILD_TRANSPORT_KEY";

    /// <summary>Optional base64-encoded UTF-8 certificate PEM shared by both TLS pins.</summary>
    public const string TlsPinPemB64Env = "CUVARA_BUILD_TLS_PIN_PEM_B64";

    /// <summary>Combines metadata without accessing files or the process environment.</summary>
    public static BackendProfile Compose(string baseJson, string overlayJson, Func<string, string> env) =>
        Compose(baseJson, overlayJson, null, env);

    /// <summary>
    /// Combines metadata without accessing files or the process environment. Precedence, lowest
    /// to highest: base.json, the environment overlay, the optional machine-local overlay
    /// (<paramref name="localOverlayJson"/>, may be null or empty), then the
    /// <c>CUVARA_GATEWAY_HOST</c> / <c>CUVARA_NAKAMA_HOST</c> variables for the two hosts
    /// and <c>CUVARA_STATUS_URL</c> for the status URL. Only the environment status URL is
    /// validated as absolute HTTPS with a non-placeholder host; JSON status URLs are unchanged.
    /// Server and transport keys come only from <see cref="NakamaKeyEnv"/> and
    /// <see cref="TransportKeyEnv"/>; empty or unset keys are allowed. A supplied
    /// <see cref="TlsPinPemB64Env"/> replaces both certificate file names with the decoded inline pin.
    /// </summary>
    public static BackendProfile Compose(string baseJson, string overlayJson, string localOverlayJson, Func<string, string> env)
    {
        if (env == null) throw new ArgumentNullException(nameof(env));
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        Merge(values, BackendProfile.ReadFlatObject(baseJson, "metadata"));
        var overlay = BackendProfile.ReadFlatObject(overlayJson, "metadata");
        if (overlay == null || !overlay.Keys.Any(key => key.StartsWith("backend.", StringComparison.Ordinal)))
            throw new InvalidOperationException("Backend profile overlay must contain backend.* metadata.");
        Merge(values, overlay);
        if (!string.IsNullOrWhiteSpace(localOverlayJson))
            Merge(values, BackendProfile.ReadFlatObject(localOverlayJson, "metadata"));

        // Applied before validation: a placeholder in the JSON plus a real host from here composes.
        ApplyHostEnv(values, "backend.gatewayHost", env(GatewayHostEnv));
        ApplyHostEnv(values, "backend.nakamaHost", env(NakamaHostEnv));
        ApplyStatusUrlEnv(values, env(StatusUrlEnv));

        var profile = new BackendProfile();
        foreach (var pair in values)
        {
            switch (pair.Key)
            {
                case "backend.profileName": profile.profileName = pair.Value; break;
                case "backend.gatewayHost": profile.gatewayHost = Host(pair.Key, pair.Value); break;
                case "backend.gatewayPort": profile.gatewayPort = Port(pair.Key, pair.Value); break;
                case "backend.nakamaScheme":
                    if (pair.Value != "http" && pair.Value != "https")
                        throw new InvalidOperationException("backend.nakamaScheme must be http or https.");
                    profile.nakamaScheme = pair.Value;
                    break;
                case "backend.nakamaHost": profile.nakamaHost = Host(pair.Key, pair.Value); break;
                case "backend.nakamaPort": profile.nakamaPort = Port(pair.Key, pair.Value); break;
                case "backend.mapId": profile.mapId = pair.Value; break;
                case "backend.statusUrl": profile.statusUrl = pair.Value; break;
                case "backend.gatewayTls": profile.gatewayTls = Boolean(pair.Key, pair.Value); break;
                case "backend.gatewayTlsCertFile": profile.gatewayTlsCertFile = pair.Value; break;
                case "backend.nakamaTlsCertFile": profile.nakamaTlsCertFile = pair.Value; break;
                case "backend.sealed": profile.@sealed = Boolean(pair.Key, pair.Value); break;
            }
        }

        profile.nakamaServerKey = env(NakamaKeyEnv);
        profile.transportKey = env(TransportKeyEnv);
        string pem = DecodePinPem(env(TlsPinPemB64Env));
        if (pem != null)
        {
            profile.gatewayTlsPinPem = pem;
            profile.nakamaTlsPinPem = pem;
            profile.gatewayTlsCertFile = null;
            profile.nakamaTlsCertFile = null;
        }
        return profile;
    }

    /// <summary>Validates an optional TLS pin and returns only its first normalized certificate block.</summary>
    internal static string DecodePinPem(string base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(base64.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(TlsPinPemB64Env + " is not base64.");
        }

        string pem;
        try
        {
            pem = new UTF8Encoding(false, true).GetString(decoded).Replace("\r\n", "\n").Replace('\r', '\n');
        }
        catch (DecoderFallbackException)
        {
            throw new InvalidOperationException(TlsPinPemB64Env + " is not a PEM certificate (invalid UTF-8).");
        }

        if (pem.IndexOf("PRIVATE KEY", StringComparison.OrdinalIgnoreCase) >= 0)
            throw new InvalidOperationException(TlsPinPemB64Env + ": a private key must never be baked.");

        const string beginMarker = "-----BEGIN CERTIFICATE-----";
        const string endMarker = "-----END CERTIFICATE-----";
        int begin = pem.IndexOf(beginMarker, StringComparison.Ordinal);
        int bodyStart = begin + beginMarker.Length;
        int end = begin < 0 ? -1 : pem.IndexOf(endMarker, bodyStart, StringComparison.Ordinal);
        if (begin < 0 || end < 0)
            throw new InvalidOperationException(TlsPinPemB64Env + " is not a PEM certificate.");

        byte[] certificateDer;
        try
        {
            certificateDer = Convert.FromBase64String(pem.Substring(bodyStart, end - bodyStart));
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(TlsPinPemB64Env + " is not a PEM certificate (body is not base64).");
        }

        if (certificateDer.Length == 0)
            throw new InvalidOperationException(TlsPinPemB64Env + " certificate does not parse.");
        try
        {
            using (var certificate = new X509Certificate2(certificateDer))
            {
                // Force access to the parsed certificate; never include it in an error or log.
                certificate.GetRawCertData();
            }
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException(TlsPinPemB64Env + " certificate does not parse.");
        }

        return pem.Substring(begin, end + endMarker.Length - begin) + "\n";
    }

    private static void ApplyHostEnv(Dictionary<string, string> values, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)) values[key] = value;
    }

    private static void ApplyStatusUrlEnv(Dictionary<string, string> values, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        string url = value.Trim();
        // Uri.TryCreate rejects an empty HTTPS authority before exposing its Host. Diagnose it
        // explicitly so an unset content-host variable fails without echoing any supplied data.
        const string httpsPrefix = "https://";
        if (url.StartsWith(httpsPrefix, StringComparison.OrdinalIgnoreCase) &&
            (url.Length == httpsPrefix.Length || "/?#".IndexOf(url[httpsPrefix.Length]) >= 0))
            throw new InvalidOperationException(StatusUrlEnv + " has an empty host.");
        // The "://" test comes first: Mono on Linux parses a rooted path such as "/status" as an
        // absolute file:// URI, which must read as "not absolute", not as "not https".
        if (url.IndexOf("://", StringComparison.Ordinal) < 0 || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new InvalidOperationException(StatusUrlEnv + " is not an absolute URL.");
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(StatusUrlEnv + " is not https.");
        if (string.IsNullOrEmpty(uri.Host))
            throw new InvalidOperationException(StatusUrlEnv + " has an empty host.");
        // Reuse the host placeholder rules; Host reports only the key and a fixed reason.
        Host(StatusUrlEnv, uri.Host);
        values["backend.statusUrl"] = url;
    }

    private static void Merge(Dictionary<string, string> target, IReadOnlyDictionary<string, string> source)
    {
        if (source == null) return;
        foreach (var pair in source)
        {
            switch (pair.Key)
            {
                case "backend.nakamaServerKey":
                case "backend.transportKey":
                    throw new InvalidOperationException(pair.Key +
                        " is forbidden in JSON: secrets must come only from CUVARA_BUILD_NAKAMA_KEY or CUVARA_BUILD_TRANSPORT_KEY.");
                case "backend.profileName":
                case "backend.gatewayHost":
                case "backend.gatewayPort":
                case "backend.nakamaScheme":
                case "backend.nakamaHost":
                case "backend.nakamaPort":
                case "backend.mapId":
                case "backend.statusUrl":
                case "backend.gatewayTls":
                case "backend.gatewayTlsCertFile":
                case "backend.nakamaTlsCertFile":
                case "backend.sealed":
                    target[pair.Key] = pair.Value;
                    break;
                case SglIdentityBuildCheck.ExpectedIdKey:
                    // A build input, not a player setting: validated here so a malformed id fails
                    // Compose and Bake as well as the build gate, and never reaches BackendProfile.
                    // Empty is allowed and means "no check"; it still overrides a base value.
                    SglIdentityBuildCheck.ValidateExpectedId(pair.Key, pair.Value);
                    target[pair.Key] = pair.Value;
                    break;
                default:
                    if (pair.Key.StartsWith("backend.", StringComparison.Ordinal))
                        throw new InvalidOperationException("Unknown backend metadata key: " + pair.Key);
                    break;
            }
        }
    }

    /// <summary>
    /// The <c>backend.expectedSglId</c> of the merged metadata (overlay wins over base), or
    /// <c>null</c> when the key is absent or empty. Throws <see cref="InvalidOperationException"/>
    /// naming the key when a non-empty value is not a well-formed SGL id. Pure: no file or
    /// environment access.
    /// </summary>
    /// <remarks>
    /// The id is deliberately not part of <see cref="BackendProfile"/>. The player already
    /// compiles <c>SglIdentity.Id</c> in and the gateway and game server compare it at join; the
    /// expected id is only an input to the build-time gate (<see cref="SglIdentityBuildCheck"/>),
    /// so baking it would ship a value no runtime code reads.
    /// </remarks>
    public static string ExpectedSglId(string baseJson, string overlayJson) =>
        ExpectedSglId(baseJson, overlayJson, null);

    /// <summary>
    /// Same as the two-JSON overload with the optional machine-local overlay merged last, so its
    /// <c>backend.expectedSglId</c> wins over the environment overlay and base.
    /// </summary>
    public static string ExpectedSglId(string baseJson, string overlayJson, string localOverlayJson)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(baseJson)) Merge(values, BackendProfile.ReadFlatObject(baseJson, "metadata"));
        if (!string.IsNullOrWhiteSpace(overlayJson)) Merge(values, BackendProfile.ReadFlatObject(overlayJson, "metadata"));
        if (!string.IsNullOrWhiteSpace(localOverlayJson)) Merge(values, BackendProfile.ReadFlatObject(localOverlayJson, "metadata"));
        return values.TryGetValue(SglIdentityBuildCheck.ExpectedIdKey, out string id) && !string.IsNullOrEmpty(id)
            ? id
            : null;
    }

    /// <summary>Rejects an environment selector that is not a plain name; it is never a path.</summary>
    internal static void ValidateEnvironmentName(string environment)
    {
        // Keep the selector inside BuildConfig; it is a name, never a filesystem path.
        if (string.IsNullOrWhiteSpace(environment) ||
            environment.Any(c => !(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                                 !(c >= '0' && c <= '9') && c != '-' && c != '_'))
            throw new InvalidOperationException("Backend profile environment must contain only letters, digits, '-' or '_'.");
    }

    private static string Host(string key, string value)
    {
        string host = value.Trim();
        if (host.TrimEnd('.').EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(key + " is an unconfigured .invalid placeholder.");
        // An underscore is never valid in a DNS host name, so a token such as CLOUD_TEST_HOST is a
        // placeholder the build must not bake into a player.
        if (host.IndexOf('_') >= 0)
            throw new InvalidOperationException(key + " is an unconfigured placeholder (a host name never contains '_'). " +
                "Set it in BuildConfig/<environment>.local.json, or export " + GatewayHostEnv + " / " + NakamaHostEnv + ".");
        return host;
    }

    private static int Port(string key, string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535)
            throw new InvalidOperationException(key + " must be an integer in 1..65535.");
        return port;
    }

    private static bool Boolean(string key, string value)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "1": case "true": case "yes": case "on": return true;
            case "0": case "false": case "no": case "off": return false;
            default: throw new InvalidOperationException(key + " must be 1/true/yes/on or 0/false/no/off.");
        }
    }

    /// <summary>Command-line flag that selects the BuildConfig environment to bake; wins over <see cref="EnvironmentVariable"/>.</summary>
    public const string EnvironmentFlag = "-backendProfile";

    /// <summary>Environment variable that selects the BuildConfig environment to bake.</summary>
    public const string EnvironmentVariable = "BUILD_BACKEND_PROFILE";

    /// <summary>
    /// True from the end of a successful <see cref="Bake"/> until <see cref="Cleanup"/>. Lets a second
    /// caller (<see cref="BackendProfileBuildHook"/>) see that the profile for this build is already in
    /// place instead of baking it twice.
    /// </summary>
    public static bool IsBaked { get; private set; }

    /// <summary>
    /// The BuildConfig environment to bake and gate on: the <see cref="EnvironmentFlag"/> value when it
    /// is non-empty, else the <see cref="EnvironmentVariable"/> value, else <c>null</c>. An empty or
    /// whitespace-only value counts as absent. Pure: the two readers are injected.
    /// </summary>
    internal static string ResolveEnvironment(Func<string, string> readArg, Func<string, string> env)
    {
        if (readArg == null) throw new ArgumentNullException(nameof(readArg));
        if (env == null) throw new ArgumentNullException(nameof(env));
        string fromFlag = readArg(EnvironmentFlag);
        if (!string.IsNullOrWhiteSpace(fromFlag)) return fromFlag;
        string fromEnv = env(EnvironmentVariable);
        return string.IsNullOrWhiteSpace(fromEnv) ? null : fromEnv;
    }

    /// <summary>Imports the selected BuildConfig environment as a temporary player resource.</summary>
    public static void Bake(string environment)
    {
        ValidateEnvironmentName(environment);

        string configRoot = Path.Combine(Application.dataPath, "../BuildConfig");
        string baseJson = File.ReadAllText(Path.Combine(configRoot, "base.json"));
        string overlayJson = File.ReadAllText(Path.Combine(configRoot, environment + ".json"));
        // Optional and untracked (.gitignore): absent is the normal case, e.g. on CI.
        string localPath = Path.Combine(configRoot, environment + ".local.json");
        bool hasLocal = File.Exists(localPath);
        string localJson = hasLocal ? File.ReadAllText(localPath) : null;
        string statusUrlEnv = Environment.GetEnvironmentVariable(StatusUrlEnv);
        bool statusUrlSupplied = !string.IsNullOrWhiteSpace(statusUrlEnv);
        BackendProfile profile = Compose(baseJson, overlayJson, localJson,
            name => name == StatusUrlEnv ? statusUrlEnv : Environment.GetEnvironmentVariable(name));
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        Merge(fields, BackendProfile.ReadFlatObject(baseJson, "metadata"));
        Merge(fields, BackendProfile.ReadFlatObject(overlayJson, "metadata"));
        if (hasLocal) Merge(fields, BackendProfile.ReadFlatObject(localJson, "metadata"));

        if (!AssetDatabase.IsValidFolder(GeneratedRoot))
            AssetDatabase.CreateFolder("Assets/BuildScripts", "BakedProfile");
        if (!AssetDatabase.IsValidFolder(ResourcesPath))
            AssetDatabase.CreateFolder(GeneratedRoot, "Resources");
        string assetPath = ResourcesPath + "/" + BackendProfile.ResourceName + ".json";
        File.WriteAllText(Path.Combine(Application.dataPath, "../" + assetPath), JsonUtility.ToJson(profile));
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        // Sources only, never values: the hosts are not logged.
        Debug.Log($"[BackendProfileBaker] Environment {environment}; fields set: " +
                  string.Join(", ", fields.Keys.OrderBy(key => key, StringComparer.Ordinal)) +
                  $"; local overlay present: {hasLocal}" +
                  $"; gateway host from env: {!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(GatewayHostEnv))}" +
                  $"; nakama host from env: {!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(NakamaHostEnv))}" +
                  $"; status URL from env: {statusUrlSupplied}" +
                  $"; status URL check: {(statusUrlSupplied ? "passed" : "not run")}" +
                  $"; server key supplied: {!string.IsNullOrEmpty(profile.nakamaServerKey)}" +
                  $"; transport key supplied: {!string.IsNullOrEmpty(profile.transportKey)}" +
                  $"; TLS pin supplied: {!string.IsNullOrEmpty(profile.gatewayTlsPinPem)}");
        IsBaked = true;
    }

    /// <summary>Deletes generated resources and their metadata, including any build-time secrets.</summary>
    public static void Cleanup()
    {
        // Cleared first: even when the delete throws, the profile must not read as baked afterwards.
        IsBaked = false;
        if (Directory.Exists(Path.Combine(Application.dataPath, "../" + GeneratedRoot)) &&
            !AssetDatabase.DeleteAsset(GeneratedRoot))
            throw new InvalidOperationException("Could not remove generated backend profile resources.");
    }
}
