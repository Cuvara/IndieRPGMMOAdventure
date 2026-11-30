namespace Tests.Editor.Economy.Di
{
    using System;
    using System.Globalization;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.UI.Shop;
    using UnityEngine;
    using UnityEngine.TestTools;
    using Scripts.Gameplay.Content;

    public sealed class ConfiguredVendorPointSourceTests
    {
        [Test]
        public void NoFlag_ExposesNoVendorPoints()
        {
            var source = new ConfiguredVendorPointSource(
                ConfiguredVendorPointSource.Parse(new[] { "-cuvara-map", "dev_arena" }), () => "dev_arena");
            Assert.That(source.Points, Is.Empty);
        }

        [Test]
        public void RepeatedFlags_SelectOnlyTheCurrentMap_AndUseWireAxesForProximity()
        {
            var map = "dev_arena";
            var source = new ConfiguredVendorPointSource(ConfiguredVendorPointSource.Parse(new[]
            {
                ConfiguredVendorPointSource.Flag, "dev_arena,dev_vendor,general_store,1,-10,0",
                ConfiguredVendorPointSource.Flag, "other,same_point,other_store,1,-10,0",
                ConfiguredVendorPointSource.Flag, "dev_arena,second,far_store,50,50,2",
            }), () => map);
            var proximity = new VendorProximity(source);
            Assert.That(source.Points.Count, Is.EqualTo(2));
            Assert.That(proximity.VendorAt(new Vector3(1, -10, 0)), Is.EqualTo("general_store"));
            Assert.That(proximity.VendorAt(new Vector3(1, 0, -10)), Is.Null);
            map = "other";
            Assert.That(source.Points.Count, Is.EqualTo(1));
            Assert.That(proximity.VendorAt(new Vector3(1, -10, 0)), Is.EqualTo("other_store"));
            map = "not_configured";
            Assert.That(source.Points, Is.Empty);
        }

        [Test]
        public void Coordinates_UseInvariantCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var source = new ConfiguredVendorPointSource(ConfiguredVendorPointSource.Parse(new[]
                {
                    ConfiguredVendorPointSource.Flag, "map,point,vendor,1.5,-10.25,0.5",
                }), () => "map");
                Assert.That(source.Points[0].X, Is.EqualTo(1.5f));
                Assert.That(source.Points[0].Y, Is.EqualTo(-10.25f));
                Assert.That(source.Points[0].Z, Is.EqualTo(0.5f));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        [TestCase("map,point,vendor,NaN,0,0")]
        [TestCase("map,point,vendor,Infinity,0,0")]
        [TestCase("map,point,vendor,1e100,0,0")]
        [TestCase("map,point,vendor,bad,0,0")]
        [TestCase("map,point,vendor,1,2")]
        [TestCase(",point,vendor,1,2,3")]
        [TestCase("map,,vendor,1,2,3")]
        [TestCase("map,point,,1,2,3")]
        public void InvalidPoint_IsLoggedAndSkipped(string value)
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("-cuvara-vendor-point"));
            System.Collections.Generic.IReadOnlyDictionary<string, System.Collections.Generic.IReadOnlyList<Shared.GameLogic.Content.VendorPoint>> maps = null;
            Assert.DoesNotThrow(() => maps = ConfiguredVendorPointSource.Parse(new[]
            {
                ConfiguredVendorPointSource.Flag, value,
                ConfiguredVendorPointSource.Flag, "valid_map,valid_point,valid_vendor,1,2,3",
            }));
            Assert.That(maps.Count, Is.EqualTo(1));
            Assert.That(maps.ContainsKey("map"), Is.False);
            Assert.That(maps["valid_map"].Count, Is.EqualTo(1));
            Assert.That(maps["valid_map"][0].Id, Is.EqualTo("valid_point"));
            Assert.That(maps["valid_map"][0].VendorId, Is.EqualTo("valid_vendor"));
        }

        [TestCase]
        public void MissingValue_IsLoggedAndSkipped()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("-cuvara-vendor-point"));
            System.Collections.Generic.IReadOnlyDictionary<string, System.Collections.Generic.IReadOnlyList<Shared.GameLogic.Content.VendorPoint>> maps = null;
            Assert.DoesNotThrow(() => maps = ConfiguredVendorPointSource.Parse(new[]
            {
                ConfiguredVendorPointSource.Flag, "valid_map,valid_point,valid_vendor,1,2,3",
                ConfiguredVendorPointSource.Flag,
            }));
            Assert.That(maps.Count, Is.EqualTo(1));
            Assert.That(maps["valid_map"].Count, Is.EqualTo(1));
            Assert.That(maps["valid_map"][0].VendorId, Is.EqualTo("valid_vendor"));
        }

        [TestCase]
        public void DuplicatePointIdWithinOneMap_IsLoggedAndFirstPointKept()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("-cuvara-vendor-point"));
            ConfiguredVendorPointSource source = null;
            Assert.DoesNotThrow(() => source = new ConfiguredVendorPointSource(
                ConfiguredVendorPointSource.Parse(new[]
                {
                    ConfiguredVendorPointSource.Flag, "map,point,vendor,1,2,3",
                    ConfiguredVendorPointSource.Flag, "map,point,other_vendor,4,5,6",
                }), () => "map"));
            Assert.That(source.Points.Count, Is.EqualTo(1));
            Assert.That(source.Points[0].Id, Is.EqualTo("point"));
            Assert.That(source.Points[0].VendorId, Is.EqualTo("vendor"));
            Assert.That(source.Points[0].X, Is.EqualTo(1f));
        }

        [Test]
        public void ContentPoints_AreFilteredAndFlagsOverrideByMap()
        {
            const string json = "{\"vendor_points\":[{\"map_id\":\"a\",\"id\":\"p\",\"vendor_id\":\"content\",\"position\":{\"x\":0,\"y\":0,\"z\":0},\"interaction_radius\":5},{\"map_id\":\"b\",\"id\":\"q\",\"vendor_id\":\"other\",\"position\":{\"x\":0,\"y\":0,\"z\":0},\"interaction_radius\":2}]}";
            Assert.That(GameContentCatalog.TryParse(json, "h", out var catalog, out var error), Is.True, error);
            var content = new GameContentService(); content.Adopt(catalog);
            var map = "a";
            var source = new ConfiguredVendorPointSource(ConfiguredVendorPointSource.Parse(new[] {
                ConfiguredVendorPointSource.Flag, "b,override,dev,0,0,0" }), () => map, content);
            Assert.That(source.Points[0].VendorId, Is.EqualTo("content"));
            var proximity = new VendorProximity(source);
            Assert.That(proximity.VendorAt(new Vector3(4, 0, 0)), Is.EqualTo("content"));
            Assert.That(proximity.VendorAt(new Vector3(6, 0, 0)), Is.Null);
            map = "b";
            Assert.That(source.Points.Count, Is.EqualTo(1));
            Assert.That(source.Points[0].VendorId, Is.EqualTo("dev"));
            map = "c"; Assert.That(source.Points, Is.Empty);
        }

        [Test]
        public void MalformedFlag_IsLoggedAndValidFlagsStillApply()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("-cuvara-vendor-point"));
            var maps = ConfiguredVendorPointSource.Parse(new[] { ConfiguredVendorPointSource.Flag, "bad",
                ConfiguredVendorPointSource.Flag, "map,point,vendor,1,2,3" });
            var source = new ConfiguredVendorPointSource(maps, () => "map");
            Assert.That(source.Points.Count, Is.EqualTo(1));
            Assert.That(source.Points[0].VendorId, Is.EqualTo("vendor"));
        }
    }
}
