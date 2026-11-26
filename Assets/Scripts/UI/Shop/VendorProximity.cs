namespace Scripts.UI.Shop
{
    using System;
    using UnityEngine;
    /// <summary>Selects the closest vendor within the server pickup range in three dimensions.</summary>
    public sealed class VendorProximity
    {
        public const float PickupRange = 3f;
        private readonly IVendorPointSource source;
        public VendorProximity(IVendorPointSource source) { this.source = source ?? throw new ArgumentNullException(nameof(source)); }
        public string VendorAt(Vector3 position)
        {
            string vendor = null;
            var best = PickupRange * PickupRange;
            foreach (var point in this.source.Points)
            {
                if (point == null) continue;
                var dx = position.x - point.X; var dy = position.y - point.Y; var dz = position.z - point.Z;
                var distance = dx * dx + dy * dy + dz * dz;
                if (distance <= best && (vendor == null || distance < best)) { best = distance; vendor = point.VendorId; }
            }
            return vendor;
        }
    }
}
