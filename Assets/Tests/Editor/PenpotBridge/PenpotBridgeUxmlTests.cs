namespace Tests.Editor.PenpotBridge
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// Guards the Penpot bridge output under Assets/UI/PenpotTest: every screen's UXML loads and clones, the
    /// elements its generated bindings require exist with the expected type, and every USS / sprite / font
    /// the screen references resolves. The generated *.bindings.g.cs sit in Assembly-CSharp, which this test
    /// assembly cannot reference, so they are read as text.
    /// </summary>
    public sealed class PenpotBridgeUxmlTests
    {
        const string Root = "Assets/UI/PenpotTest";

        static readonly string[] Screens =
        {
            "MainMenu", "UseConfirm", "Inventory", "KitchenSinkSupported", "CrossfadeDemo",
        };

        static readonly Regex StyleSrc = new Regex("<Style\\s+src=\"([^\"]+)\"", RegexOptions.Compiled);
        static readonly Regex RequirePair = new Regex("Require<(\\w+)>\\(root,\\s*\"([^\"]+)\"\\)", RegexOptions.Compiled);
        static readonly Regex UssUrl = new Regex("url\\(\\s*\"([^\"]+)\"\\s*\\)", RegexOptions.Compiled);

        [Test]
        public void PenpotTestFolder_HasExactlyTheCoveredScreens()
        {
            var folders = AssetDatabase.GetSubFolders(Root)
                .Select(Path.GetFileName)
                .Where(n => AssetDatabase.FindAssets("t:VisualTreeAsset " + n, new[] { Root + "/" + n })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Any(p => p == Root + "/" + n + "/" + n + ".uxml"))
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();
            CollectionAssert.AreEqual(Screens.OrderBy(n => n, StringComparer.Ordinal).ToArray(), folders,
                "A Penpot screen folder was added or removed: add or remove its TestCase in this fixture.");
        }

        [TestCase("MainMenu")]
        [TestCase("UseConfirm")]
        [TestCase("Inventory")]
        [TestCase("KitchenSinkSupported")]
        [TestCase("CrossfadeDemo")]
        public void Screen_BindingElementsExist_AndResourcesResolve(string screen)
        {
            var uxmlPath = $"{Root}/{screen}/{screen}.uxml";
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            Assert.That(tree, Is.Not.Null, uxmlPath + " does not load as VisualTreeAsset");

            var root = new VisualElement();
            tree.CloneTree(root);
            Assert.That(root.childCount, Is.GreaterThan(0), uxmlPath + " cloned into an empty tree");

            // Elements the generated bindings require.
            var bindingsPath = $"{Root}/{screen}/{screen}.bindings.g.cs";
            var pairs = RequirePair.Matches(File.ReadAllText(AbsolutePath(bindingsPath)))
                .Cast<Match>().Select(m => (type: m.Groups[1].Value, name: m.Groups[2].Value)).ToList();
            Assert.That(pairs, Is.Not.Empty, bindingsPath + " has no Require<T>(root, \"Name\") call");
            foreach (var (typeName, name) in pairs)
            {
                var type = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements." + typeName);
                Assert.That(type, Is.Not.Null, $"{bindingsPath}: unknown element type {typeName}");
                var element = root.Q(name);
                Assert.That(element, Is.Not.Null, $"{uxmlPath} has no element named '{name}'");
                Assert.That(type.IsInstanceOfType(element),
                    $"{uxmlPath}: '{name}' is {element.GetType().Name}, bindings require {typeName}");
            }

            // Stylesheets of the UXML.
            Assert.That(tree.stylesheets.Any(s => s == null), Is.False, uxmlPath + " has a null stylesheet entry");
            var uxmlDir = Path.GetDirectoryName(uxmlPath).Replace('\\', '/');
            var styles = StyleSrc.Matches(File.ReadAllText(AbsolutePath(uxmlPath)))
                .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.That(styles, Is.Not.Empty, uxmlPath + " references no <Style src>");
            var resolvedUss = new List<string>();
            foreach (var src in styles)
            {
                var ussPath = Combine(uxmlDir, src);
                Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>(ussPath), Is.Not.Null,
                    $"{uxmlPath}: <Style src=\"{src}\"> does not resolve ({ussPath})");
                resolvedUss.Add(ussPath);
            }

            // url(...) of every referenced USS: sprites, textures, font assets.
            foreach (var ussPath in resolvedUss)
            {
                var ussDir = Path.GetDirectoryName(ussPath).Replace('\\', '/');
                foreach (Match m in UssUrl.Matches(File.ReadAllText(AbsolutePath(ussPath))))
                {
                    var url = m.Groups[1].Value;
                    var target = ResolveUrl(ussDir, url);
                    if (target == null)
                        continue; // not an asset reference (data / resource scheme)
                    Assert.That(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(target), Is.Not.Null,
                        $"{ussPath}: url(\"{url}\") does not resolve ({target})");
                }
            }
        }

        static string ResolveUrl(string ussDir, string url)
        {
            const string project = "project://database/";
            if (url.StartsWith(project, StringComparison.Ordinal))
            {
                var path = url.Substring(project.Length);
                var q = path.IndexOf('?');
                if (q >= 0)
                    path = path.Substring(0, q);
                return Uri.UnescapeDataString(path);
            }
            if (url.Contains("://"))
                return null;
            return Combine(ussDir, url);
        }

        static string Combine(string dir, string relative)
        {
            var parts = new List<string>(dir.Split('/'));
            foreach (var seg in relative.Replace('\\', '/').Split('/'))
            {
                if (seg == "..")
                    parts.RemoveAt(parts.Count - 1);
                else if (seg != "." && seg.Length > 0)
                    parts.Add(seg);
            }
            return string.Join("/", parts);
        }

        static string AbsolutePath(string assetPath)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        }
    }
}
