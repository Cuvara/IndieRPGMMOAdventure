namespace Scripts.Benchmark.EntityCap.Editor
{
    using System;
    using System.Globalization;

    /// <summary>
    /// The entity-cap builder's command line, parsed into the plan it bakes. Pure, so the EditMode
    /// tests run it on string arrays.
    /// </summary>
    /// <remarks>
    /// The builder's flags are spelt <c>-entityCap*</c>, not <c>-bench*</c>: they are read by the
    /// Editor at build time and baked, while the <c>-bench*</c> flags are read by a desktop player
    /// at run time and override the baked values. Keeping the spellings apart means a build command
    /// line can never be mistaken for a run command line.
    /// </remarks>
    public static class EntityCapBuildArgs
    {
        public const string ArmFlag = "-entityCapArm";
        public const string PhasesFlag = "-entityCapPhases";
        public const string WarmupFlag = "-entityCapWarmup";
        public const string SettleFlag = "-entityCapSettle";
        public const string SeedFlag = "-entityCapSeed";
        public const string SnapshotHzFlag = "-entityCapSnapshotHz";
        public const string NoQuitFlag = "-entityCapNoQuit";
        public const string OutputFlag = "-buildOutput";
        public const string DevelopmentFlag = "-development";

        /// <summary>Output root when <see cref="OutputFlag"/> is absent; <c>Builds/</c> is gitignored.</summary>
        public const string DefaultOutputRoot = "Builds/EntityCap";

        /// <summary>
        /// Builds the baked settings from <paramref name="args"/> over the defaults, and validates
        /// them through the same <see cref="EntityCapArgs.Resolve"/> the player runs.
        /// </summary>
        /// <returns>False with <paramref name="error"/> set when any value is invalid.</returns>
        public static bool TryParse(string[] args, out EntityCapBakedSettings baked, out string error)
        {
            baked = new EntityCapBakedSettings();
            error = null;

            var arm = ValueOf(args, ArmFlag);
            if (arm != null)
            {
                if (!EntityCapArgs.TryParseArm(arm, out var parsed))
                {
                    error = $"{ArmFlag} '{arm}' is not '{EntityCapArgs.GameObjectArmName}' or '{EntityCapArgs.DotsArmName}'";
                    return false;
                }

                baked.Arm = EntityCapArgs.NameOf(parsed);
            }

            baked.Phases = ValueOf(args, PhasesFlag) ?? baked.Phases;

            if (!TryFloat(args, WarmupFlag, baked.WarmupSeconds, out var warmup, ref error) ||
                !TryFloat(args, SettleFlag, baked.SettleSeconds, out var settle, ref error) ||
                !TryInt(args, SeedFlag, baked.Seed, out var seed, ref error) ||
                !TryInt(args, SnapshotHzFlag, baked.SnapshotHz, out var hz, ref error))
            {
                return false;
            }

            baked.WarmupSeconds = warmup;
            baked.SettleSeconds = settle;
            baked.Seed = seed;
            baked.SnapshotHz = hz;
            baked.AutoQuit = !HasFlag(args, NoQuitFlag);

            // The player resolves the baked plan with an empty command line on Android; resolving it
            // here the same way refuses a plan the player would refuse, before the expensive part.
            var plan = EntityCapArgs.Resolve(Array.Empty<string>(), baked);
            if (!plan.IsValid)
            {
                error = plan.Error;
                return false;
            }

            return true;
        }

        public static string ValueOf(string[] args, string flag)
        {
            if (args == null)
            {
                return null;
            }

            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.Ordinal) && !string.IsNullOrEmpty(args[i + 1]))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        public static bool HasFlag(string[] args, string flag)
        {
            return args != null && Array.IndexOf(args, flag) >= 0;
        }

        private static bool TryFloat(string[] args, string flag, float fallback, out float value, ref string error)
        {
            var text = ValueOf(args, flag);
            value = fallback;
            if (text == null)
            {
                return true;
            }

            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0f)
            {
                return true;
            }

            error = $"{flag} '{text}' is not a non-negative number";
            return false;
        }

        private static bool TryInt(string[] args, string flag, int fallback, out int value, ref string error)
        {
            var text = ValueOf(args, flag);
            value = fallback;
            if (text == null)
            {
                return true;
            }

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            error = $"{flag} '{text}' is not an integer";
            return false;
        }
    }
}
