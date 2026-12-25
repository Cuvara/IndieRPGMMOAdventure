namespace Tests.Editor.UI.Social.Matchmaking
{
    using System.Collections.Generic;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>A fixed <see cref="IMatchmakingContentCatalog"/>.</summary>
    internal sealed class FakeMatchmakingContentCatalog : IMatchmakingContentCatalog
    {
        public FakeMatchmakingContentCatalog(params string[] ids)
        {
            this.ContentIds = ids;
        }

        public IReadOnlyList<string> ContentIds { get; set; }
    }
}
