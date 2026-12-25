#if CUVARA_DOTS && CUVARA_NETCODE && CUVARA_UITOOLKIT_ENTITIES
namespace Tests.Editor.BindOnce
{
    using System.Reflection;
    using NUnit.Framework;
    using Scripts.UI.Hud.Ecs;
    using Unity.Entities;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// <see cref="HudWorldBridge"/> binds its view to one ViewModel, once (review finding on #195).
    /// A second bind would leave a second view under the document root and a second ViewModel
    /// behind it, with the first one still wired to the sink.
    /// </summary>
    public sealed class HudWorldBridgeBindOnceTests
    {
        private const string HudLayout = "Assets/Scripts/UI/Hud/HudView.uxml";

        private World world;
        private GameObject host;
        private HudWorldBridge bridge;
        private VisualElement parent;

        [SetUp]
        public void SetUp()
        {
            this.world = new World("HudWorldBridgeBindOnceTests");
            this.host = new GameObject("HudWorldBridgeBindOnceTests");
            this.bridge = this.host.AddComponent<HudWorldBridge>();

            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudLayout);
            Assert.That(layout, Is.Not.Null, HudLayout + " must exist");
            var serialized = new SerializedObject(this.bridge);
            serialized.FindProperty("hudAsset").objectReferenceValue = layout;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            this.parent = new VisualElement();
        }

        [TearDown]
        public void TearDown()
        {
            // Edit mode does not run OnDestroy on a plain MonoBehaviour, so run the teardown by hand.
            typeof(HudWorldBridge)
                .GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(this.bridge, null);
            Object.DestroyImmediate(this.host);

            if (this.world is { IsCreated: true })
            {
                this.world.Dispose();
            }
        }

        [Test]
        public void Install_BindsTheViewToOneViewModel_UnderTheParent()
        {
            this.bridge.Install(this.world, this.parent);

            Assert.That(this.bridge.View, Is.Not.Null);
            Assert.That(this.bridge.View.IsBound, Is.True);
            Assert.That(this.bridge.View.ViewModel, Is.Not.Null);
            Assert.That(this.parent.childCount, Is.EqualTo(1));
            Assert.That(this.bridge.View.Root.parent, Is.SameAs(this.parent));
        }

        [Test]
        public void Install_CalledAgain_KeepsTheFirstViewAndViewModel()
        {
            this.bridge.Install(this.world, this.parent);
            var view = this.bridge.View;
            var viewModel = view.ViewModel;
            var bindings = view.Bindings;

            this.bridge.Install(this.world, this.parent);
            this.bridge.Install(this.world, this.parent);

            Assert.That(this.bridge.View, Is.SameAs(view), "a second install must not build a second view");
            Assert.That(view.ViewModel, Is.SameAs(viewModel), "a second install must not rebind the view");
            Assert.That(view.Bindings, Is.SameAs(bindings), "the live bindings must be the ones the first bind made");
            Assert.That(this.parent.childCount, Is.EqualTo(1), "exactly one HUD root under the document");
        }

        [Test]
        public void Install_AfterTeardown_BindsOneFreshView()
        {
            this.bridge.Install(this.world, this.parent);
            var first = this.bridge.View;

            typeof(HudWorldBridge)
                .GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(this.bridge, null);

            Assert.That(this.bridge.View, Is.Null);
            Assert.That(first.IsBound, Is.False, "teardown must release the view's bindings");
            Assert.That(this.parent.childCount, Is.EqualTo(0));

            this.bridge.Install(this.world, this.parent);

            Assert.That(this.bridge.View, Is.Not.SameAs(first));
            Assert.That(this.bridge.View.IsBound, Is.True);
            Assert.That(this.parent.childCount, Is.EqualTo(1));
        }
    }
}
#endif
