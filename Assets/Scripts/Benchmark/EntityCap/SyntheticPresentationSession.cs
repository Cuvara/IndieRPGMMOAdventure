#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap
{
    using System;
    using Cuvara.Netcode.Presentation;
    using Cuvara.Netcode.Protocol.Messages;
    using Cuvara.Netcode.World;

    /// <summary>
    /// An <see cref="IPresentationSession"/> with no network: one <see cref="WorldState"/> that a
    /// <see cref="SyntheticEntityStream"/> feeds, always in the world, one session object for the
    /// whole run and a fixed user id that no streamed entity carries (so every player is remote).
    /// </summary>
    /// <remarks>
    /// Modelled on <c>FakePresentationSession</c> in com.cuvara.netcode's
    /// <c>Tests/Runtime/GameObjects/PlayModeFakes.cs</c> (internal to the package's tests, so it
    /// cannot be referenced). Input is dropped: the harness sends none, and the presenter it feeds
    /// has no input egress.
    /// </remarks>
    public sealed class SyntheticPresentationSession : IPresentationSession
    {
        /// <summary>The local user id. No entity in the stream has it.</summary>
        public const string LocalUserId = "entity-cap-local";

        /// <summary>The protocol version reported to the presenter (the current wire version).</summary>
        public const uint ProtocolVersion = 3u;

        private readonly object session = new object();

        public SyntheticPresentationSession(int tickRate = EntityCapArgs.DefaultSnapshotHz)
        {
            this.TickRate = (uint)Math.Max(1, tickRate);
        }

        /// <inheritdoc />
        public bool InWorld => true;

        /// <inheritdoc />
        public object Session => this.session;

        /// <inheritdoc />
        public WorldState World { get; } = new WorldState();

        /// <inheritdoc />
        public string UserId => LocalUserId;

        /// <inheritdoc />
        public uint ServerProtocolVersion => ProtocolVersion;

        /// <inheritdoc />
        public uint TickRate { get; }

        /// <inheritdoc />
        public long RoundTripMs => 0L;

        /// <summary>Inputs handed to <see cref="SendInput"/>; always zero in a harness run.</summary>
        public int InputsDropped { get; private set; }

        /// <inheritdoc />
        public void SendInput(InputMessage input)
        {
            this.InputsDropped++;
        }

        /// <inheritdoc />
        /// <remarks>Never raised: a synthetic session never reconnects.</remarks>
        public event Action Reconnected
        {
            add { }
            remove { }
        }
    }
}
#endif
