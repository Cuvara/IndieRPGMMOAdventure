namespace Scripts.DI
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Globalization;
    using Scripts.UI.Shop;
    using Shared.GameLogic.Content;

    /// <summary>
    /// Explicit client vendor locations until map content exposes them. Repeat
    /// -cuvara-vendor-point map_id,point_id,vendor_id,x,y,z (wire axes, invariant numbers).
    /// Points from another map are never offered after a portal transfer.
    /// </summary>
    public sealed class ConfiguredVendorPointSource : IVendorPointSource
    {
        public const string Flag = "-cuvara-vendor-point";
        private readonly IReadOnlyDictionary<string, IReadOnlyList<VendorPoint>> maps;
        private readonly Func<string> currentMap;

        public ConfiguredVendorPointSource(
            IReadOnlyDictionary<string, IReadOnlyList<VendorPoint>> maps, Func<string> currentMap)
        {
            this.maps = maps;
            this.currentMap = currentMap ?? throw new ArgumentNullException(nameof(currentMap));
        }

        public IReadOnlyList<VendorPoint> Points
        {
            get
            {
                var map = this.currentMap();
                return this.maps != null && map != null && this.maps.TryGetValue(map, out var points)
                    ? points : Array.Empty<VendorPoint>();
            }
        }

        public static IReadOnlyDictionary<string, IReadOnlyList<VendorPoint>> Parse(string[] args)
        {
            var maps = new Dictionary<string, List<VendorPoint>>(StringComparer.Ordinal);
            args ??= Array.Empty<string>();
            for (var i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], Flag, StringComparison.Ordinal)) continue;
                if (++i >= args.Length) throw InvalidPoint();
                var fields = args[i].Split(',');
                if (fields.Length != 6) throw InvalidPoint();
                for (var field = 0; field < fields.Length; field++) fields[field] = fields[field].Trim();
                if (fields[0].Length == 0 || fields[1].Length == 0 || fields[2].Length == 0 ||
                    !Coordinate(fields[3], out var x) || !Coordinate(fields[4], out var y) ||
                    !Coordinate(fields[5], out var z)) throw InvalidPoint();
                if (!maps.TryGetValue(fields[0], out var points))
                {
                    points = new List<VendorPoint>();
                    maps.Add(fields[0], points);
                }
                foreach (var point in points)
                    if (point.Id == fields[1]) throw new FormatException(Flag + " repeats a point id in the same map.");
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
