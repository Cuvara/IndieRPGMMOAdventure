namespace Tests.Editor.UI.Social.Matchmaking
{
    using NUnit.Framework;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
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

        [Test]
        public void Layout_HasASelectorAndNoFreeTextField_AndBindsOnlyCatalogChoices()
        {
            var view = new MatchmakingView(Resources.Load<VisualTreeAsset>(MatchmakingView.AssetKey));
            var model = new MatchmakingViewModel(new FakeMatchmakingClient(),
                new FakeMatchmakingContentCatalog("dungeon_01", "arena_duel"));
            using (var subscriptions = new ScreenSubscriptions())
            {
                // The navigator binds before initializing the model.
                view.Bind(model);
                try
                {
                    model.OpenAsync(subscriptions, CancellationToken.None).GetAwaiter().GetResult();
                    Assert.That(view.Root.Q<TextField>(), Is.Null);
                    var selector = view.Root.Q<DropdownField>("content-id");
                    Assert.That(selector, Is.Not.Null);
                    Assert.That(selector.choices, Is.EqualTo(new[] { "dungeon_01", "arena_duel" }));
                    Assert.That(model.ContentId, Is.EqualTo("dungeon_01"));
                }
                finally { view.Unbind(); }
            }
        }

        [Test]
        public void EmptyCatalog_BindsAnEmptySelectorAndTheUnavailableMessage()
        {
            var view = new MatchmakingView(Resources.Load<VisualTreeAsset>(MatchmakingView.AssetKey));
            var client = new FakeMatchmakingClient();
            var model = new MatchmakingViewModel(client, new FakeMatchmakingContentCatalog());
            using (var subscriptions = new ScreenSubscriptions())
            {
                view.Bind(model);
                try
                {
                    model.OpenAsync(subscriptions, CancellationToken.None).GetAwaiter().GetResult();
                    Assert.That(view.Root.Q<DropdownField>("content-id").choices, Is.Empty);
                    Assert.That(view.Root.Q<Label>("content-hint").GetBinding("text"), Is.Not.Null);
                    Assert.That(model.ContentMessage, Is.EqualTo(MatchmakingViewModel.NoContentText));
                    Assert.That(model.Queue.CanExecute, Is.False);
                    model.Queue.ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
                    Assert.That(client.Queued, Is.Empty);
                }
                finally { view.Unbind(); }
            }
        }
    }
}
