namespace Scripts.DI.Matchmaking
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Scripts.UI.Social.Matchmaking;
    using UnityEngine;

    /// <summary>
    /// The matchmaking screen's content ids, read once from configuration: the command-line flag
    /// <see cref="Flag"/> or the environment variable <see cref="EnvironmentVariable"/>, a
    /// comma-separated list such as <c>dungeon_01,arena_duel</c>. No content id is built in.
    /// </summary>
    /// <remarks>
    /// <para><b>Source.</b> The flag wins when it is present with a non-empty value; otherwise the
    /// variable is read. Android also reads the activity intent's <c>unity</c> string extra.
    /// Nothing configured gives an empty list and disables Queue with a player-facing message.</para>
    /// <para><b>Clean-up.</b> Each id is trimmed, empty entries are dropped, duplicates are removed
    /// (ordinal, first occurrence kept, so the order is the configured order) and an id that does not
    /// match <c>^[A-Za-z0-9_.-]{1,64}$</c> is dropped. Dropped invalid ids are reported with one warning
    /// that gives their count and never their text.</para>
    /// <para><b>The server decides.</b> The list limits UI selections. The server's <c>MATCHMAKING_CONTENT</c> is
    /// empty by default and refuses every ticket until it names content; an id listed here that the
    /// server does not know is refused there. See docs/UI-ARCHITECTURE.md "Matchmaking screen".</para>
    /// </remarks>
    public sealed class ConfiguredMatchmakingContentCatalog : IMatchmakingContentCatalog
    {
        /// <summary>The command-line flag: <c>-cuvara-matchmaking-content a,b,c</c>.</summary>
        public const string Flag = "-cuvara-matchmaking-content";

        /// <summary>The environment variable fallback.</summary>
        public const string EnvironmentVariable = "CUVARA_MATCHMAKING_CONTENT";

        /// <summary>The longest content id the server accepts.</summary>
        public const int MaxIdLength = 64;

        private readonly IReadOnlyList<string> contentIds;

        /// <summary>Reads the process's command line and environment.</summary>
        [VContainer.Inject]
        public ConfiguredMatchmakingContentCatalog()
            : this(ProcessArguments, Environment.GetEnvironmentVariable, Debug.LogWarning)
        {
        }

        /// <summary>Reads from the given sources; for EditMode tests.</summary>
        /// <param name="arguments">The command-line arguments; null is treated as none.</param>
        /// <param name="environment">Reads an environment variable; null is treated as none set.</param>
        /// <param name="warn">Receives the invalid-id warning; null drops it.</param>
        public ConfiguredMatchmakingContentCatalog(
            Func<string[]> arguments,
            Func<string, string> environment,
            Action<string> warn)
        {
            this.contentIds = Read(arguments, environment, warn);
        }

        /// <inheritdoc />
        public IReadOnlyList<string> ContentIds => this.contentIds;

        /// <summary>True when <paramref name="id"/> matches <c>^[A-Za-z0-9_.-]{1,64}$</c>.</summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength) return false;

            for (var i = 0; i < id.Length; i++)
            {
                var c = id[i];
                var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == '_' || c == '.' || c == '-';
                if (!ok) return false;
            }

            return true;
        }

        private static IReadOnlyList<string> Read(
            Func<string[]> arguments,
            Func<string, string> environment,
            Action<string> warn)
        {
            var raw = FromFlag(Safe(arguments)) ?? FromEnvironment(environment);
            if (string.IsNullOrEmpty(raw)) return Array.Empty<string>();

            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var invalid = 0;
            foreach (var part in raw.Split(','))
            {
                var id = part.Trim();
                if (id.Length == 0) continue;

                if (!IsValidId(id))
                {
                    invalid++;
                    continue;
                }

                if (seen.Add(id)) ids.Add(id);
            }

            if (invalid > 0)
            {
                warn?.Invoke(
                    $"[Matchmaking] dropped {invalid} content id(s) that do not match ^[A-Za-z0-9_.-]{{1,{MaxIdLength}}}$ " +
                    $"from {Flag} / {EnvironmentVariable}.");
            }

            return ids.AsReadOnly();
        }

        private static string FromFlag(string[] args)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], Flag, StringComparison.Ordinal) && !string.IsNullOrEmpty(args[i + 1]))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        private static string FromEnvironment(Func<string, string> environment)
        {
            if (environment == null) return null;

            try
            {
                return environment(EnvironmentVariable);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string[] Safe(Func<string[]> arguments)
        {
            try
            {
                return arguments?.Invoke() ?? Array.Empty<string>();
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        }

        private static string[] ProcessArguments() =>
            ReadLaunchArguments(Environment.GetCommandLineArgs, AndroidUnityArguments);

        /// <summary>
        /// Combines ordinary process arguments with Android's adb launch arguments, keeping process
        /// flags first. The injected intent source lets EditMode tests exercise the Android path.
        /// </summary>
        public static string[] ReadLaunchArguments(Func<string[]> processArguments, Func<string> unityIntentExtra)
        {
            var args = new List<string>(Safe(processArguments));
            string extra;
            try { extra = unityIntentExtra?.Invoke(); }
            catch (Exception) { extra = null; }
            if (string.IsNullOrWhiteSpace(extra)) return args.ToArray();

            var word = new StringBuilder();
            var quote = '\0';
            foreach (var c in extra)
            {
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    else word.Append(c);
                }
                else if (c == '\'' || c == '"') quote = c;
                else if (char.IsWhiteSpace(c))
                {
                    if (word.Length == 0) continue;
                    args.Add(word.ToString());
                    word.Clear();
                }
                else word.Append(c);
            }

            // Ignore an unterminated quoted token rather than guessing its value.
            if (quote == '\0' && word.Length > 0) args.Add(word.ToString());
            return args.ToArray();
        }

        private static string AndroidUnityArguments()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity?.Call<AndroidJavaObject>("getIntent"))
            {
                return intent?.Call<string>("getStringExtra", "unity");
            }
#else
            return null;
#endif
        }
    }
}
