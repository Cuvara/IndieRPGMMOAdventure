using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build-time gate for the Shared.GameLogic identity: the id this build compiles in
/// (<c>Shared.GameLogic.SglIdentity.Id</c>) must equal the id the target stack runs, or every
/// join would fail with a version mismatch on a player that built fine.
/// </summary>
/// <remarks>
/// The expected id comes from <c>-expectedSglId &lt;id&gt;</c> (CI passes the target stack's id
/// without editing JSON) or from <c>backend.expectedSglId</c> in the BuildConfig profile selected
/// by <c>-backendProfile</c> / <c>BUILD_BACKEND_PROFILE</c>. The flag wins. Neither present, or
/// the profile key empty: one log line and the build goes on.
///
/// Like <see cref="DotsViewLibraryBuildCheck"/> it runs twice on a CI build on purpose:
/// <see cref="PlayerBuilder"/> calls <see cref="Run"/> before <c>BuildPipeline.BuildPlayer</c> so
/// the message precedes the expensive part, and <see cref="IPreprocessBuildWithReport"/> covers
/// builds started any other way. Both paths are cheap.
/// </remarks>
public sealed class SglIdentityBuildCheck : IPreprocessBuildWithReport
{
    /// <summary>BuildConfig metadata key holding the expected id.</summary>
    public const string ExpectedIdKey = "backend.expectedSglId";

    /// <summary>Command-line flag that overrides <see cref="ExpectedIdKey"/>.</summary>
    public const string OverrideFlag = "-expectedSglId";

    // \z, not $: .NET lets $ match before a trailing newline, which would pass "<id>\n".
    private const string IdPattern = @"^sgl1-sha256:[0-9a-f]{64}\z";
    private const string Tag = "[SglIdentityBuildCheck] ";

    private static readonly Regex IdFormat = new Regex(IdPattern, RegexOptions.CultureInvariant);

    public enum Outcome
    {
        /// <summary>No expected id configured; nothing was compared.</summary>
        Skipped,
        /// <summary>The expected id equals the compiled-in id.</summary>
        Match,
        /// <summary>The expected id differs from the compiled-in id.</summary>
        Mismatch,
    }

    /// <summary>What a check concluded and the one line to log (or throw) for it.</summary>
    public readonly struct Result
    {
        public Result(Outcome outcome, string message)
        {
            Outcome = outcome;
            Message = message;
        }

        public Outcome Outcome { get; }
        public string Message { get; }
    }

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) => Run(PlayerBuilder.ResolveBackendEnvironment());

    /// <summary>
    /// Checks the compiled-in id against the expected one for <paramref name="environment"/>
    /// (a BuildConfig name, or <c>null</c> when no profile is selected). Throws
    /// <see cref="BuildFailedException"/> on a mismatch or a malformed expected id.
    /// </summary>
    public static void Run(string environment)
    {
        Result result;
        try
        {
            result = Check(
                Environment.GetCommandLineArgs(),
                environment,
                global::Shared.GameLogic.SglIdentity.Id,
                global::Shared.GameLogic.SglIdentity.Version,
                ReadBuildConfig);
        }
        catch (InvalidOperationException e)
        {
            // Malformed id or unusable environment name: same failure type as a mismatch.
            throw new BuildFailedException(Tag + e.Message);
        }

        if (result.Outcome == Outcome.Mismatch) throw new BuildFailedException(result.Message);
        Debug.Log(result.Message);
    }

    /// <summary>
    /// Resolves the expected id (flag, then profile) and compares it. No Editor or file access
    /// beyond <paramref name="readBuildConfig"/>, which maps a BuildConfig name such as
    /// <c>base</c> to that file's text, so tests drive every branch.
    /// </summary>
    /// <exception cref="InvalidOperationException">The expected id is malformed, or
    /// <paramref name="environment"/> is not a plain name.</exception>
    internal static Result Check(string[] args, string environment, string actual, string version,
        Func<string, string> readBuildConfig)
    {
        string flagValue = PlayerBuilder.ReadArg(args ?? Array.Empty<string>(), OverrideFlag);
        if (flagValue != null)
        {
            ValidateExpectedId(OverrideFlag, flagValue);
            return Evaluate(flagValue, actual, version, "the " + OverrideFlag + " command-line flag");
        }

        if (string.IsNullOrEmpty(environment))
        {
            return new Result(Outcome.Skipped,
                Tag + "skipped: no build profile (-backendProfile / BUILD_BACKEND_PROFILE) and no " +
                OverrideFlag + ", so there is no expected id to compare.");
        }

        BackendProfileBaker.ValidateEnvironmentName(environment);
        string file = "BuildConfig/" + environment + ".json";
        string overlayJson = readBuildConfig(environment);
        if (overlayJson == null)
            throw new InvalidOperationException(file + " not found; the build profile '" + environment + "' does not exist.");
        // Optional machine-local overlay (BuildConfig/<environment>.local.json); null when absent.
        string expected = BackendProfileBaker.ExpectedSglId(readBuildConfig("base"), overlayJson,
            readBuildConfig(environment + ".local"));
        if (expected == null)
        {
            return new Result(Outcome.Skipped,
                Tag + "skipped: " + ExpectedIdKey + " is not set for build profile '" + environment +
                "' (" + file + " merged over BuildConfig/base.json, plus the optional BuildConfig/" + environment + ".local.json).");
        }

        return Evaluate(expected, actual, version, ExpectedIdKey + " in " + file);
    }

    /// <summary>
    /// Pure comparison. <paramref name="expected"/> empty means skip; otherwise it must be a
    /// well-formed id. <paramref name="source"/> names where the expected id came from, for the
    /// message.
    /// </summary>
    /// <exception cref="InvalidOperationException"><paramref name="expected"/> is not a well-formed id.</exception>
    internal static Result Evaluate(string expected, string actual, string version, string source)
    {
        if (string.IsNullOrEmpty(expected))
        {
            return new Result(Outcome.Skipped,
                Tag + "skipped: no expected id given (" + source + ").");
        }

        ValidateExpectedId(source, expected);
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return new Result(Outcome.Match,
                Tag + "match: SglIdentity.Id " + actual + " (Shared.GameLogic " + version +
                ") equals the expected id from " + source + ".");
        }

        return new Result(Outcome.Mismatch,
            Tag + "SGL id mismatch.\n" +
            "  expected: " + expected + "  (from " + source + ")\n" +
            "  actual:   " + actual + "  (Shared.GameLogic SglIdentity.Version " + version + ", compiled into this build)\n" +
            "This player would be refused at join by a stack that runs the expected Shared.GameLogic.\n" +
            "Fix: move the com.rpgmmo.shared-gamelogic pin (Packages/manifest.json AND Packages/packages-lock.json) " +
            "to the pin line of the stack release shown in StudioHub, or, if this build is meant for a different " +
            "stack, update " + ExpectedIdKey + " (or pass the right " + OverrideFlag + ").");
    }

    /// <summary>
    /// Accepts an empty value (meaning "no check") or an id of the form
    /// <c>sgl1-sha256:&lt;64 lowercase hex&gt;</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Names <paramref name="key"/> and the expected shape.</exception>
    internal static void ValidateExpectedId(string key, string value)
    {
        if (string.IsNullOrEmpty(value) || IdFormat.IsMatch(value)) return;
        throw new InvalidOperationException(
            key + " is not a valid SGL id: '" + value + "'. Expected sgl1-sha256:<64 lowercase hex characters> " +
            "(the value of Shared.GameLogic SglIdentity.Id, shown in StudioHub and in the game server /status sgl.id).");
    }

    private static string ReadBuildConfig(string name)
    {
        string path = Path.Combine(Application.dataPath, "../BuildConfig", name + ".json");
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }
}
