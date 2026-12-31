namespace Scripts.Benchmark.EntityCap
{
    using System;
    using UnityEngine;

    /// <summary>
    /// The run plan baked into the generated boot scene by <c>EntityCapPlayerBuilder</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why baked.</b> Command-line extras do not reach an Android player: an app started from
    /// the launcher or by <c>adb shell am start</c> sees no <c>-benchArm</c> or <c>-benchPhases</c>.
    /// The builder therefore writes the whole plan into a serialized field of the boot scene's
    /// <see cref="EntityCapBoot"/>, so an Android player runs exactly the plan it was built with.
    /// One player is built per arm.
    /// </para>
    /// <para>
    /// On desktop the same values are the defaults, and each command-line flag in
    /// <see cref="EntityCapArgs"/> overrides its own value.
    /// </para>
    /// </remarks>
    [Serializable]
    public sealed class EntityCapBakedSettings
    {
        /// <summary>The default ramp: five counts, 30 s each.</summary>
        public const string DefaultPhases = "50:30,100:30,200:30,400:30,800:30";

        /// <summary>Default stream seed. Any fixed value works; this one is recorded with every result.</summary>
        public const int DefaultSeed = 1729;

        [Tooltip("gameobject or dots.")]
        public string Arm = EntityCapArgs.GameObjectArmName;

        [Tooltip("Ramp in -benchPhases syntax: count:seconds,count:seconds,...")]
        public string Phases = DefaultPhases;

        [Min(0f)]
        public float WarmupSeconds = 10f;

        [Min(0f)]
        public float SettleSeconds = 3f;

        public int Seed = DefaultSeed;

        [Tooltip("Synthetic snapshots per second. 15 = GameConstants.DefaultTickRate, the server's default world rate.")]
        [Min(1)]
        public int SnapshotHz = EntityCapArgs.DefaultSnapshotHz;

        [Tooltip("Recorder sample-buffer bound (BenchmarkConfig.MaxExpectedFps). 0 = 5000 on desktop, " +
                 "the recorder's default (1000) on mobile, where the display paces the frame rate.")]
        [Min(0)]
        public int MaxExpectedFps;

        [Tooltip("Quit the player when the run completes. Ignored in the Editor.")]
        public bool AutoQuit = true;

        /// <summary>A copy, so a caller can change it without touching the serialized instance.</summary>
        public EntityCapBakedSettings Clone()
        {
            return (EntityCapBakedSettings)this.MemberwiseClone();
        }
    }
}
