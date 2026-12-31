#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Tests.Editor.EntityCap
{
    using System.Collections.Generic;
    using System.Linq;
    using Cuvara.Netcode.Presentation;
    using Cuvara.Netcode.View;
    using NUnit.Framework;
    using Scripts.Benchmark.EntityCap;

    /// <summary>
    /// The synthetic session, and the stream presented through the package's shared
    /// <see cref="WorldPresenter"/> core (the one <c>NetworkWorldPresenter</c> wraps in the
    /// GameObject arm) into a recording view.
    /// </summary>
    public sealed class SyntheticPresentationSessionTests
    {
        [Test]
        public void Session_IsAlwaysInWorld_WithOneSessionObject_AndAFixedUserId()
        {
            var session = new SyntheticPresentationSession(15);

            Assert.That(session.InWorld, Is.True);
            Assert.That(session.Session, Is.Not.Null);
            Assert.That(session.Session, Is.SameAs(session.Session), "a new object would read as a reconnect");
            Assert.That(session.UserId, Is.EqualTo(SyntheticPresentationSession.LocalUserId));
            Assert.That(session.World, Is.Not.Null);
            Assert.That(session.World, Is.SameAs(session.World));
            Assert.That(session.TickRate, Is.EqualTo(15u));
            Assert.That(session.ServerProtocolVersion, Is.EqualTo(3u));
            Assert.That(session.RoundTripMs, Is.Zero);
        }

        [Test]
        public void Stream_ThroughThePresenter_SpawnsEveryEntity_AsRemote_AndDespawnsOnShrink()
        {
            var session = new SyntheticPresentationSession(15);
            var stream = new SyntheticEntityStream(1729, 15);
            var view = new RecordingView();
            var presenter = new WorldPresenter(session, new WorldViewBinder(view, null, null, EntityCapInterpolation.Config));

            stream.SetCount(100);
            stream.Advance(0.0, session.World);
            presenter.Frame(0.016f);

            Assert.That(presenter.SessionsBegun, Is.EqualTo(1));
            Assert.That(view.Live.Count, Is.EqualTo(100));
            Assert.That(view.Live.Values.Count(t => t == SyntheticEntityStream.MobType), Is.EqualTo(50));
            Assert.That(view.Live.Values.Count(t => t == SyntheticEntityStream.PlayerType), Is.EqualTo(50));
            Assert.That(view.LocalSpawns, Is.Zero, "the session's user id is in no snapshot");

            stream.SetCount(60);
            stream.Advance(1.0 / 15.0, session.World);
            presenter.Frame(0.016f);

            Assert.That(view.Live.Count, Is.EqualTo(60));
            Assert.That(presenter.SessionsBegun, Is.EqualTo(1), "one session for the whole run");
            presenter.Dispose();
        }

        private sealed class RecordingView : IEntityView
        {
            public readonly Dictionary<string, string> Live = new Dictionary<string, string>();

            public int LocalSpawns { get; private set; }

            public void Spawn(string id, bool isLocal, string type)
            {
                this.Live[id] = type;
                if (isLocal)
                {
                    this.LocalSpawns++;
                }
            }

            public void Despawn(string id) => this.Live.Remove(id);

            public void SetState(string id, float x, float y, int hp, int maxHp)
            {
            }
        }
    }
}
#endif
