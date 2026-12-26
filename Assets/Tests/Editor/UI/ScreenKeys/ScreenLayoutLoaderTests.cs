namespace Tests.Editor.UI.ScreenKeys
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI;
    using UnityEngine;
    using UnityEngine.UIElements;

    public sealed class ScreenLayoutLoaderTests
    {
        private VisualTreeAsset layout;

        [SetUp]
        public void SetUp() => layout = ScriptableObject.CreateInstance<VisualTreeAsset>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(layout);

        [Test]
        public async Task AddressablesHit_TakesPrecedenceAndDoesNotLoadResources()
        {
            var sources = new FakeLayoutSources { HasLocation = true, Addressable = layout, Resource = layout };
            var loader = new AddressableAssetLoader(new UnusedVisuals(), sources);

            Assert.That(await loader.LoadAsync("Login"), Is.SameAs(layout));
            Assert.That(sources.Calls, Is.EqualTo(new[] { "location:Login", "addressable:Login" }));
        }

        [Test]
        public async Task AddressablesMiss_LoadsResourcesWithoutLoadingAnInvalidAddress()
        {
            var sources = new FakeLayoutSources { Resource = layout };
            var loader = new AddressableAssetLoader(new UnusedVisuals(), sources);

            Assert.That(await loader.LoadAsync("Social/Matchmaking"), Is.SameAs(layout));
            Assert.That(sources.Calls, Is.EqualTo(new[] { "location:Social/Matchmaking", "resource:Social/Matchmaking" }));
        }

        [Test]
        public void BothSourcesMiss_ThrowsKeyNotFoundNamingTheKeyAndBothSources()
        {
            var sources = new FakeLayoutSources();
            var loader = new AddressableAssetLoader(new UnusedVisuals(), sources);

            var exception = Assert.ThrowsAsync<KeyNotFoundException>(async () => await loader.LoadAsync("Missing/Layout"));

            Assert.That(exception.Message, Does.Contain("Missing/Layout").And.Contain("Addressables").And.Contain("Resources"));
            Assert.That(exception.InnerException, Is.Null);
            Assert.That(sources.Calls, Is.EqualTo(new[] { "location:Missing/Layout", "resource:Missing/Layout" }));
        }

        [Test]
        public async Task AddressablesLocationFails_LoadsResourcesBeforeReportingAnError()
        {
            var sources = new FakeLayoutSources
            {
                LocationException = new System.InvalidOperationException("Catalog unavailable."),
                Resource = layout
            };
            var loader = new AddressableAssetLoader(new UnusedVisuals(), sources);

            Assert.That(await loader.LoadAsync("Social/Matchmaking"), Is.SameAs(layout));
            Assert.That(sources.Calls, Is.EqualTo(new[] { "location:Social/Matchmaking", "resource:Social/Matchmaking" }));
        }

        [Test]
        public void AddressablesLocationFailsAndResourcesMiss_PreservesTheLocationException()
        {
            var locationException = new System.InvalidOperationException("Catalog unavailable.");
            var sources = new FakeLayoutSources { LocationException = locationException };
            var loader = new AddressableAssetLoader(new UnusedVisuals(), sources);

            var exception = Assert.ThrowsAsync<KeyNotFoundException>(async () => await loader.LoadAsync("Missing/Layout"));

            Assert.That(exception.Message, Does.Contain("Missing/Layout").And.Contain("Addressables").And.Contain("Resources"));
            Assert.That(exception.InnerException, Is.SameAs(locationException));
            Assert.That(sources.Calls, Is.EqualTo(new[] { "location:Missing/Layout", "resource:Missing/Layout" }));
        }

        private sealed class FakeLayoutSources : IVisualTreeAssetSources
        {
            public bool HasLocation;
            public System.Exception LocationException;
            public VisualTreeAsset Addressable;
            public VisualTreeAsset Resource;
            public readonly List<string> Calls = new List<string>();

            public UniTask<bool> HasAddressableLocationAsync(string key)
            {
                Calls.Add("location:" + key);
                if (LocationException != null) return UniTask.FromException<bool>(LocationException);
                return UniTask.FromResult(HasLocation);
            }

            public UniTask<VisualTreeAsset> LoadAddressableAsync(string key)
            {
                Calls.Add("addressable:" + key);
                return UniTask.FromResult(Addressable);
            }

            public UniTask<VisualTreeAsset> LoadResourceAsync(string key)
            {
                Calls.Add("resource:" + key);
                return UniTask.FromResult(Resource);
            }
        }

        private sealed class UnusedVisuals : IVisualAddressables
        {
            public UniTask<bool> HasLocationAsync(string key) => throw new System.InvalidOperationException("Unexpected visual lookup.");
            public UniTask<GameObject> LoadAsync(string key) => throw new System.InvalidOperationException("Unexpected visual load.");
        }
    }
}
