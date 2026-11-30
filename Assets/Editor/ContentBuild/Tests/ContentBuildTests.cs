using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Cuvara.ContentBuild.Tests
{
    public class ContentBuildManifestTests
    {
        private static (string, IEnumerable<string>) Entry(string key, params string[] labels) => (key, labels);
        private static string Write(params (string, IEnumerable<string>)[] entries) => ContentManifestWriter.Write("cuvara", "v1", entries);

        [Test]
        public void GoldenJsonAndMergedLabels()
        {
            Assert.AreEqual("{\"schema\":\"cuvara.addressables-manifest/1\",\"game\":\"cuvara\",\"contentVersion\":\"v1\",\"keys\":[{\"key\":\"items/potion\",\"labels\":[\"consumable\",\"item\"]}]}\n",
                Write(Entry("items/potion", "item"), Entry("items/potion", "consumable", "item")));
        }

        [Test]
        public void OrdinalOrderingStableBytesAndEmptyAddresses()
        {
            var a = Write(Entry("z", "z", "A", "a"), Entry("A"), Entry(" "), Entry(null));
            var b = Write(Entry("A"), Entry("z", "a", "z", "A"));
            CollectionAssert.AreEqual(new UTF8Encoding(false).GetBytes(a), new UTF8Encoding(false).GetBytes(b));
            StringAssert.Contains("\"key\":\"A\",\"labels\":[]},{\"key\":\"z\",\"labels\":[\"A\",\"a\",\"z\"]", a);
        }

        [Test]
        public void EscapesJsonAndPreservesUnicode()
        {
            var json = Write(Entry("\"\\\n\t\u0001é", "雪"));
            StringAssert.Contains("\"key\":\"\\\"\\\\\\n\\t\\u0001é\"", json);
            StringAssert.Contains("雪", json);
        }

        [TestCase("a", "v")]
        [TestCase("Ab", "v")]
        [TestCase("a--b", "v")]
        [TestCase("ab", "")]
        [TestCase("ab", "..")]
        [TestCase("ab", "v/x")]
        public void InvalidIdentityFails(string game, string version) =>
            Assert.Throws<ArgumentException>(() => ContentManifestWriter.Write(game, version, Array.Empty<(string, IEnumerable<string>)>()));

        [Test]
        public void LimitsAreEnforced()
        {
            Assert.Throws<ArgumentException>(() => ContentManifestWriter.Write(new string('a', 65), "v", Array.Empty<(string, IEnumerable<string>)>()));
            Assert.Throws<ArgumentException>(() => ContentManifestWriter.Write("ab", new string('v', 129), Array.Empty<(string, IEnumerable<string>)>()));
            Assert.Throws<ArgumentException>(() => Write(Entry(new string('x', 257))));
            Assert.Throws<ArgumentException>(() => Write(Entry("x", new string('l', 257))));
            Assert.Throws<ArgumentException>(() => Write(Entry("x", Enumerable.Range(0, 101).Select(i => i.ToString()).ToArray())));
            Assert.Throws<ArgumentException>(() => ContentManifestWriter.Write("ab", "v", Enumerable.Range(0, 20001).Select(i => Entry(i.ToString()))));
            Assert.Throws<ArgumentException>(() => ContentManifestWriter.Write("ab", "v", Enumerable.Range(0, 5000).Select(i => Entry(i.ToString() + new string('x', 220)))));
        }
    }

    public class ContentBuildOptionsTests
    {
        private static readonly string[] Required = { "-contentGame", "cuvara", "-contentVersion", "v1", "-contentLoadUrl", "https://example.test/x", "-contentOutput", "output" };
        [Test]
        public void ArgumentsTakePriorityAndModeDefaultsToNew()
        {
            var result = ContentBuildOptions.Parse(Required, key => key == "CONTENT_GAME" ? "fallback" : null);
            Assert.AreEqual("new", result.Mode);
            Assert.AreEqual("cuvara", result.Game);
        }
        [Test]
        public void EnvironmentFallbackAndDefaultMode()
        {
            var values = new Dictionary<string, string> { ["CONTENT_GAME"] = "cuvara", ["CONTENT_VERSION"] = "v1", ["CONTENT_LOAD_URL"] = "url", ["CONTENT_OUTPUT"] = "output" };
            var result = ContentBuildOptions.Parse(Array.Empty<string>(), key => values.TryGetValue(key, out var value) ? value : null);
            Assert.AreEqual("new", result.Mode);
            Assert.AreEqual("cuvara", result.Game);
        }
        [Test]
        public void MissingRequiredAndUpdateStateFail()
        {
            Assert.Throws<ArgumentException>(() => ContentBuildOptions.Parse(Array.Empty<string>(), _ => null));
            Assert.Throws<ArgumentException>(() => ContentBuildOptions.Parse(Required.Concat(new[] { "-contentMode", "update" }).ToArray(), _ => null));
            Assert.Throws<ArgumentException>(() => ContentBuildOptions.Parse(new[] { "-contentGame" }, _ => null));
        }
    }
}

