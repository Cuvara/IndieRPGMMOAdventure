#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap
{
    using System;

    /// <summary>
    /// One presentation path under test. The boot component feeds the shared stream into the
    /// session's world, then calls <see cref="Tick"/>; an arm presents that world and nothing else.
    /// </summary>
    public interface IEntityCapArm : IDisposable
    {
        EntityCapArm Arm { get; }

        /// <summary>Views live right now, as the arm itself counts them (for the log line).</summary>
        int LiveViews { get; }

        /// <summary>
        /// Builds the arm. <paramref name="peakCount"/> is the ramp's largest count: both arms
        /// prewarm that many views per kind so pool growth never lands in a measured phase.
        /// </summary>
        /// <returns>False when the arm cannot run; the reason was logged.</returns>
        bool Install(SyntheticPresentationSession session, UnityEngine.Transform viewRoot, int peakCount);

        /// <summary>Called once per frame from the boot component's <c>Update</c>, after the stream was applied.</summary>
        void Tick(float deltaSeconds);
    }
}
#endif
