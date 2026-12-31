namespace Scripts.Benchmark.EntityCap
{
    using System;
    using System.Text;
    using Scripts.Benchmark;

    /// <summary>A resolved entity-cap run plan (see <see cref="EntityCapArgs.Resolve"/>).</summary>
    public sealed class EntityCapPlan
    {
        public EntityCapArm Arm { get; internal set; }

        /// <summary>The result label, <c>entitycap-gameobject</c> or <c>entitycap-dots</c>.</summary>
        public string Label { get; internal set; } = string.Empty;

        public BenchmarkPhase[] Phases { get; internal set; } = Array.Empty<BenchmarkPhase>();

        public float WarmupSeconds { get; internal set; }

        public float SettleSeconds { get; internal set; }

        public int Seed { get; internal set; }

        public int SnapshotHz { get; internal set; }

        public bool AutoQuit { get; internal set; }

        /// <summary>
        /// The recorder's sample-buffer bound (<c>BenchmarkConfig.MaxExpectedFps</c>); 0 keeps the
        /// recorder's default.
        /// </summary>
        public int MaxExpectedFps { get; internal set; }

        /// <summary>Why the plan cannot run; null when it can.</summary>
        public string Error { get; private set; }

        public bool IsValid => this.Error == null;

        /// <summary>The largest entity count of any phase: what both arms prewarm to.</summary>
        public int PeakCount
        {
            get
            {
                var peak = 0;
                foreach (var phase in this.Phases)
                {
                    if (phase != null && phase.EntityCount > peak)
                    {
                        peak = phase.EntityCount;
                    }
                }

                return peak;
            }
        }

        /// <summary>The phases in <c>-benchPhases</c> syntax, for the log line.</summary>
        public string PhasesText
        {
            get
            {
                var text = new StringBuilder();
                foreach (var phase in this.Phases)
                {
                    if (text.Length > 0)
                    {
                        text.Append(',');
                    }

                    text.Append(phase.EntityCount).Append(':').Append(phase.Seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }

                return text.ToString();
            }
        }

        internal EntityCapPlan Fail(string error)
        {
            this.Error = error;
            return this;
        }
    }
}
