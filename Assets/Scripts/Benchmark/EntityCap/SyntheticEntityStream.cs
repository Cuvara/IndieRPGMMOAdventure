#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Cuvara.Netcode.Snapshot;
    using Cuvara.Netcode.World;
    using Shared.GameLogic.Components;

    /// <summary>
    /// A deterministic, server-free snapshot source: N entities orbiting fixed centres, emitted as
    /// <see cref="ResolvedSnapshot"/>s at a fixed rate and merged into a <see cref="WorldState"/>.
    /// Both entity-cap arms read the SAME instance type with the same seed; only the view differs.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Population.</b> Entity <c>i</c> has id <see cref="IdFor"/>(i) and is a <c>mob</c> when
    /// <c>i</c> is even and a <c>player</c> (a remote player: the session's user id is never in
    /// the stream) when odd, so any count is half mobs and half remote players, the extra one a
    /// mob. Growing the count adds the next indices; shrinking removes the highest ones.
    /// </para>
    /// <para>
    /// <b>Motion.</b> Each entity orbits its own centre inside a square of half-size
    /// <see cref="AreaHalfExtent"/>, with radius, angular speed, direction and phase drawn from
    /// <c>hash(seed, index)</c>. Its position is a function of (seed, index, tick) only, never of
    /// the count or of frame timing, so two runs with one seed carry identical entity states tick
    /// for tick. Every entity moves every tick, so every delta carries all of them: the
    /// worst case for the client, and the same for both arms. Linear speed stays below 6 u/s, under
    /// the client's 15 u/s teleport guard.
    /// </para>
    /// <para>
    /// <b>Keyframes.</b> The first snapshot is a keyframe (<c>Full</c>) with every entity; after
    /// it, one keyframe every <see cref="KeyframeInterval"/> ticks (30 by default,
    /// <c>GameConstants.DefaultKeyframeInterval</c>) and deltas in between. A delta after a shrink
    /// names the removed ids in <c>Removed</c>; a keyframe never does (it replaces the world).
    /// </para>
    /// <para>
    /// <b>Rate.</b> <see cref="Advance"/> schedules snapshots on elapsed time at
    /// <see cref="SnapshotHz"/> (15 by default, <c>GameConstants.DefaultTickRate</c>, the server's
    /// default world rate). The tick is the schedule slot, so a frame long enough to miss slots
    /// skips their ticks instead of slowing the motion down; at most
    /// <c>maxSnapshotsPerAdvance</c> are applied per call and the rest are dropped and counted, the
    /// way a server coalesces a backlog.
    /// </para>
    /// <para>
    /// <b>Allocation.</b> Ids are interned once per index; the entity and removal lists are reused,
    /// so a snapshot returned by <see cref="Next"/> is valid only until the next call. A steady count
    /// allocates nothing per snapshot here (what <see cref="WorldState.Apply"/> does is the
    /// package's cost, identical in both arms).
    /// </para>
    /// </remarks>
    public sealed class SyntheticEntityStream
    {
        public const string MobType = "mob";
        public const string PlayerType = "player";

        /// <summary>Half-size of the square every orbit stays inside (the default AOI radius is 50).</summary>
        public const float AreaHalfExtent = 40f;

        /// <summary><c>GameConstants.DefaultKeyframeInterval</c>.</summary>
        public const int DefaultKeyframeInterval = 30;

        public const int Hp = 100;

        private const float MinRadius = 3f;
        private const float MaxRadius = 10f;
        private const float MinAngularSpeed = 0.2f;
        private const float MaxAngularSpeed = 0.6f;
        private const double TwoPi = Math.PI * 2.0;

        private static readonly List<string> NoRemovals = new List<string>(0);

        private readonly List<ResolvedEntity> entities = new List<ResolvedEntity>();
        private readonly List<string> removed = new List<string>();
        private readonly List<string> ids = new List<string>();
        private readonly List<Orbit> orbits = new List<Orbit>();

        private int count;
        private int emittedCount;
        private long slotsConsumed;
        private double elapsedSeconds;

        public SyntheticEntityStream(int seed, int snapshotHz = EntityCapArgs.DefaultSnapshotHz,
            int keyframeInterval = DefaultKeyframeInterval)
        {
            if (snapshotHz < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(snapshotHz), snapshotHz, "at least 1");
            }

            this.Seed = seed;
            this.SnapshotHz = snapshotHz;
            this.KeyframeInterval = Math.Max(0, keyframeInterval);
        }

        public int Seed { get; }

        public int SnapshotHz { get; }

        /// <summary>Ticks between keyframes after the first; 0 means only the first is a keyframe.</summary>
        public int KeyframeInterval { get; }

        /// <summary>The entity count the next snapshot carries.</summary>
        public int Count => this.count;

        /// <summary>Tick of the last snapshot produced; 0 before the first.</summary>
        public long Tick { get; private set; }

        public int SnapshotsProduced { get; private set; }

        public int KeyframesProduced { get; private set; }

        /// <summary>Schedule slots dropped by <see cref="Advance"/> because a frame missed more than the cap.</summary>
        public long SnapshotsSkipped { get; private set; }

        /// <summary>The id of entity <paramref name="index"/>: <c>cap-00000</c>, <c>cap-00001</c>, ...</summary>
        public static string IdFor(int index)
        {
            return "cap-" + index.ToString("D5", CultureInfo.InvariantCulture);
        }

        /// <summary>The wire type of entity <paramref name="index"/>: <c>mob</c> when even, <c>player</c> when odd.</summary>
        public static string TypeFor(int index)
        {
            return (index & 1) == 0 ? MobType : PlayerType;
        }

        /// <summary>Mobs in a population of <paramref name="count"/>: the even indices.</summary>
        public static int MobsIn(int count)
        {
            return (Math.Max(0, count) + 1) / 2;
        }

        /// <summary>Sets the count the next snapshot carries.</summary>
        public void SetCount(int newCount)
        {
            if (newCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(newCount), newCount, "not negative");
            }

            this.count = newCount;
            this.EnsureIndices(newCount);
        }

        /// <summary>
        /// Produces the snapshot for the next tick. The returned lists are reused by the next call.
        /// </summary>
        public ResolvedSnapshot Next()
        {
            return this.Produce(this.Tick + 1);
        }

        /// <summary>
        /// Advances the schedule by <paramref name="deltaSeconds"/> and merges every snapshot due
        /// into <paramref name="world"/>, at most <paramref name="maxSnapshotsPerAdvance"/>. The first
        /// call always applies one, so a run has entities from its first frame.
        /// </summary>
        /// <returns>The snapshots applied.</returns>
        public int Advance(double deltaSeconds, WorldState world, int maxSnapshotsPerAdvance = 4)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            if (deltaSeconds > 0.0)
            {
                this.elapsedSeconds += deltaSeconds;
            }

            // Slot k (0-based) is due at k / hz seconds; slot 0 at once. The epsilon keeps an exact
            // multiple (1 s at 15 Hz) from losing its last slot to rounding.
            var due = 1L + (long)Math.Floor(this.elapsedSeconds * this.SnapshotHz + 1e-9);
            var applied = 0;
            var cap = Math.Max(1, maxSnapshotsPerAdvance);
            while (this.slotsConsumed < due && applied < cap)
            {
                this.slotsConsumed++;
                world.Apply(this.Produce(this.slotsConsumed));
                applied++;
            }

            if (this.slotsConsumed < due)
            {
                this.SnapshotsSkipped += due - this.slotsConsumed;
                this.slotsConsumed = due;
            }

            return applied;
        }

        /// <summary>
        /// The state of entity <paramref name="index"/> at <paramref name="tick"/> for a stream of
        /// <paramref name="seed"/> at <paramref name="snapshotHz"/>. Pure.
        /// </summary>
        public static void StateAt(int seed, int index, long tick, int snapshotHz,
            out float x, out float y, out float facingRadians, out float speed)
        {
            var orbit = Orbit.For(seed, index);
            orbit.At(tick, snapshotHz, out x, out y, out facingRadians);
            speed = orbit.Speed;
        }

        /// <summary>
        /// Wire facing for <paramref name="radians"/>: <c>1 + round(radians / 2pi * 65536) mod 65536</c>,
        /// the biased integer in which 0 means "not sent" (<c>EntitySnapshotData.FacingBrad</c>).
        /// </summary>
        public static uint FacingBradFor(double radians)
        {
            var turns = radians / TwoPi;
            var brad = (long)Math.Round(turns * 65536.0);
            return 1u + (uint)(brad & 0xFFFF);
        }

        private ResolvedSnapshot Produce(long tick)
        {
            this.Tick = tick;
            var full = this.SnapshotsProduced == 0 ||
                       (this.KeyframeInterval > 0 && (tick - 1) % this.KeyframeInterval == 0);

            this.entities.Clear();
            for (var i = 0; i < this.count; i++)
            {
                this.orbits[i].At(tick, this.SnapshotHz, out var x, out var y, out var facing);
                this.entities.Add(new ResolvedEntity(
                    this.ids[i], TypeFor(i), x, y, Hp, Hp, this.orbits[i].Speed,
                    FacingBradFor(facing), EntityAction.Unspecified, 0u, 0u));
            }

            this.removed.Clear();
            if (!full)
            {
                for (var i = this.count; i < this.emittedCount; i++)
                {
                    this.removed.Add(this.ids[i]);
                }
            }

            this.emittedCount = this.count;
            this.SnapshotsProduced++;
            if (full)
            {
                this.KeyframesProduced++;
            }

            return new ResolvedSnapshot(tick, 0L, full, this.entities, full ? NoRemovals : this.removed);
        }

        private void EnsureIndices(int upTo)
        {
            for (var i = this.ids.Count; i < upTo; i++)
            {
                this.ids.Add(IdFor(i));
                this.orbits.Add(Orbit.For(this.Seed, i));
            }
        }

        /// <summary>One entity's motion, fixed by (seed, index).</summary>
        private readonly struct Orbit
        {
            private readonly float centreX;
            private readonly float centreY;
            private readonly float radius;
            private readonly float angularSpeed; // signed: the sign is the direction
            private readonly float phase;

            private Orbit(float centreX, float centreY, float radius, float angularSpeed, float phase)
            {
                this.centreX = centreX;
                this.centreY = centreY;
                this.radius = radius;
                this.angularSpeed = angularSpeed;
                this.phase = phase;
            }

            public float Speed => Math.Abs(this.radius * this.angularSpeed);

            public static Orbit For(int seed, int index)
            {
                var state = ((ulong)(uint)seed << 32) | (uint)index;
                var inner = AreaHalfExtent - MaxRadius;
                var cx = Lerp(-inner, inner, Unit(ref state));
                var cy = Lerp(-inner, inner, Unit(ref state));
                var r = Lerp(MinRadius, MaxRadius, Unit(ref state));
                var w = Lerp(MinAngularSpeed, MaxAngularSpeed, Unit(ref state));
                if (Unit(ref state) < 0.5f)
                {
                    w = -w;
                }

                var phase = (float)(Unit(ref state) * TwoPi);
                return new Orbit(cx, cy, r, w, phase);
            }

            public void At(long tick, int snapshotHz, out float x, out float y, out float facingRadians)
            {
                var t = (double)tick / snapshotHz;
                var theta = this.phase + this.angularSpeed * t;
                x = (float)(this.centreX + this.radius * Math.Cos(theta));
                y = (float)(this.centreY + this.radius * Math.Sin(theta));

                // Tangent of the orbit, in the direction of travel.
                facingRadians = (float)(theta + (this.angularSpeed >= 0f ? Math.PI / 2.0 : -Math.PI / 2.0));
            }

            private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

            // SplitMix64: a well-mixed, platform-independent sequence from one 64-bit state.
            private static float Unit(ref ulong state)
            {
                state += 0x9E3779B97F4A7C15UL;
                var z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (float)((z >> 40) * (1.0 / (1UL << 24)));
            }
        }
    }
}
#endif
