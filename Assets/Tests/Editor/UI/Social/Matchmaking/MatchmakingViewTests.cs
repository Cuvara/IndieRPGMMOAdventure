namespace Tests.Editor.UI.Social.Matchmaking
{
    using NUnit.Framework;
    using Scripts.UI.Social.Matchmaking;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// The matchmaking layout resolves under its Resources key and holds every element the view
    /// requires, so a renamed or missing element fails here and not on the first player's screen.
    /// </summary>
    public sealed class MatchmakingViewTests
    {
        [Test]
        public void Layout_LoadsUnderTheAssetKey_AndTheViewFindsEveryElement()
        {
            var asset = Resources.Load<VisualTreeAsset>(MatchmakingView.AssetKey);

            Assert.That(asset, Is.Not.Null, "Resources key " + MatchmakingView.AssetKey);
            Assert.DoesNotThrow(() => new MatchmakingView(asset));
        }
    }
}
