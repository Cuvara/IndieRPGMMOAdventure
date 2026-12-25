namespace Scripts.UI.Inventory
{
    /// <summary>
    /// Opens or closes the inventory screen (<see cref="InventoryViewModel"/>) from a key press.
    /// The gameplay panel driver calls it when the inventory key goes down.
    /// </summary>
    /// <remarks>
    /// A fire-and-forget seam: it is called from a frame tick, so it never throws and never
    /// blocks. The production implementation is <see cref="InventoryScreenToggle"/>.
    /// </remarks>
    public interface IInventoryScreenToggle
    {
        /// <summary>Closes the inventory screen when it is on top, otherwise opens it.</summary>
        void Toggle();
    }
}
