using System.Threading;
using Cysharp.Threading.Tasks;
namespace Scripts.Nakama.Social
{
    /// <summary>Small seam for entering a dungeon from a social match.</summary>
    /// <remarks>Keeps match routing testable without opening a gameplay socket.</remarks>
    public interface ISocialWorldConnector
    {
        /// <summary>Enters the dungeon identified by match content and party.</summary>
        UniTask ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct);
    }
}
