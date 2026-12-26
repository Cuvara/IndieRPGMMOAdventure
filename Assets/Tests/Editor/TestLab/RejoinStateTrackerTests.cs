using System.Collections.Generic;
using Cuvara.Netcode.Snapshot;
using Cuvara.Netcode.World;
using NUnit.Framework;
using Shared.GameLogic.Components;
using Shared.GameLogic.Systems;
using TestLab;

namespace Tests.Editor
{
    /// <summary>
    /// The <c>rejoin_state</c> and <c>pre_drop_state</c> events (docs/TESTLAB.md, "Rejoin events"):
    /// field names and order, once per join / reconnect, once per session, and the observation read
    /// from the merged world. The churn judge reads these lines, so the exact text is asserted.
    /// </summary>
    public sealed class RejoinStateTrackerTests
    {
        private const string User = "u1";

        private WorldState world;
        private RejoinStateTracker tracker;

        [SetUp]
        public void SetUp()
        {
            this.world = new WorldState();
            this.tracker = new RejoinStateTracker();
        }

        private static ResolvedEntity Own(float x, float y, int hp) => new ResolvedEntity(User, "player", x, y, hp, 100);

        private static ResolvedEntity Mob(string id) => new ResolvedEntity(id, "mob", 9f, 9f, 50, 50);

        private static ResolvedSnapshot Snap(long tick, bool full, params ResolvedEntity[] entities) =>
            new ResolvedSnapshot(tick, 0, full, new List<ResolvedEntity>(entities), new List<string>());

        /// <summary>Merges into the world first, the order NetworkClient uses, then feeds the tracker.</summary>
        private string Feed(ResolvedSnapshot snapshot, long nowUnixMs, int generation = 0, string user = User)
        {
            this.world.Apply(snapshot);
            return this.tracker.OnSnapshot(this.world, snapshot, user, generation, nowUnixMs);
        }

        // ---- rejoin_state ---------------------------------------------------------------------

        [Test]
        public void Rejoin_FirstSnapshotAfterArm_CarriesTheContractFieldsInOrder()
        {
            this.tracker.ArmRejoin();

            string fields = this.Feed(Snap(10, true, Own(1.5f, -2f, 80), Mob("m1")), 1_700_000_000_123L);

            Assert.That(fields,
                Is.EqualTo("\"unix_ms\":1700000000123,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"present\":true," +
                           "\"keyframe\":true,\"tick\":10,\"x\":1.5,\"y\":-2,\"hp\":80,\"generation\":0"));
        }

        [Test]
        public void Rejoin_IsWrittenOncePerJoin()
        {
            this.tracker.ArmRejoin();

            Assert.That(this.Feed(Snap(10, true, Own(1f, 1f, 80)), 1000), Is.Not.Null);
            Assert.That(this.Feed(Snap(11, false, Own(2f, 1f, 80)), 1050), Is.Null);
            Assert.That(this.Feed(Snap(12, false, Own(3f, 1f, 80)), 1100), Is.Null);
            Assert.That(this.tracker.Armed, Is.False);
        }

        [Test]
        public void Rejoin_IsWrittenAgainAfterAReconnect_WithTheNewGeneration()
        {
            this.tracker.ArmRejoin();
            Assert.That(this.Feed(Snap(10, true, Own(1f, 1f, 80)), 1000, generation: 0), Does.Contain("\"generation\":0"));
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerReconnectAction, User), Is.Not.Null);

            // NetworkClient resets the world at the start of every reconnect.
            this.world.Reset();
            this.tracker.ArmRejoin();
            string second = this.Feed(Snap(3, true, Own(4f, 5f, 70)), 5000, generation: 1);

            Assert.That(second,
                Is.EqualTo("\"unix_ms\":5000,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"present\":true," +
                           "\"keyframe\":true,\"tick\":3,\"x\":4,\"y\":5,\"hp\":70,\"generation\":1"));
        }

        [Test]
        public void Rejoin_BeforeArm_WritesNothing()
        {
            Assert.That(this.Feed(Snap(10, true, Own(1f, 1f, 80)), 1000), Is.Null);
        }

        [Test]
        public void Rejoin_FirstFieldDeltaAfterArm_UsesMergedValues()
        {
            // A keyframe can arrive before InWorld arms the tracker, or before a late attachment.
            this.world.Apply(Snap(10, true, Own(7f, 8f, 60)));
            this.tracker.ArmRejoin();
            var delta = new ResolvedEntity(User, null, 9f, 0f, 0, 0, float.NaN,
                0u, EntityAction.Unspecified, 0u, SnapshotFieldBits.X);

            string fields = this.Feed(Snap(11, false, delta), 2000, generation: 1);

            Assert.That(fields,
                Is.EqualTo("\"unix_ms\":2000,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"present\":true," +
                           "\"keyframe\":false,\"tick\":11,\"x\":9,\"y\":8,\"hp\":60,\"generation\":1"));
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User),
                Does.Contain("\"tick\":11,\"x\":9,\"y\":8,\"hp\":60"));
        }

        [Test]
        public void Rejoin_OwnEntityAbsentFromTheSnapshot_IsPresentFalseWithNullState()
        {
            this.world.Apply(Snap(9, true, Own(7f, 8f, 60)));
            this.tracker.ArmRejoin();

            string fields = this.Feed(Snap(10, false, Mob("m1")), 2000, generation: 2);

            Assert.That(fields,
                Is.EqualTo("\"unix_ms\":2000,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"present\":false," +
                           "\"keyframe\":false,\"tick\":10,\"x\":null,\"y\":null,\"hp\":null,\"generation\":2"));
        }

        [TestCase(true, "\"keyframe\":true")]
        [TestCase(false, "\"keyframe\":false")]
        public void Rejoin_KeyframeFlagMirrorsTheSnapshotsFull(bool full, string expected)
        {
            this.tracker.ArmRejoin();

            Assert.That(this.Feed(Snap(10, full, Own(1f, 1f, 80)), 1000), Does.Contain(expected));
        }

        [Test]
        public void Rejoin_UserIdIsEscaped()
        {
            this.tracker.ArmRejoin();
            var snapshot = Snap(10, true, new ResolvedEntity("a\"b", "player", 1f, 2f, 3, 3));
            this.world.Apply(snapshot);

            string fields = this.tracker.OnSnapshot(this.world, snapshot, "a\"b", 0, 1000);

            Assert.That(fields, Does.Contain("\"user_id\":\"a\\\"b\",\"entity_id\":\"a\\\"b\""));
        }

        // ---- pre_drop_state -------------------------------------------------------------------

        [Test]
        public void PreDrop_ReportsTheLastObservationWithTheContractFieldsInOrder()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 1f, 90)), 1000);
            this.Feed(Snap(11, false, Own(2.5f, -3f, 85)), 1066);

            string fields = this.tracker.TakePreDrop(RejoinStateTracker.TriggerReconnectAction, User);

            Assert.That(fields,
                Is.EqualTo("\"unix_ms\":1066,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":11," +
                           "\"x\":2.5,\"y\":-3,\"hp\":85,\"trigger\":\"reconnect_action\""));
        }

        [Test]
        public void PreDrop_ObservationComesFromTheMergedWorld_SoADeltaThatOmitsTheOwnEntityStillCounts()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(7f, 8f, 60), Mob("m1")), 1000);
            // A delta carrying only a mob: the own entity is unchanged and so not in it.
            this.Feed(Snap(14, false, Mob("m1")), 1200);

            string fields = this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User);

            Assert.That(fields,
                Is.EqualTo("\"unix_ms\":1200,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":14," +
                           "\"x\":7,\"y\":8,\"hp\":60,\"trigger\":\"session_lost\""));
        }

        [Test]
        public void PreDrop_ObservationTickIsTheSnapshotTick()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(14, true, Own(7f, 8f, 60)), 1000);
            // The world rejects stale snapshots and keeps its tick, but the observation names
            // the received snapshot rather than substituting that monotonic world tick.
            this.Feed(Snap(13, false, Mob("m1")), 1200);

            Assert.That(this.world.Tick, Is.EqualTo(14));
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User),
                Does.StartWith("\"unix_ms\":1200,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":13,"));
        }

        [TestCase(RejoinStateTracker.TriggerSessionLost)]
        [TestCase(RejoinStateTracker.TriggerQuit)]
        public void PreDrop_FailedReconnectAction_ContinuesObservingUntilActualDrop(string trigger)
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 2f, 90)), 1000);

            this.tracker.BeginReconnectAction();
            Assert.That(this.tracker.CompleteReconnectAction(false, User), Is.Null);
            Assert.That(this.tracker.SessionActive, Is.True);
            this.Feed(Snap(11, false, Own(3f, 4f, 80)), 1200);

            Assert.That(this.tracker.TakePreDrop(trigger, User),
                Is.EqualTo("\"unix_ms\":1200,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":11," +
                           "\"x\":3,\"y\":4,\"hp\":80,\"trigger\":\"" + trigger + "\""));
        }

        [Test]
        public void PreDrop_SuccessfulReconnectActionWithoutCallbacks_ReportsOnce()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 2f, 90)), 1000);

            this.tracker.BeginReconnectAction();
            Assert.That(this.tracker.CompleteReconnectAction(true, User),
                Is.EqualTo("\"unix_ms\":1000,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":10," +
                           "\"x\":1,\"y\":2,\"hp\":90,\"trigger\":\"reconnect_action\""));
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Is.Null);
            Assert.That(this.tracker.SessionActive, Is.False);
        }

        [Test]
        public void PreDrop_ReconnectActionWithSynchronousCallbacks_ReportsOnceWithReconnectTrigger()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 2f, 90)), 1000);

            this.tracker.BeginReconnectAction();
            // DropLink can synchronously raise SessionClosed and StateChanged, both wired to
            // TakePreDrop(session_lost). The pending action supplies the more precise trigger.
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User),
                Does.EndWith(",\"trigger\":\"reconnect_action\""));
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Is.Null);
            Assert.That(this.tracker.CompleteReconnectAction(true, User), Is.Null);
            Assert.That(this.tracker.SessionActive, Is.False);
        }

        [Test]
        public void PreDrop_ReconnectActionCompletionDoesNotConsumeANewSession()
        {
            this.tracker.ArmRejoin();
            this.tracker.BeginReconnectAction();
            this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User);
            this.world.Reset();
            this.tracker.ArmRejoin();
            this.Feed(Snap(1, true, Own(3f, 4f, 80)), 2000);

            Assert.That(this.tracker.CompleteReconnectAction(true, User), Is.Null);
            Assert.That(this.tracker.SessionActive, Is.True);
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerQuit, User),
                Does.EndWith(",\"trigger\":\"quit\""));
        }

        [TestCase(RejoinStateTracker.TriggerReconnectAction, "reconnect_action")]
        [TestCase(RejoinStateTracker.TriggerQuit, "quit")]
        [TestCase(RejoinStateTracker.TriggerSessionLost, "session_lost")]
        public void PreDrop_TriggerIsTheLastField(string trigger, string expected)
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 1f, 90)), 1000);

            Assert.That(this.tracker.TakePreDrop(trigger, User), Does.EndWith(",\"trigger\":\"" + expected + "\""));
        }

        [Test]
        public void PreDrop_IsWrittenOncePerSession()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 1f, 90)), 1000);

            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerReconnectAction, User), Is.Not.Null);
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Is.Null);
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Is.Null);
        }

        [Test]
        public void PreDrop_IsWrittenAgainForTheNextSession_FromThatSessionsOwnObservation()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 1f, 90)), 1000);
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Is.Not.Null);

            this.world.Reset();
            this.tracker.ArmRejoin();
            this.Feed(Snap(2, true, Own(9f, 9f, 40)), 3000);
            string second = this.tracker.TakePreDrop(RejoinStateTracker.TriggerQuit, User);

            Assert.That(second,
                Is.EqualTo("\"unix_ms\":3000,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":2," +
                           "\"x\":9,\"y\":9,\"hp\":40,\"trigger\":\"quit\""));
        }

        [Test]
        public void PreDrop_WithNoObservation_StillComes_WithTickMinusOneAndNullState()
        {
            this.tracker.ArmRejoin();

            string fields = this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User);

            Assert.That(fields,
                Is.EqualTo("\"unix_ms\":null,\"user_id\":\"u1\",\"entity_id\":\"u1\",\"tick\":-1," +
                           "\"x\":null,\"y\":null,\"hp\":null,\"trigger\":\"session_lost\""));
        }

        [Test]
        public void PreDrop_NextSessionDoesNotInheritTheLastSessionsObservation()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 1f, 90)), 1000);
            this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User);

            this.tracker.ArmRejoin();

            Assert.That(this.tracker.HasObservation, Is.False);
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Does.Contain("\"tick\":-1"));
        }

        [Test]
        public void PreDrop_BeforeTheClientEverEnteredTheWorld_WritesNothing()
        {
            // OnStateChanged fires for Assigning, Joining, ... too; none of them is a drop.
            Assert.That(this.tracker.TakePreDrop(RejoinStateTracker.TriggerSessionLost, User), Is.Null);
            Assert.That(this.tracker.SessionActive, Is.False);
        }

        [Test]
        public void PreDrop_AfterItWasTaken_AStragglerSnapshotDoesNotSeedTheNextSession()
        {
            this.tracker.ArmRejoin();
            this.Feed(Snap(10, true, Own(1f, 1f, 90)), 1000);
            this.tracker.TakePreDrop(RejoinStateTracker.TriggerReconnectAction, User);

            Assert.That(this.Feed(Snap(11, false, Own(2f, 2f, 90)), 1100), Is.Null);

            Assert.That(this.tracker.HasObservation, Is.False);
        }
    }
}
