using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace Cuvara.ContentBuild
{
    public sealed class ContentBuildOptions
    {
        public string Game, Version, Mode, StatePath, LoadUrl, Output;

        public static ContentBuildOptions Parse(string[] args, Func<string, string> environment)
        {
            string Read(string flag, string variable, string fallback = null)
            {
                for (var i = 0; i < args.Length; i++)
                    if (args[i] == flag)
                    {
                        if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                            throw new ArgumentException("Missing value for " + flag);
                        return args[i + 1];
                    }
                return environment(variable) ?? fallback;
            }
            string Required(string value, string flag)
            {
                if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Missing required " + flag);
                return value;
            }
            var options = new ContentBuildOptions
            {
                Game = Required(Read("-contentGame", "CONTENT_GAME"), "-contentGame / CONTENT_GAME"),
                Version = Required(Read("-contentVersion", "CONTENT_VERSION"), "-contentVersion / CONTENT_VERSION"),
                Mode = Read("-contentMode", "CONTENT_MODE", "new"),
                StatePath = Read("-contentStatePath", "CONTENT_STATE_PATH"),
                LoadUrl = Required(Read("-contentLoadUrl", "CONTENT_LOAD_URL"), "-contentLoadUrl / CONTENT_LOAD_URL"),
                Output = Required(Read("-contentOutput", "CONTENT_OUTPUT"), "-contentOutput / CONTENT_OUTPUT")
            };
            ContentManifestWriter.ValidateIdentity(options.Game, options.Version);
            if (options.Mode != "new" && options.Mode != "update") throw new ArgumentException("-contentMode must be new or update.");
            if (options.Mode == "update") Required(options.StatePath, "-contentStatePath / CONTENT_STATE_PATH for update");
            return options;
        }
    }

    public static class ContentBuildRunner
    {
        private const string Guide = " HUMAN_REQUIRED Editor step: see docs/ECONOMY.md (Remote Addressables).";
        private const string StateFile = "addressables_content_state.bin";

        public static void Run()
        {
            try
            {
                Build(ContentBuildOptions.Parse(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable));
                Debug.Log("[ContentBuild] Build succeeded.");
                ExitWithWatchdog(0);
            }
            catch (Exception error)
            {
                Debug.LogError("[ContentBuild] " + error.Message);
                ExitWithWatchdog(1);
            }
        }

        private static void Build(ContentBuildOptions options)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) throw new InvalidOperationException("Missing AddressableAssetSettings." + Guide);
            if (!settings.BuildRemoteCatalog) throw new InvalidOperationException("Missing Build Remote Catalog." + Guide);
            var group = settings.FindGroup("RemoteVisuals");
            if (group == null) throw new InvalidOperationException("Missing RemoteVisuals group." + Guide);
            var schema = group.GetSchema<BundledAssetGroupSchema>();
            if (schema == null || schema.BuildPath.GetName(settings) != AddressableAssetSettings.kRemoteBuildPath || schema.LoadPath.GetName(settings) != AddressableAssetSettings.kRemoteLoadPath)
                throw new InvalidOperationException("RemoteVisuals must use RemoteBuildPath and RemoteLoadPath." + Guide);
            if (settings.RemoteCatalogBuildPath.GetName(settings) != AddressableAssetSettings.kRemoteBuildPath || settings.RemoteCatalogLoadPath.GetName(settings) != AddressableAssetSettings.kRemoteLoadPath)
                throw new InvalidOperationException("Remote catalog must use RemoteBuildPath and RemoteLoadPath." + Guide);
            var entries = new List<(string key, IEnumerable<string> labels)>(ContentManifestAdapter.Collect(settings));
            if (!entries.Exists(entry => entry.key == "visual-placeholder")) throw new InvalidOperationException("Missing visual-placeholder key." + Guide);
            var manifest = ContentManifestWriter.Write(options.Game, options.Version, entries);
            if (options.Mode == "update")
                using (File.Open(options.StatePath, FileMode.Open, FileAccess.Read, FileShare.Read)) { }

            var targetDir = Path.GetFullPath(Path.Combine(options.Output, EditorUserBuildSettings.activeBuildTarget.ToString())).Replace('\\', '/');
            Directory.CreateDirectory(targetDir);
            var profiles = settings.profileSettings;
            var profile = settings.activeProfileId;
            var buildName = AddressableAssetSettings.kRemoteBuildPath;
            var loadName = AddressableAssetSettings.kRemoteLoadPath;
            var oldBuild = profiles.GetValueByName(profile, buildName);
            var oldLoad = profiles.GetValueByName(profile, loadName);
            if (oldBuild == null || oldLoad == null) throw new InvalidOperationException("Missing RemoteBuildPath or RemoteLoadPath profile variables." + Guide);
            try
            {
                profiles.SetValue(profile, buildName, targetDir);
                profiles.SetValue(profile, loadName, options.LoadUrl.TrimEnd('/'));
                AddressablesPlayerBuildResult result;
                if (options.Mode == "new") AddressableAssetSettings.BuildPlayerContent(out result);
                else result = ContentUpdateScript.BuildContentUpdate(settings, options.StatePath);
                if (result == null || !string.IsNullOrEmpty(result.Error)) throw new InvalidOperationException("Addressables build failed: " + (result == null ? "no result" : result.Error));
                // Addressables 2.8 only generates state for a full build. Updates continue to use the original baseline.
                var state = options.Mode == "new" ? result.ContentStateFilePath : options.StatePath;
                if (string.IsNullOrEmpty(state) || !File.Exists(state)) throw new InvalidOperationException("Addressables did not produce a readable content state file.");
                var destination = Path.Combine(targetDir, StateFile);
                if (!string.Equals(Path.GetFullPath(state), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) File.Copy(state, destination, true);
                File.WriteAllText(Path.Combine(Path.GetFullPath(options.Output), "manifest.json"), manifest, new UTF8Encoding(false));
            }
            finally
            {
                profiles.SetValue(profile, buildName, oldBuild);
                profiles.SetValue(profile, loadName, oldLoad);
            }
        }

        private static void ExitWithWatchdog(int code)
        {
            var watchdog = new Thread(() =>
            {
                Thread.Sleep(30000);
                Debug.LogWarning("[ContentBuild] Editor exit stalled; forcing exit with code " + code);
                Thread.Sleep(2000);
                try { LibcExit(code); }
                catch (Exception) { System.Diagnostics.Process.GetCurrentProcess().Kill(); }
            }) { IsBackground = true, Name = "ContentBuild exit watchdog" };
            watchdog.Start();
            EditorApplication.Exit(code);
        }

        [DllImport("libc", EntryPoint = "_exit")]
        private static extern void LibcExit(int code);
    }
}
