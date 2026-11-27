namespace Scripts.UI.Shop
{
    using System.Collections.Generic;
    using Shared.GameLogic.Content;
    public interface IVendorPointSource { IReadOnlyList<VendorPoint> Points { get; } }
    public interface IVendorPointRadiusSource { float RadiusFor(VendorPoint point); }
}
