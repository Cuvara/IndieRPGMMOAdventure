namespace Tests.Editor.UI.SafeArea
{
    using NUnit.Framework;
    using Scripts.UI.Hud.SafeArea;
    using UnityEngine;
    using UnityEngine.UIElements;

    public sealed class DocumentSafeAreaTests
    {
        [TestCase(1f, 45f, 84f)]
        [TestCase(2f, 22.5f, 42f)]
        [TestCase(0.5f, 90f, 168f)]
        public void MeasuredPhoneUnionsCutoutWithStableBars(float pixelsPerPoint, float top, float bottom)
        {
            var cutoutOnly = new SafeAreaSample(new Rect(0, 0, 720, 1555), new Vector2(720, 1600));
            Assert.That(cutoutOnly.CalculatePadding(pixelsPerPoint),
                Is.EqualTo(new Vector4(0, top, 0, 0)));

            var withBars = new SafeAreaSample(cutoutOnly.SafeRect, cutoutOnly.ScreenSize,
                new Vector4(0, 45, 0, 84));
            Assert.That(withBars.CalculatePadding(pixelsPerPoint),
                Is.EqualTo(new Vector4(0, top, 0, bottom)));
        }

        [Test]
        public void UnionTakesMaximumOnEveryEdgeInsteadOfAddingInsets()
        {
            var sample = new SafeAreaSample(Rect.MinMaxRect(30, 90, 700, 1555),
                new Vector2(720, 1600), new Vector4(10, 60, 40, 84));
            Assert.That(sample.CalculatePadding(2), Is.EqualTo(new Vector4(15, 30, 20, 45)));
        }

        [Test]
        public void FullScreenHasNoPadding()
        {
            var sample = new SafeAreaSample(new Rect(0, 0, 720, 1600), new Vector2(720, 1600));
            Assert.That(sample.CalculatePadding(1), Is.EqualTo(Vector4.zero));
        }

        [Test]
        public void LandscapePreservesLeftCutoutAndRightNavigationBar()
        {
            var sample = new SafeAreaSample(new Rect(45, 0, 1555, 720),
                new Vector2(1600, 720), new Vector4(0, 0, 84, 0));
            Assert.That(sample.CalculatePadding(1.5f), Is.EqualTo(new Vector4(30, 0, 56, 0)));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void InvalidPanelScaleProducesNoPadding(float scale)
        {
            var sample = new SafeAreaSample(new Rect(0, 0, 720, 1555),
                new Vector2(720, 1600), new Vector4(0, 45, 0, 84));
            Assert.That(sample.CalculatePadding(scale), Is.EqualTo(Vector4.zero));
        }

        [Test]
        public void InjectableSourceOnlyRestylesWhenComputedInsetsChange()
        {
            var source = new MutableSource
            {
                Sample = new SafeAreaSample(new Rect(0, 0, 720, 1555),
                    new Vector2(720, 1600), new Vector4(0, 45, 0, 84)),
            };
            var scale = 1f;
            var root = new VisualElement();
            using (var binding = DocumentSafeArea.Attach(root, source, () => scale))
            {
                Assert.That(binding.Refresh(), Is.False);
                Assert.That(root.style.paddingTop.value.value, Is.EqualTo(45));
                Assert.That(root.style.paddingBottom.value.value, Is.EqualTo(84));
                // The bars can become visible without Screen.safeArea changing.
                source.Sample = new SafeAreaSample(new Rect(0, 0, 720, 1555),
                    new Vector2(720, 1600), new Vector4(0, 45, 0, 100));
                Assert.That(binding.Refresh(), Is.True);
                Assert.That(root.style.paddingBottom.value.value, Is.EqualTo(100));
                Assert.That(binding.Refresh(), Is.False);
                scale = 2;
                Assert.That(binding.Refresh(), Is.True);
                Assert.That(binding.AppliedPadding, Is.EqualTo(new Vector4(0, 22.5f, 0, 50)));
                Assert.That(binding.Refresh(), Is.False);
            }
        }

        [Test]
        public void AbsoluteViewsAreHostedInsidePaddedContentAndAttachIsIdempotent()
        {
            var root = new VisualElement();
            var view = new VisualElement();
            view.style.position = Position.Absolute;
            view.style.left = view.style.top = view.style.right = view.style.bottom = 0;
            root.Add(view);
            var source = new MutableSource
            {
                Sample = new SafeAreaSample(new Rect(0, 0, 720, 1555),
                    new Vector2(720, 1600), new Vector4(0, 45, 0, 84)),
            };
            using (var binding = DocumentSafeArea.Attach(root, source, () => 1))
            {
                Assert.That(view.parent.name, Is.EqualTo("safe-area-content"));
                Assert.That(view.parent.parent, Is.SameAs(root));
                Assert.That(root.childCount, Is.EqualTo(1));
                Assert.That(DocumentSafeArea.Attach(root), Is.SameAs(binding));
                Assert.That(root.childCount, Is.EqualTo(1));
            }
        }

        private sealed class MutableSource : ISafeAreaSource
        {
            public SafeAreaSample Sample;
            public SafeAreaSample Read() => this.Sample;
        }
    }
}
