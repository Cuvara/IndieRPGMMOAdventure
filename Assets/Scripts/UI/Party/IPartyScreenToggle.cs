namespace Scripts.UI.Party
{
    /// <summary>
    /// Opens or closes the party screen (<see cref="PartyViewModel"/>) from a button or a key press.
    /// The party scene driver (DI layer) calls it from its open-party control.
    /// </summary>
    /// <remarks>
    /// A fire-and-forget seam: it is called from a frame tick, so it never throws and never
    /// blocks. The production implementation is <see cref="PartyScreenToggle"/>.
    /// </remarks>
    public interface IPartyScreenToggle
    {
        /// <summary>Closes the party screen when it is on top, otherwise opens it.</summary>
        void Toggle();
    }
}
