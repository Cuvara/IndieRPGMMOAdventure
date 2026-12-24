#if CUVARA_DOTS && CUVARA_NETCODE && CUVARA_UITOOLKIT_ENTITIES
namespace Tests.Editor
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using Scripts.UI.Hud;
    using Scripts.UI.Hud.Ecs;

    /// <summary>
    /// <see cref="HudSink"/> as plain C#: it translates pushes onto the ViewModel, and an
    /// identical push is silent. No view and no <c>VisualElement</c> anywhere — the view binds
    /// the ViewModel on its own (<c>HudViewBindingTests</c>).
    /// </summary>
    public class HudSinkTests
    {
        private static HudSnapshot Snapshot() => new("57/100", 0.57f, "(1.0, 2.0)", 2, 3, true);

        [Test]
        public void Construction_KeepsTheViewModel_AndRejectsNull()
        {
            var viewModel = new HudViewModel();

            Assert.That(new HudSink(viewModel).ViewModel, Is.SameAs(viewModel));
            Assert.Throws<System.ArgumentNullException>(() => new HudSink(null));
        }

        [Test]
        public void Push_WritesEveryProperty()
        {
            var viewModel = new HudViewModel();
            var sink = new HudSink(viewModel);

            sink.Push(Snapshot());

            Assert.That(viewModel.HealthCaption, Is.EqualTo("57/100"));
            Assert.That(viewModel.HealthFraction, Is.EqualTo(0.57f));
            Assert.That(viewModel.PositionCaption, Is.EqualTo("(1.0, 2.0)"));
            Assert.That(viewModel.PlayersVisible, Is.EqualTo(2));
            Assert.That(viewModel.EntitiesVisible, Is.EqualTo(3));
        }

        [Test]
        public void AnIdenticalPush_RaisesNoNotification()
        {
            var viewModel = new HudViewModel();
            var sink = new HudSink(viewModel);
            sink.Push(Snapshot());

            var raised = new List<string>();
            viewModel.propertyChanged += (_, args) => raised.Add(args.propertyName);

            // The bridge's catch-up pass replays the current value to every sink; the
            // ViewModel's Set guard is what keeps that replay free for the UI.
            sink.Push(Snapshot());

            Assert.That(raised, Is.Empty);
        }
    }
}
#endif
