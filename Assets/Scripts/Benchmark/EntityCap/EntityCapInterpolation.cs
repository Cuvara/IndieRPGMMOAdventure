#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap
{
    using Cuvara.Netcode.Interpolation;

    /// <summary>The remote-interpolation tuning both arms' binders are built with.</summary>
    public static class EntityCapInterpolation
    {
        /// <summary>
        /// Same value as <c>EcsSessionInstallation.RemoteTeleportSpeed</c> in the shipped DOTS path:
        /// a last segment faster than this is a teleport and is not extrapolated.
        /// </summary>
        public const double RemoteTeleportSpeed = 15.0;

        /// <summary>
        /// <see cref="InterpolationConfig.Default"/> with the teleport guard the client's DOTS path
        /// sets, so the two arms interpolate identically and the DOTS arm matches what ships.
        /// </summary>
        public static InterpolationConfig Config
        {
            get
            {
                var config = InterpolationConfig.Default;
                config.MaxExtrapolationSpeed = RemoteTeleportSpeed;
                return config;
            }
        }
    }
}
#endif
