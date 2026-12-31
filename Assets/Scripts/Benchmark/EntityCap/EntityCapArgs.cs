namespace Scripts.Benchmark.EntityCap
{
    using System;
    using System.Globalization;
    using Scripts.Benchmark;

    /// <summary>
    /// Resolves an entity-cap run plan from the command line over the baked defaults. Pure, so the
    /// EditMode tests drive it with plain string arrays.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Flags (desktop only; an Android player sees none of them and runs its baked plan):
    /// </para>
    /// <list type="bullet">
    /// <item><description><c>-benchArm gameobject|dots</c> (case-insensitive).</description></item>
    /// <item><description><c>-benchPhases 50:30,100:30,...</c>: the existing recorder syntax, one
    /// <c>ramp-N</c> phase per step.</description></item>
    /// <item><description><c>-benchWarmup S</c>, <c>-benchSettle S</c>, <c>-benchNoQuit</c>: the
    /// existing recorder flags.</description></item>
    /// <item><description><c>-benchSeed N</c>: stream seed (int).</description></item>
    /// <item><description><c>-benchSnapshotHz N</c>: synthetic snapshot rate, at least 1.</description></item>
    /// <item><description><c>-benchMaxFps N</c>: the recorder's sample-buffer bound
    /// (<c>BenchmarkConfig.MaxExpectedFps</c>), at least 30. Default <see cref="DesktopMaxExpectedFps"/>
    /// on desktop, where the harness runs uncapped; the recorder's own default elsewhere.</description></item>
    /// </list>
    /// <para>
    /// <b>A bad value is an error, never a fallback,</b> for the arm, the phases, the seed and the
    /// snapshot rate: a typo that quietly measured the other arm or another ramp would produce a
    /// result file that looks valid and is not. The same holds for <c>-benchMaxFps</c>: a buffer
    /// too small truncates the recording, and the phase aggregates then cover part of a phase only. Warm-up and settle keep the recorder's own rule
    /// (a malformed value falls back), so the existing flags mean what they always meant.
    /// </para>
    /// </remarks>
    public static class EntityCapArgs
    {
        public const string ArmFlag = "-benchArm";
        public const string SeedFlag = "-benchSeed";
        public const string SnapshotHzFlag = "-benchSnapshotHz";
        public const string MaxFpsFlag = "-benchMaxFps";

        /// <summary>
        /// Sample-buffer bound for an uncapped desktop run. The recorder's default (1000) truncated a
        /// 10-entity desktop smoke run; a truncated run's phase aggregates cover part of the phase only.
        /// </summary>
        public const int DesktopMaxExpectedFps = 5000;

        /// <summary>The smallest bound the recorder honours (<c>BenchmarkConfig.MaxExpectedFps</c> is [Min(30)]).</summary>
        public const int MinMaxExpectedFps = 30;

        public const string GameObjectArmName = "gameobject";
        public const string DotsArmName = "dots";

        /// <summary>The prefix of every result label; the arm name follows it.</summary>
        public const string LabelPrefix = "entitycap-";

        /// <summary>
        /// 15 Hz, <c>Shared.GameLogic.Components.GameConstants.DefaultTickRate</c>: the server's
        /// default world rate, and the rate the netcode interpolation defaults are tuned for.
        /// </summary>
        public const int DefaultSnapshotHz = 15;

        /// <summary>Parses an arm name. Accepts <c>gameobject</c> and <c>dots</c>, any case.</summary>
        public static bool TryParseArm(string value, out EntityCapArm arm)
        {
            if (string.Equals(value, GameObjectArmName, StringComparison.OrdinalIgnoreCase))
            {
                arm = EntityCapArm.GameObject;
                return true;
            }

            if (string.Equals(value, DotsArmName, StringComparison.OrdinalIgnoreCase))
            {
                arm = EntityCapArm.Dots;
                return true;
            }

            arm = EntityCapArm.GameObject;
            return false;
        }

        /// <summary>The flag spelling of <paramref name="arm"/>.</summary>
        public static string NameOf(EntityCapArm arm)
        {
            return arm == EntityCapArm.Dots ? DotsArmName : GameObjectArmName;
        }

        /// <summary>The result label of <paramref name="arm"/>, e.g. <c>entitycap-dots</c>.</summary>
        public static string LabelFor(EntityCapArm arm)
        {
            return LabelPrefix + NameOf(arm);
        }

        /// <summary>
        /// Resolves the plan for a desktop player: each flag present in <paramref name="args"/>
        /// overrides its value in <paramref name="baked"/>. Check <see cref="EntityCapPlan.IsValid"/>
        /// before running it.
        /// </summary>
        public static EntityCapPlan Resolve(string[] args, EntityCapBakedSettings baked)
        {
            return Resolve(args, baked, desktop: true);
        }

        /// <summary>
        /// Resolves the plan. <paramref name="desktop"/> selects the default sample-buffer bound:
        /// <see cref="DesktopMaxExpectedFps"/> on desktop, the recorder's own default (0 here) otherwise.
        /// </summary>
        public static EntityCapPlan Resolve(string[] args, EntityCapBakedSettings baked, bool desktop)
        {
            baked = baked ?? new EntityCapBakedSettings();
            var plan = new EntityCapPlan();

            var armText = ValueOf(args, ArmFlag) ?? baked.Arm;
            if (!TryParseArm(armText, out var arm))
            {
                return plan.Fail($"arm '{armText}' is not '{GameObjectArmName}' or '{DotsArmName}' ({ArmFlag})");
            }

            plan.Arm = arm;
            plan.Label = LabelFor(arm);

            var phasesText = ValueOf(args, BenchmarkArgs.PhasesFlag) ?? baked.Phases;
            var phases = BenchmarkArgs.ResolvePhases(new[] { BenchmarkArgs.PhasesFlag, phasesText }, null);
            if (phases == null || phases.Length == 0)
            {
                return plan.Fail($"phases '{phasesText}' are not count:seconds[,count:seconds...] ({BenchmarkArgs.PhasesFlag})");
            }

            plan.Phases = phases;

            var seedText = ValueOf(args, SeedFlag);
            var seed = baked.Seed;
            if (seedText != null &&
                !int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
            {
                return plan.Fail($"seed '{seedText}' is not an integer ({SeedFlag})");
            }

            plan.Seed = seed;

            var hzText = ValueOf(args, SnapshotHzFlag);
            var hz = baked.SnapshotHz;
            if (hzText != null &&
                !int.TryParse(hzText, NumberStyles.Integer, CultureInfo.InvariantCulture, out hz))
            {
                return plan.Fail($"snapshot rate '{hzText}' is not an integer ({SnapshotHzFlag})");
            }

            if (hz < 1)
            {
                return plan.Fail($"snapshot rate {hz} must be at least 1 ({SnapshotHzFlag})");
            }

            plan.SnapshotHz = hz;

            var maxFpsText = ValueOf(args, MaxFpsFlag);
            var maxFps = baked.MaxExpectedFps > 0 ? baked.MaxExpectedFps : (desktop ? DesktopMaxExpectedFps : 0);
            if (maxFpsText != null)
            {
                if (!int.TryParse(maxFpsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxFps))
                {
                    return plan.Fail($"max fps '{maxFpsText}' is not an integer ({MaxFpsFlag})");
                }

                if (maxFps < MinMaxExpectedFps)
                {
                    return plan.Fail($"max fps {maxFps} must be at least {MinMaxExpectedFps} ({MaxFpsFlag})");
                }
            }

            plan.MaxExpectedFps = maxFps;
            plan.WarmupSeconds = BenchmarkArgs.ResolveFloat(args, BenchmarkArgs.WarmupFlag, baked.WarmupSeconds);
            plan.SettleSeconds = BenchmarkArgs.ResolveFloat(args, BenchmarkArgs.SettleFlag, baked.SettleSeconds);
            plan.AutoQuit = baked.AutoQuit && !BenchmarkArgs.HasFlag(args, BenchmarkArgs.NoQuitFlag);
            return plan;
        }

        private static string ValueOf(string[] args, string flag)
        {
            if (args == null)
            {
                return null;
            }

            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(args[i + 1]))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
