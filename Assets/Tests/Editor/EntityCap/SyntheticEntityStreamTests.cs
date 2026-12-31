#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Tests.Editor.EntityCap
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Cuvara.Netcode.Protocol;
    using Cuvara.Netcode.Snapshot;
    using Cuvara.Netcode.World;
    using NUnit.Framework;
    using Scripts.Benchmark.EntityCap;

    /// <summary>
    /// The synthetic stream both entity-cap arms read: determinism, population, keyframes,
    /// removals and the snapshot schedule.
    /// </summary>
    public sealed class SyntheticEntityStreamTests
    {
        private const int Seed = 1729;

        [Test]
        public void FirstSnapshot_IsFull_WithEveryEntity_HalfMobsHalfPlayers()
        {
            var stream = new SyntheticEntityStream(Seed);
            stream.SetCount(100);

            var snapshot = stream.Next();

            Assert.That(snapshot.Full, Is.True, "the first snapshot must be a keyframe");
            Assert.That(snapshot.Entities.Count, Is.EqualTo(100));
            Assert.That(snapshot.Entities.Count(e => e.Type == SyntheticEntityStream.MobType), Is.EqualTo(50));
            Assert.That(snapshot.Entities.Count(e => e.Type == SyntheticEntityStream.PlayerType), Is.EqualTo(50));
            Assert.That(snapshot.Removed, Is.Empty);
            Assert.That(snapshot.Entities.Select(e => e.Id).Distinct().Count(), Is.EqualTo(100), "ids must be unique");
        }

        [Test]
        public void OddCount_TheExtraEntityIsAMob()
        {
            var stream = new SyntheticEntityStream(Seed);
            stream.SetCount(7);

            var snapshot = stream.Next();

            Assert.That(snapshot.Entities.Count(e => e.Type == SyntheticEntityStream.MobType), Is.EqualTo(4));
            Assert.That(snapshot.Entities.Count(e => e.Type == SyntheticEntityStream.PlayerType), Is.EqualTo(3));
            Assert.That(SyntheticEntityStream.MobsIn(7), Is.EqualTo(4));
        }

        [Test]
        public void AfterTheFirst_DeltasUntilEveryKeyframeInterval()
        {
            var stream = new SyntheticEntityStream(Seed, keyframeInterval: 30);
            stream.SetCount(10);

            var full = new List<bool>();
            for (var i = 0; i < 61; i++)
            {
                full.Add(stream.Next().Full);
            }

            var keyframeIndices = full.Select((f, i) => (f, i)).Where(p => p.f).Select(p => p.i).ToArray();
            Assert.That(keyframeIndices, Is.EqualTo(new[] { 0, 30, 60 }));
            Assert.That(stream.KeyframesProduced, Is.EqualTo(3));
            Assert.That(stream.SnapshotsProduced, Is.EqualTo(61));
        }

        [Test]
        public void EveryDelta_CarriesEveryEntity()
        {
            var stream = new SyntheticEntityStream(Seed);
            stream.SetCount(40);
            stream.Next();

            var delta = stream.Next();

            Assert.That(delta.Full, Is.False);
            Assert.That(delta.Entities.Count, Is.EqualTo(40), "every entity moves every tick, so every delta lists all");
        }

        [Test]
        public void Ticks_IncreaseByOne_FromOne()
        {
            var stream = new SyntheticEntityStream(Seed);
            stream.SetCount(3);

            var ticks = Enumerable.Range(0, 5).Select(_ => stream.Next().Tick).ToArray();

            Assert.That(ticks, Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
        }

        [Test]
        public void SameSeed_ProducesIdenticalSnapshots()
        {
            var a = new SyntheticEntityStream(Seed);
            var b = new SyntheticEntityStream(Seed);
            a.SetCount(50);
            b.SetCount(50);

            for (var i = 0; i < 40; i++)
            {
                Assert.That(Describe(b.Next()), Is.EqualTo(Describe(a.Next())), $"snapshot {i} differs");
            }
        }

        [Test]
        public void DifferentSeed_ProducesDifferentPositions()
        {
            var a = new SyntheticEntityStream(Seed);
            var b = new SyntheticEntityStream(Seed + 1);
            a.SetCount(50);
            b.SetCount(50);

            Assert.That(Describe(b.Next()), Is.Not.EqualTo(Describe(a.Next())));
        }

        [Test]
        public void EntityState_DependsOnSeedIndexAndTick_NotOnCount()
        {
            var small = new SyntheticEntityStream(Seed);
            var large = new SyntheticEntityStream(Seed);
            small.SetCount(10);
            large.SetCount(100);

            ResolvedSnapshot s = default, l = default;
            for (var i = 0; i < 5; i++)
            {
                s = small.Next();
                l = large.Next();
            }

            var id = SyntheticEntityStream.IdFor(7);
            Assert.That(Describe(s.Entities.Single(e => e.Id == id)), Is.EqualTo(Describe(l.Entities.Single(e => e.Id == id))));
        }

        [Test]
        public void EntityState_MovesBetweenTicks()
        {
            var stream = new SyntheticEntityStream(Seed);
            stream.SetCount(20);

            var first = stream.Next().Entities.ToArray();
            var second = stream.Next().Entities.ToArray();

            for (var i = 0; i < first.Length; i++)
            {
                Assert.That(first[i].X != second[i].X || first[i].Y != second[i].Y, Is.True, $"{first[i].Id} did not move");
            }
        }

        [Test]
        public void Shrink_DeltaNamesTheRemovedIds_AndTheWorldDropsThem()
        {
            var stream = new SyntheticEntityStream(Seed);
            var world = new WorldState();
            stream.SetCount(100);
            world.Apply(stream.Next());

            stream.SetCount(60);
            var delta = stream.Next();
            world.Apply(delta);

            Assert.That(delta.Full, Is.False);
            Assert.That(delta.Removed, Is.EqualTo(Enumerable.Range(60, 40).Select(SyntheticEntityStream.IdFor).ToArray()));
            Assert.That(delta.Entities.Count, Is.EqualTo(60));
            Assert.That(world.Count, Is.EqualTo(60));
            Assert.That(world.TryGet(SyntheticEntityStream.IdFor(60), out _), Is.False);
        }

        [Test]
        public void Shrink_OnAKeyframe_ListsNoRemovals_AndTheWorldStillDropsThem()
        {
            var stream = new SyntheticEntityStream(Seed, keyframeInterval: 2);
            var world = new WorldState();
            stream.SetCount(30);
            world.Apply(stream.Next()); // tick 1, keyframe
            world.Apply(stream.Next()); // tick 2, delta

            stream.SetCount(10);
            var keyframe = stream.Next(); // tick 3, keyframe
            world.Apply(keyframe);

            Assert.That(keyframe.Full, Is.True);
            Assert.That(keyframe.Removed, Is.Empty, "a keyframe replaces the world; removals are for deltas only");
            Assert.That(world.Count, Is.EqualTo(10));
        }

        [Test]
        public void Grow_DeltaAddsTheNewEntities()
        {
            var stream = new SyntheticEntityStream(Seed);
            var world = new WorldState();
            stream.SetCount(50);
            world.Apply(stream.Next());

            stream.SetCount(80);
            var delta = stream.Next();
            world.Apply(delta);

            Assert.That(delta.Full, Is.False);
            Assert.That(delta.Removed, Is.Empty);
            Assert.That(world.Count, Is.EqualTo(80));
            Assert.That(world.CountRemotePlayers(SyntheticPresentationSession.LocalUserId), Is.EqualTo(40));
        }

        [Test]
        public void Advance_FirstCallAppliesOne_ThenTheSnapshotRate()
        {
            var stream = new SyntheticEntityStream(Seed, snapshotHz: 15);
            var world = new WorldState();
            stream.SetCount(5);

            Assert.That(stream.Advance(0.0, world), Is.EqualTo(1), "the first call applies one at once");
            Assert.That(stream.Advance(1.0, world, maxSnapshotsPerAdvance: 100), Is.EqualTo(15), "one second at 15 Hz");
            Assert.That(world.Tick, Is.EqualTo(16));
            Assert.That(world.Count, Is.EqualTo(5));
            Assert.That(stream.SnapshotsSkipped, Is.Zero);
            Assert.That(world.StaleSnapshotsDropped, Is.Zero);
        }

        [Test]
        public void Advance_SmallFrames_ApplyNothingBetweenSlots()
        {
            var stream = new SyntheticEntityStream(Seed, snapshotHz: 10);
            var world = new WorldState();
            stream.SetCount(5);
            Assert.That(stream.Advance(0.0, world), Is.EqualTo(1));
            Assert.That(world.Tick, Is.EqualTo(1));

            Assert.That(stream.Advance(0.05, world), Is.Zero, "half a slot");
            Assert.That(stream.Advance(0.05, world), Is.EqualTo(1), "the slot completes");
            Assert.That(world.Tick, Is.EqualTo(2), "slot 1 is due at 1/hz seconds, not before");
        }

        [Test]
        public void Advance_BacklogBeyondTheCap_IsSkippedAndCounted_AndTheTickKeepsWallTime()
        {
            var stream = new SyntheticEntityStream(Seed, snapshotHz: 15);
            var world = new WorldState();
            stream.SetCount(5);
            stream.Advance(0.0, world);

            var applied = stream.Advance(1.0, world, maxSnapshotsPerAdvance: 4);

            Assert.That(applied, Is.EqualTo(4));
            Assert.That(stream.SnapshotsSkipped, Is.EqualTo(11));

            // The next slot is where wall time says, not where the applied count says.
            stream.Advance(1.0 / 15.0, world);
            Assert.That(world.Tick, Is.EqualTo(17));
        }

        [Test]
        public void Positions_StayInsideTheArea_AndSpeedsUnderTheTeleportGuard()
        {
            var stream = new SyntheticEntityStream(Seed);
            stream.SetCount(200);

            for (var t = 0; t < 120; t++)
            {
                foreach (var e in stream.Next().Entities)
                {
                    Assert.That(Math.Abs(e.X), Is.LessThanOrEqualTo(SyntheticEntityStream.AreaHalfExtent), e.Id);
                    Assert.That(Math.Abs(e.Y), Is.LessThanOrEqualTo(SyntheticEntityStream.AreaHalfExtent), e.Id);
                    Assert.That(e.Speed, Is.GreaterThan(0f).And.LessThan((float)EntityCapInterpolation.RemoteTeleportSpeed), e.Id);
                }
            }
        }

        [Test]
        public void FacingBrad_IsNeverZero_AndRoundTripsThroughTheCodec()
        {
            Assert.That(SyntheticEntityStream.FacingBradFor(0.0), Is.EqualTo(1u));
            Assert.That(SyntheticEntityStream.FacingBradFor(Math.PI), Is.EqualTo(1u + 32768u));
            Assert.That(SyntheticEntityStream.FacingBradFor(-Math.PI / 2.0), Is.EqualTo(1u + 49152u));

            foreach (var radians in new[] { 0.3, 1.0, 2.5, 4.0, 6.0 })
            {
                var brad = SyntheticEntityStream.FacingBradFor(radians);
                Assert.That(brad, Is.Not.Zero);
                Assert.That(FacingCodec.TryToRadians(brad, out var decoded), Is.True);
                var diff = Math.Abs(Math.IEEERemainder(decoded - radians, Math.PI * 2.0));
                Assert.That(diff, Is.LessThan(1e-3), $"radians {radians} decoded as {decoded}");
            }
        }

        [Test]
        public void SetCount_Negative_Throws()
        {
            var stream = new SyntheticEntityStream(Seed);
            Assert.Throws<ArgumentOutOfRangeException>(() => stream.SetCount(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SyntheticEntityStream(Seed, snapshotHz: 0));
        }

        private static string Describe(ResolvedSnapshot snapshot)
        {
            return snapshot.Tick + "|" + snapshot.Full + "|" +
                   string.Join(";", snapshot.Entities.Select(Describe)) + "|" +
                   string.Join(";", snapshot.Removed);
        }

        private static string Describe(ResolvedEntity e)
        {
            return string.Join(",",
                e.Id, e.Type,
                e.X.ToString("R", CultureInfo.InvariantCulture),
                e.Y.ToString("R", CultureInfo.InvariantCulture),
                e.Speed.ToString("R", CultureInfo.InvariantCulture),
                e.FacingBrad.ToString(CultureInfo.InvariantCulture),
                e.Hp.ToString(CultureInfo.InvariantCulture));
        }
    }
}
#endif
