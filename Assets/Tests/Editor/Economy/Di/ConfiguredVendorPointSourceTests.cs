namespace Tests.Editor.Economy.Di
{
    using System;
    using System.Globalization;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.UI.Shop;
    using UnityEngine;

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
        public void InvalidPoint_IsRejected(string value)
        {
            Assert.Throws<FormatException>(() => ConfiguredVendorPointSource.Parse(
                new[] { ConfiguredVendorPointSource.Flag, value }));
        }

        [Test]
        public void MissingValue_IsRejected()
        {
            Assert.Throws<FormatException>(() => ConfiguredVendorPointSource.Parse(
                new[] { ConfiguredVendorPointSource.Flag }));
        }

        [Test]
        public void DuplicatePointIdWithinOneMap_IsRejected()
        {
            Assert.Throws<FormatException>(() => ConfiguredVendorPointSource.Parse(new[]
            {
                ConfiguredVendorPointSource.Flag, "map,point,vendor,1,2,3",
                ConfiguredVendorPointSource.Flag, "map,point,other_vendor,4,5,6",
            }));
        }
    }
}
