namespace Tests.Editor.Economy.Visuals
{
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI;
    using UnityEngine;

    public sealed class AddressableVisualTests
    {
        [Test]
        public void MissingVisualLoadsPlaceholder()
        {
            var placeholder = new GameObject("placeholder");
            try
            {
                var addresses = new FakeVisualAddressables(placeholder);
                var loader = new AddressableAssetLoader(addresses);

                var result = loader.LoadVisualAsync("missing-visual").GetAwaiter().GetResult();

                Assert.That(result, Is.SameAs(placeholder));
                Assert.That(addresses.LoadedKey, Is.EqualTo(AddressableAssetLoader.PlaceholderVisualKey));
            }
            finally
            {
                Object.DestroyImmediate(placeholder);
            }
        }

        private sealed class FakeVisualAddressables : IVisualAddressables
        {
            private readonly GameObject placeholder;
            public string LoadedKey { get; private set; }

            public FakeVisualAddressables(GameObject placeholder) => this.placeholder = placeholder;

            public UniTask<bool> HasLocationAsync(string key) =>
                UniTask.FromResult(key == AddressableAssetLoader.PlaceholderVisualKey);

            public UniTask<GameObject> LoadAsync(string key)
            {
                LoadedKey = key;
                return UniTask.FromResult(placeholder);
            }
        }
    }
}
