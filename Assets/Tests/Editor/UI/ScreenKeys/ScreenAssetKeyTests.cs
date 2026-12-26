namespace Tests.Editor.UI.ScreenKeys
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using Cuvara.UIToolkit.View;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UIElements;

    public sealed class ScreenAssetKeyTests
    {
        [Test]
        public void EveryViewAssetKey_ResolvesToAnAddressableOrResourcesLayout()
        {
            // Include the account entry layout as well as every registered screen/popup.
            // Reflecting the views also covers new registrations in other installers.
            var keys = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => assembly.GetName().Name.StartsWith("NDC.Scripts.", StringComparison.Ordinal))
                .SelectMany(assembly => assembly.GetTypes())
                .Where(IsBindableView)
                .Select(type => type.GetField("AssetKey", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(field => field != null && field.IsLiteral && !field.IsInitOnly && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .ToHashSet(StringComparer.Ordinal);

            var knownKeys = new[]
            {
                "Shop", "Login", "SecureAccount", "AccountEntry", "RecoverAccount",
                "CharacterPicker", "Inventory", "Party", "Social/SocialChat",
                "Social/SocialFriends", "Social/SocialGuild", "Social/Matchmaking", "Social/ReportPlayer"
            };
            Assert.That(keys, Is.Not.Empty, "No client view keys were discovered.");
            Assert.That(keys.Count, Is.GreaterThanOrEqualTo(knownKeys.Length));
            Assert.That(keys, Is.SupersetOf(knownKeys), "Discovery must include all known screen and popup layouts.");

            var addresses = ReadAddressableEntries();
            Assert.That(addresses.ContainsKey("Login"), Is.True, "Addressables YAML parser control: Login must be found.");
            Assert.That(addresses["Login"].Any(guid => LoadLayout(guid) != null), Is.True,
                "Addressables YAML parser control: Login must map to an existing UXML.");

            foreach (var key in keys.OrderBy(key => key, StringComparer.Ordinal))
            {
                var addressableExists = addresses.TryGetValue(key, out var guids) && guids.Any(guid => LoadLayout(guid) != null);
                Assert.That(addressableExists || Resources.Load<VisualTreeAsset>(key) != null, Is.True,
                    $"Screen key '{key}' has neither an Addressables UXML nor a Resources UXML.");
            }
        }

        private static bool IsBindableView(Type type)
        {
            for (var parent = type.BaseType; parent != null; parent = parent.BaseType)
                if (parent.IsGenericType && parent.GetGenericTypeDefinition() == typeof(BaseBindableView<>))
                    return true;
            return false;
        }

        private static VisualTreeAsset LoadLayout(string guid)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
        }

        private static Dictionary<string, List<string>> ReadAddressableEntries()
        {
            // Avoid a dependency on Unity.Addressables.Editor in NDC.Tests.Editor.
            var entries = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var pair = new Regex(@"^[ \t]*-[ \t]+m_GUID:[ \t]*([0-9a-fA-F]{32})[ \t]*\r?\n[ \t]+m_Address:[ \t]*([^\r\n]+)",
                RegexOptions.Multiline);
            var groups = Path.Combine(Application.dataPath, "AddressableAssetsData", "AssetGroups");
            foreach (var file in Directory.GetFiles(groups, "*.asset"))
            foreach (Match match in pair.Matches(File.ReadAllText(file)))
            {
                var address = match.Groups[2].Value.Trim().Trim('"', '\'');
                if (!entries.TryGetValue(address, out var guids))
                    entries[address] = guids = new List<string>();
                guids.Add(match.Groups[1].Value);
            }
            return entries;
        }
    }
}
