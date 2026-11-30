namespace Cuvara.Maintenance
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Re-serializes named assets through the Editor, so a Unity upgrade's new serialized
    /// format (for example the URP asset's <c>k_AssetVersion</c> bump) is written by Unity
    /// itself instead of by hand.
    /// </summary>
    /// <remarks>
    /// Batchmode entry point:
    /// <code>
    /// Unity.exe -quit -batchmode -nographics -projectPath &lt;project&gt;
    ///   -executeMethod Cuvara.Maintenance.AssetReserializer.Reserialize
    ///   -reserializePaths "Assets/Settings/Mobile_RPAsset.asset;Assets/Settings/PC_RPAsset.asset"
    ///   -logFile &lt;log&gt;
    /// </code>
    /// Only the listed paths are touched. A path that does not name an existing asset is a hard
    /// error (exit code 1), never a silent skip, so a typo cannot pass as "nothing to upgrade".
    /// </remarks>
    public static class AssetReserializer
    {
        private const string PathsArgument = "-reserializePaths";

        public static void Reserialize()
        {
            try
            {
                var paths = ParsePaths(Environment.GetCommandLineArgs());
                ReserializePaths(paths);
            }
            catch (Exception e)
            {
                Debug.LogError($"[AssetReserializer] FAILED: {e.Message}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>Re-serializes exactly <paramref name="paths"/>; each must be an existing asset.</summary>
        public static void ReserializePaths(IReadOnlyList<string> paths)
        {
            if (paths == null || paths.Count == 0)
                throw new ArgumentException($"no asset paths given; pass {PathsArgument} \"Assets/a.asset;Assets/b.asset\"");

            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets)))
                    throw new FileNotFoundException($"not an existing asset: '{path}'");
            }

            AssetDatabase.ForceReserializeAssets(paths, ForceReserializeAssetsOptions.ReserializeAssets);
            AssetDatabase.SaveAssets();
            foreach (var path in paths) Debug.Log($"[AssetReserializer] reserialized {path}");
        }

        internal static List<string> ParsePaths(string[] args)
        {
            var result = new List<string>();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], PathsArgument, StringComparison.Ordinal)) continue;
                foreach (var part in args[i + 1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = part.Trim().Replace('\\', '/');
                    if (trimmed.Length > 0 && !result.Contains(trimmed)) result.Add(trimmed);
                }
            }
            return result;
        }
    }
}
