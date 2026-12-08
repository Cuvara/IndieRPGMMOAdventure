using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Scripts.Session;
using UnityEditor;
using UnityEngine;

/// <summary>Build-only backend defaults; generated resources are removed after the build.</summary>
public static class BackendProfileBaker
{
    private const string GeneratedRoot = "Assets/BuildScripts/BakedProfile";
    private const string ResourcesPath = GeneratedRoot + "/Resources";

    /// <summary>Combines metadata without accessing files or the process environment.</summary>
    public static BackendProfile Compose(string baseJson, string overlayJson, Func<string, string> env)
    {
        if (env == null) throw new ArgumentNullException(nameof(env));
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        Merge(values, BackendProfile.ReadFlatObject(baseJson, "metadata"));
        var overlay = BackendProfile.ReadFlatObject(overlayJson, "metadata");
        if (overlay == null || !overlay.Keys.Any(key => key.StartsWith("backend.", StringComparison.Ordinal)))
            throw new InvalidOperationException("Backend profile overlay must contain backend.* metadata.");
        Merge(values, overlay);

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

        profile.nakamaServerKey = env("CUVARA_BUILD_NAKAMA_KEY");
        profile.transportKey = env("CUVARA_BUILD_TRANSPORT_KEY");
        return profile;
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
                default:
                    if (pair.Key.StartsWith("backend.", StringComparison.Ordinal))
                        throw new InvalidOperationException("Unknown backend metadata key: " + pair.Key);
                    break;
            }
        }
    }

    private static string Host(string key, string value)
    {
        string host = value.Trim();
        if (host.TrimEnd('.').EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(key + " is an unconfigured .invalid placeholder.");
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

    /// <summary>Imports the selected BuildConfig environment as a temporary player resource.</summary>
    public static void Bake(string environment)
    {
        // Keep the selector inside BuildConfig; it is a name, never a filesystem path.
        if (string.IsNullOrWhiteSpace(environment) ||
            environment.Any(c => !(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                                 !(c >= '0' && c <= '9') && c != '-' && c != '_'))
            throw new InvalidOperationException("Backend profile environment must contain only letters, digits, '-' or '_'.");

        string configRoot = Path.Combine(Application.dataPath, "../BuildConfig");
        string baseJson = File.ReadAllText(Path.Combine(configRoot, "base.json"));
        string overlayJson = File.ReadAllText(Path.Combine(configRoot, environment + ".json"));
        BackendProfile profile = Compose(baseJson, overlayJson, Environment.GetEnvironmentVariable);
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        Merge(fields, BackendProfile.ReadFlatObject(baseJson, "metadata"));
        Merge(fields, BackendProfile.ReadFlatObject(overlayJson, "metadata"));

        if (!AssetDatabase.IsValidFolder(GeneratedRoot))
            AssetDatabase.CreateFolder("Assets/BuildScripts", "BakedProfile");
        if (!AssetDatabase.IsValidFolder(ResourcesPath))
            AssetDatabase.CreateFolder(GeneratedRoot, "Resources");
        string assetPath = ResourcesPath + "/" + BackendProfile.ResourceName + ".json";
        File.WriteAllText(Path.Combine(Application.dataPath, "../" + assetPath), JsonUtility.ToJson(profile));
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"[BackendProfileBaker] Environment {environment}; fields set: " +
                  string.Join(", ", fields.Keys.OrderBy(key => key, StringComparer.Ordinal)) +
                  $"; server key supplied: {!string.IsNullOrEmpty(profile.nakamaServerKey)}" +
                  $"; transport key supplied: {!string.IsNullOrEmpty(profile.transportKey)}");
    }

    /// <summary>Deletes generated resources and their metadata, including any build-time secrets.</summary>
    public static void Cleanup()
    {
        if (Directory.Exists(Path.Combine(Application.dataPath, "../" + GeneratedRoot)) &&
            !AssetDatabase.DeleteAsset(GeneratedRoot))
            throw new InvalidOperationException("Could not remove generated backend profile resources.");
    }
}
