namespace TestLab
{
    using System;
    using System.Collections.Generic;

    /// <summary>When the command-line screen list starts running.</summary>
    public enum ScreenCapturePhase
    {
        /// <summary>After <c>NetworkClient.State</c> first reaches <c>InWorld</c>. The default.</summary>
        InWorld,

        /// <summary>As soon as the main scene's navigator can be resolved, before authentication finishes.</summary>
        PreAuth,
    }

    /// <summary>
    /// Parses <c>-testlab-open-screens &lt;key[=model],key[=model],...&gt;</c> and
    /// <c>-testlab-open-screens-phase pre_auth|in_world</c> (docs/TESTLAB.md, "Screen capture").
    /// </summary>
    public static class ScreenCaptureArgs
    {
        public const string OpenScreensArg = "-testlab-open-screens";
        public const string PhaseArg = "-testlab-open-screens-phase";

        public const string InWorldValue = "in_world";
        public const string PreAuthValue = "pre_auth";

        /// <summary>
        /// Parses the two argument values (null when the argument is absent). With no keys the
        /// feature is unused and the result is true with an empty list, whatever the phase says.
        /// An unknown phase with keys present is refused: guessing a timing would capture a
        /// different moment than the one asked for.
        /// </summary>
        /// <param name="keysArg">
        /// Comma-separated screen entries, each <c>key</c> or <c>key=model</c> (the model is a string
        /// and cannot contain a comma). Entries are trimmed, empty ones dropped, repeats kept once.
        /// An entry whose model is empty is kept as written and reported when its turn comes.
        /// </param>
        /// <param name="phaseArg">Phase name, case-insensitive; null or blank means <see cref="ScreenCapturePhase.InWorld"/>.</param>
        public static bool TryParse(string keysArg, string phaseArg, out List<string> keys, out ScreenCapturePhase phase, out string error)
        {
            keys = new List<string>();
            phase = ScreenCapturePhase.InWorld;
            error = null;

            if (!string.IsNullOrWhiteSpace(keysArg))
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string part in keysArg.Split(','))
                {
                    string raw = part.Trim();
                    if (raw.Length == 0)
                    {
                        continue;
                    }

                    // Normalised ("Shop = a" and "Shop=a" are one entry); a malformed one stays as written.
                    ScreenRequest request = ScreenRequest.Parse(raw);
                    string entry = request.Error == null ? request.ToString() : raw;
                    if (seen.Add(entry))
                    {
                        keys.Add(entry);
                    }
                }
            }

            if (keys.Count == 0)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(phaseArg))
            {
                return true;
            }

            string value = phaseArg.Trim();
            if (string.Equals(value, InWorldValue, StringComparison.OrdinalIgnoreCase))
            {
                phase = ScreenCapturePhase.InWorld;
                return true;
            }

            if (string.Equals(value, PreAuthValue, StringComparison.OrdinalIgnoreCase))
            {
                phase = ScreenCapturePhase.PreAuth;
                return true;
            }

            keys.Clear();
            error = $"{PhaseArg} '{phaseArg}' is not '{PreAuthValue}' or '{InWorldValue}'";
            return false;
        }
    }
}
