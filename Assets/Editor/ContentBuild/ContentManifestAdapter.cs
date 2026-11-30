using System.Collections.Generic;
using UnityEditor.AddressableAssets.Settings;

namespace Cuvara.ContentBuild
{
    public static class ContentManifestAdapter
    {
        public static IEnumerable<(string key, IEnumerable<string> labels)> Collect(AddressableAssetSettings settings)
        {
            foreach (var group in settings.groups)
            {
                if (group == null) continue;
                var entries = new List<AddressableAssetEntry>();
                group.GatherAllAssets(entries, true, true, true);
                foreach (var entry in entries)
                    yield return (entry.address, entry.labels);
            }
        }
    }
}
