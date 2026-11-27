namespace Scripts.DI
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Globalization;
    using Scripts.UI.Shop;
    using Scripts.Gameplay.Content;
    using UnityEngine;
    using Shared.GameLogic.Content;

    /// <summary>
    /// Content vendor locations for the current map. Repeat
    /// -cuvara-vendor-point map_id,point_id,vendor_id,x,y,z (wire axes, invariant numbers).
    /// Flag points replace all content points for each map named by a valid flag.
    /// Points from another map are never offered after a portal transfer.
    /// </summary>
    public sealed class ConfiguredVendorPointSource : IVendorPointSource, IVendorPointRadiusSource
    {
        public const string Flag = "-cuvara-vendor-point";
        private readonly IReadOnlyDictionary<string, IReadOnlyList<VendorPoint>> maps;
        private readonly Func<string> currentMap;
        private readonly GameContentService content;
        private GameContentCatalog cachedCatalog;
        private string cachedMap;
        private IReadOnlyList<VendorPoint> cachedPoints = Array.Empty<VendorPoint>();

        public ConfiguredVendorPointSource(
            IReadOnlyDictionary<string, IReadOnlyList<VendorPoint>> maps, Func<string> currentMap, GameContentService content = null)
        {
            this.maps = maps;
            this.content = content;
            this.currentMap = currentMap ?? throw new ArgumentNullException(nameof(currentMap));
        }

        public IReadOnlyList<VendorPoint> Points
        {
            get
            {
                var map = this.currentMap();
                if (this.maps != null && map != null && this.maps.TryGetValue(map, out var points)) return points;
                var catalog = this.content?.Catalog;
                if (!ReferenceEquals(catalog, this.cachedCatalog) || map != this.cachedMap)
                {
                    this.cachedCatalog = catalog;
                    this.cachedMap = map;
                    List<VendorPoint> result = null;
                    if (map != null && catalog != null)
                        foreach (var point in catalog.VendorPoints)
                            if (point.MapId == map) (result ??= new List<VendorPoint>()).Add(point.Point);
                    this.cachedPoints = result != null ? (IReadOnlyList<VendorPoint>)result.AsReadOnly() : Array.Empty<VendorPoint>();
                }
                return this.cachedPoints;
            }
        }

        public float RadiusFor(VendorPoint point)
        {
            var map = this.currentMap();
            if (map != null && this.maps != null && this.maps.ContainsKey(map)) return VendorProximity.PickupRange;
            if (this.content != null)
                foreach (var info in this.content.Catalog.VendorPoints)
                    if (info.MapId == map && ReferenceEquals(info.Point, point)) return info.InteractionRadius;
            return VendorProximity.PickupRange;
        }

        public static IReadOnlyDictionary<string, IReadOnlyList<VendorPoint>> Parse(string[] args)
        {
            var maps = new Dictionary<string, List<VendorPoint>>(StringComparer.Ordinal);
            args ??= Array.Empty<string>();
            for (var i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], Flag, StringComparison.Ordinal)) continue;
                if (i + 1 >= args.Length || args[i + 1] == Flag)
                {
                    Debug.LogError(InvalidPoint().Message);
                    continue;
                }
                i++;
                var fields = args[i].Split(',');
                if (fields.Length != 6) { Debug.LogError(InvalidPoint().Message); continue; }
                for (var field = 0; field < fields.Length; field++) fields[field] = fields[field].Trim();
                if (fields[0].Length == 0 || fields[1].Length == 0 || fields[2].Length == 0 ||
                    !Coordinate(fields[3], out var x) || !Coordinate(fields[4], out var y) ||
                    !Coordinate(fields[5], out var z)) { Debug.LogError(InvalidPoint().Message); continue; }
                if (!maps.TryGetValue(fields[0], out var points))
                {
                    points = new List<VendorPoint>();
                    maps.Add(fields[0], points);
                }
                var duplicate = false;
                foreach (var point in points)
                    if (point.Id == fields[1]) { duplicate = true; break; }
                if (duplicate) { Debug.LogError(Flag + " repeats a point id in the same map."); continue; }
                points.Add(new VendorPoint(fields[1], fields[2], x, y, z));
            }
            var result = new Dictionary<string, IReadOnlyList<VendorPoint>>(StringComparer.Ordinal);
            foreach (var map in maps) result.Add(map.Key, map.Value.AsReadOnly());
            return new ReadOnlyDictionary<string, IReadOnlyList<VendorPoint>>(result);
        }

        private static bool Coordinate(string raw, out float value) =>
            float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static FormatException InvalidPoint() => new FormatException(
            Flag + " requires map_id,point_id,vendor_id,x,y,z with finite, invariant coordinates.");
    }
}
