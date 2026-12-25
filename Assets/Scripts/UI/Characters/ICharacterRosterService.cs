namespace Scripts.UI.Characters
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The roster seam the character picker calls (ADR-31). The session layer implements it over
    /// the Nakama <c>character</c> module (<c>CharacterService</c>); the screen never sees a Nakama
    /// type, so tests drive it with a fake.
    /// </summary>
    /// <remarks>
    /// Every call throws on failure and honours <paramref name="cancellationToken"/> (an
    /// <see cref="System.OperationCanceledException"/> when the screen closes mid-request). A
    /// server refusal (an invalid name, a full roster, a rate limit) is an exception too; the
    /// picker shows its text, because the server is authoritative over every roster rule.
    /// </remarks>
    public interface ICharacterRosterService
    {
        /// <summary>The account's roster and its slot cap. Empty for a new account.</summary>
        Task<CharacterRosterSnapshot> ListAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Creates a character named <paramref name="name"/> in the lowest free slot and returns
        /// it. <paramref name="name"/> has passed <see cref="CharacterNameRules"/> already; the
        /// server applies its own rules on top.
        /// </summary>
        Task<CharacterRosterEntry> CreateAsync(string name, CancellationToken cancellationToken);

        /// <summary>Removes <paramref name="characterId"/> from the roster.</summary>
        Task DeleteAsync(string characterId, CancellationToken cancellationToken);
    }
}
