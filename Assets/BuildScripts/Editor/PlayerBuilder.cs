using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Editor entry point for building a standalone player from CI.
/// Invoked by the unity-build-workflows toolkit's self-hosted (local) lane via
/// <c>-executeMethod PlayerBuilder.Build</c>. The workflow first switches the
/// active build target with <c>-buildTarget</c>, so this method builds for
/// <see cref="EditorUserBuildSettings.activeBuildTarget"/>.
///
/// Output goes to <c>&lt;BUILD_OUTPUT_DIR&gt;/&lt;target&gt;/</c> (default
/// <c>build/&lt;target&gt;/</c>, relative to the working directory) so the
/// toolkit's <c>Upload build artifact</c> step (path <c>build/</c>) collects it.
/// Optional <c>-backendProfile &lt;environment&gt;</c> (fallback <c>BUILD_BACKEND_PROFILE</c>)
/// bakes BuildConfig backend metadata for this player and removes it after building.
/// </summary>
public static class PlayerBuilder
{
    public static void Build()
    {
        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;

        if (target == BuildTarget.Android)
        {
            ConfigureAndroidFromEnvironment();
        }

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            throw new Exception(
                "[PlayerBuilder] No enabled scenes in Build Settings. " +
                "Add at least one scene under File > Build Settings.");
        }

        // An enabled scene that is not on disk is NOT caught by BuildPipeline: it builds a
        // player containing the scenes it could find and reports success, so the failure
        // arrives later as a player that boots into nothing.
        //
        // This is not hypothetical. The enabled set named
        // "Assets/Samples/Cuvara Netcode/0.28.1/DOTS Sample/Scenes/DOTSSample.unity" for as
        // long as it took someone to notice; the sample had been re-imported at 0.35.0 and
        // the 0.28.1 folder no longer held a DOTS Sample at all (#124). Anything building
        // from the enabled set was building a path to nothing, silently.
        //
        // An imported sample is also usually UNTRACKED, so "it exists here" does not mean it
        // exists on the machine that runs CI -- which is why a builder that wants a sample
        // scene should name it, as PlayClientBuilder does, rather than rely on this set.
        string[] missing = scenes.Where(path => !File.Exists(path)).ToArray();
        if (missing.Length > 0)
        {
            throw new Exception(
                "[PlayerBuilder] Enabled scenes that are not on disk:\n  " +
                string.Join("\n  ", missing) +
                "\n\nBuildPipeline would skip these and report success, producing a player " +
                "that boots into nothing. Fix the path under File > Build Settings, or " +
                "remove the entry. If the scene belongs to an imported sample, note that " +
                "the import is usually untracked and therefore absent on CI -- name it in a " +
                "builder instead (see PlayClientBuilder).");
        }

        scenes = ApplyBootSceneOverride(scenes, ReadArg("-bootScene"));

        // Same reason, and not behind CUVARA_DOTS: a player compiled against a Shared.GameLogic
        // the target stack does not run fails every join with a version mismatch.
        SglIdentityBuildCheck.Run(ResolveBackendEnvironment());

#if CUVARA_DOTS
        // Before the expensive part: a view library with a missing or mismatched key is a
        // player whose entities never appear, and the message should not wait for a full build.
        DotsViewLibraryBuildCheck.Run();
#endif

        string outputRoot = ReadArg("-buildOutput")
                            ?? Environment.GetEnvironmentVariable("BUILD_OUTPUT_DIR");
        if (string.IsNullOrEmpty(outputRoot))
        {
            outputRoot = "build";
        }

        string productName = string.IsNullOrEmpty(PlayerSettings.productName)
            ? "Build"
            : string.Concat(PlayerSettings.productName.Split(Path.GetInvalidFileNameChars()));

        string targetDir = Path.Combine(outputRoot, target.ToString());
        Directory.CreateDirectory(targetDir);

        string locationPath = LocationFor(target, targetDir, productName);

        Debug.Log($"[PlayerBuilder] Building {target} -> {locationPath} " +
                  $"({scenes.Length} scene(s))");

        // -development: BuildOptions.Development, for runs that need profiler counters in
        // the player — the device benchmark (docs/DEVICE-BENCHMARK.md) is the consumer.
        // Absent, the build is exactly what it always was.
        BuildOptions buildOptions = BuildOptions.None;
        if (HasArg("-development"))
        {
            buildOptions |= BuildOptions.Development;
            Debug.Log("[PlayerBuilder] -development set -> development build");
        }

        // -extraDefines A;B: scripting defines for THIS build only (BuildPlayerOptions,
        // not PlayerSettings, so nothing is written to ProjectSettings). The rpg-factory
        // testlab passes CUVARA_TESTLAB, which is the only thing that compiles the test-only
        // NDC.TestLab assembly into a player. Absent, the build is exactly what it always was.
        string[] extraDefines = ParseDefines(ReadArg("-extraDefines"));
        if (extraDefines.Length > 0)
        {
            Debug.Log($"[PlayerBuilder] -extraDefines -> {string.Join(";", extraDefines)}");
        }

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = locationPath,
            target = target,
            targetGroup = BuildPipeline.GetBuildTargetGroup(target),
            options = buildOptions,
            extraScriptingDefines = extraDefines,
        };

        // -backendProfile environment: bake backend defaults from BuildConfig for THIS build.
        // The flag takes precedence over BUILD_BACKEND_PROFILE. Absent, nothing is baked.
        string backendEnvironment = ResolveBackendEnvironment();
        bool bakeBackend = !string.IsNullOrEmpty(backendEnvironment);
        BuildReport report;
        try
        {
            if (bakeBackend) BackendProfileBaker.Bake(backendEnvironment);
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            // Also runs when baking/importing or BuildPlayer throws, so secrets do not linger.
            if (bakeBackend) BackendProfileBaker.Cleanup();
        }
        BuildSummary summary = report.summary;

        if (summary.result != BuildResult.Succeeded)
        {
            throw new Exception(
                $"[PlayerBuilder] Build {summary.result} for {target}: " +
                $"{summary.totalErrors} error(s).");
        }

        // summary.totalSize is the build's UNCOMPRESSED content, not the artefact. Reporting
        // it as "N bytes -> <path>" said 2175682249 for a 70 MB apk -- a consistent number
        // about the wrong object, which is the hardest kind of wrong to notice. Report both,
        // each labelled, and read the artefact's size from disk.
        long onDisk = File.Exists(locationPath) ? new FileInfo(locationPath).Length : -1;
        string onDiskText = onDisk >= 0 ? $"{onDisk} bytes" : "MISSING";
        Debug.Log(
            $"[PlayerBuilder] Build succeeded: {locationPath} is {onDiskText} " +
            $"(uncompressed content {summary.totalSize} bytes)");

        // An apk or aab that the report called a success but that is not on disk has happened
        // on this project in the Windows IL2CPP case (exit 0, plausible .exe, no
        // GameAssembly.dll). Fail here rather than let a later step discover it.
        if (onDisk < 0)
        {
            throw new Exception(
                $"[PlayerBuilder] Build reported {summary.result} but produced no file at " +
                $"{locationPath}.");
        }
    }

    /// <summary>
    /// Moves <paramref name="bootScene"/> to index 0 of <paramref name="scenes"/>, leaving the
    /// relative order of everything else intact. Returns <paramref name="scenes"/> unchanged when
    /// no override was given.
    /// </summary>
    /// <remarks>
    /// Index 0 is the scene the player boots, so the build-settings order alone decides it. The
    /// release build must boot <c>Assets/Scenes/MainScene.unity</c>, while the three-client
    /// multiplayer harness documented in CLAUDE.md needs a player that boots the netcode DOTS
    /// sample. Both scenes stay enabled and shipped; this flag picks which one starts, so the
    /// harness no longer needs the build settings edited (and committed) to work.
    ///
    /// The value is matched against the exact scene path as it appears in Build Settings. A
    /// scene that is NOT in the enabled set but exists on disk is prepended for this build
    /// only — that is how harness-only scenes (the device benchmark,
    /// <c>docs/DEVICE-BENCHMARK.md</c>) boot without ever being enabled, and therefore without
    /// ever shipping in a release build. A path that matches nothing at all is still a hard
    /// error rather than a silent no-op: silently building the wrong boot scene is the failure
    /// this flag exists to prevent.
    /// </remarks>
    /// <summary>
    /// Splits a <c>-extraDefines</c> value on <c>;</c> or <c>,</c>, trims, drops empties and
    /// duplicates. Refuses a name that is not a valid C# identifier: a define with a space or a
    /// dash compiles as nothing and the asmdef it was meant to switch on stays off silently.
    /// </summary>
    internal static string[] ParseDefines(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        foreach (string raw in value.Split(';', ','))
        {
            string name = raw.Trim();
            if (name.Length == 0 || result.Contains(name))
            {
                continue;
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                throw new ArgumentException(
                    $"[PlayerBuilder] -extraDefines: '{name}' is not a valid scripting define name.");
            }

            result.Add(name);
        }

        return result.ToArray();
    }

    internal static string[] ApplyBootSceneOverride(string[] scenes, string bootScene)
    {
        if (string.IsNullOrEmpty(bootScene))
        {
            return scenes;
        }

        string normalized = bootScene.Replace('\\', '/');
        int index = Array.FindIndex(scenes,
            s => string.Equals(s, normalized, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
        {
            if (!File.Exists(normalized))
            {
                throw new Exception(
                    $"[PlayerBuilder] -bootScene '{bootScene}' is neither an enabled scene in " +
                    $"Build Settings nor a scene file on disk. Enabled scenes: " +
                    $"{string.Join(", ", scenes)}");
            }

            var prepended = new string[scenes.Length + 1];
            prepended[0] = normalized;
            Array.Copy(scenes, 0, prepended, 1, scenes.Length);
            Debug.Log($"[PlayerBuilder] -bootScene '{normalized}' is not in Build Settings; " +
                      "prepending it for this build only.");
            return prepended;
        }

        if (index == 0)
        {
            Debug.Log($"[PlayerBuilder] -bootScene '{normalized}' is already index 0.");
            return scenes;
        }

        var reordered = new string[scenes.Length];
        reordered[0] = scenes[index];
        int write = 1;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (i != index)
            {
                reordered[write++] = scenes[i];
            }
        }

        Debug.Log($"[PlayerBuilder] -bootScene '{normalized}' moved to index 0 " +
                  $"(was index {index}).");
        return reordered;
    }

    /// <summary>The BuildConfig environment to bake and gate on: <c>-backendProfile</c>, else
    /// <c>BUILD_BACKEND_PROFILE</c>, else <c>null</c>. The rule lives in
    /// <see cref="BackendProfileBaker.ResolveEnvironment"/>.</summary>
    internal static string ResolveBackendEnvironment() =>
        BackendProfileBaker.ResolveEnvironment(ReadArg, Environment.GetEnvironmentVariable);

    /// <summary>Reads <c>&lt;flag&gt; &lt;value&gt;</c> off the Editor's command line; null when absent.</summary>
    /// <remarks>
    /// <c>BUILD_OUTPUT_DIR</c> alone is not enough when the build is driven from WSL:
    /// exporting a variable in a WSL shell does not put it in the environment of a
    /// Windows <c>Unity.exe</c>, so the output silently landed in the default
    /// <c>build/</c> instead of where the caller asked. A command-line flag crosses that
    /// boundary. The environment variable still works and still wins nothing — the flag
    /// takes precedence, everything else is unchanged.
    /// </remarks>
    private static string ReadArg(string flag) => ReadArg(Environment.GetCommandLineArgs(), flag);

    /// <summary>The pure half of <see cref="ReadArg(string)"/>, so the parsing can be
    /// tested without an Editor process to own a command line.</summary>
    internal static string ReadArg(string[] args, string flag)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(args[i + 1]))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    /// <summary>True when <paramref name="flag"/> appears on the Editor's command line (valueless flag).</summary>
    private static bool HasArg(string flag) => HasArg(Environment.GetCommandLineArgs(), flag);

    /// <summary>The pure half of <see cref="HasArg(string)"/>.</summary>
    internal static bool HasArg(string[] args, string flag)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // Optional env-driven Android configuration, used by the release-signing lane
    // to produce a .aab signed with a specific keystore without touching
    // ProjectSettings. Every variable is optional and backward-compatible:
    // when unset, the project's existing Build Settings / ProjectSettings
    // values are left untouched.
    //   ANDROID_APP_BUNDLE=1                 -> EditorUserBuildSettings.buildAppBundle = true
    //   ANDROID_KEYSTORE=<path>               -> useCustomKeystore + keystoreName
    //   ANDROID_KEYSTORE_PASS=<pass>           -> keystorePass
    //   ANDROID_KEYALIAS_NAME=<alias>          -> keyaliasName
    //   ANDROID_KEYALIAS_PASS=<pass>           -> keyaliasPass
    private static void ConfigureAndroidFromEnvironment()
    {
        string appBundle = Environment.GetEnvironmentVariable("ANDROID_APP_BUNDLE");
        if (!string.IsNullOrEmpty(appBundle) && (appBundle == "1" ||
            appBundle.Equals("true", StringComparison.OrdinalIgnoreCase)))
        {
            EditorUserBuildSettings.buildAppBundle = true;
            Debug.Log("[PlayerBuilder] ANDROID_APP_BUNDLE set -> building .aab");
        }

        // ANDROID_ABIS picks the native architectures IL2CPP emits, comma-separated.
        // Unset keeps whatever the project has (ARMv7 + ARM64 today). Unity 6000.6 no
        // longer supports Android x86_64; older Editors still accept it for emulators.
        //
        // This option supports older Editors and x86_64 emulator images. On Unity 6000.6,
        // use an arm64 emulator image or an older Editor instead.
        string abis = Environment.GetEnvironmentVariable("ANDROID_ABIS");
        if (!string.IsNullOrEmpty(abis))
        {
            AndroidArchitecture selected = AndroidArchitecture.None;
            foreach (string raw in abis.Split(','))
            {
                switch (raw.Trim().ToLowerInvariant())
                {
                    case "arm64":
                    case "arm64-v8a":
                        selected |= AndroidArchitecture.ARM64;
                        break;
                    case "armv7":
                    case "armeabi-v7a":
                        selected |= AndroidArchitecture.ARMv7;
                        break;
                    case "x86_64":
                    case "x64":
#if UNITY_6000_6_OR_NEWER
                        throw new Exception(
                            "[PlayerBuilder] ANDROID_ABIS requests x86_64, which Unity 6000.6 no " +
                            "longer builds for Android. An x86_64 emulator needs an arm64 image " +
                            "or an older Unity Editor.");
#else
                        selected |= AndroidArchitecture.X86_64;
                        break;
#endif
                    default:
                        // Refuse rather than silently build the wrong architecture set: a
                        // typo here produces an apk that installs nowhere, and the failure
                        // appears at `adb install` time with no mention of this variable.
#if UNITY_6000_6_OR_NEWER
                        const string knownArchitectures = "arm64, armv7";
#else
                        const string knownArchitectures = "arm64, armv7, x86_64";
#endif
                        throw new Exception(
                            $"[PlayerBuilder] ANDROID_ABIS contains unknown architecture " +
                            $"'{raw.Trim()}'. Known: {knownArchitectures}.");
                }
            }

            PlayerSettings.Android.targetArchitectures = selected;
            Debug.Log($"[PlayerBuilder] ANDROID_ABIS={abis} -> targetArchitectures={selected}");
        }

        string keystorePath = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE");
        if (!string.IsNullOrEmpty(keystorePath))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystorePath;
            Debug.Log($"[PlayerBuilder] ANDROID_KEYSTORE set -> using custom keystore {keystorePath}");

            string keystorePass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
            if (!string.IsNullOrEmpty(keystorePass))
            {
                PlayerSettings.Android.keystorePass = keystorePass;
            }

            string keyaliasName = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_NAME");
            if (!string.IsNullOrEmpty(keyaliasName))
            {
                PlayerSettings.Android.keyaliasName = keyaliasName;
            }

            string keyaliasPass = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_PASS");
            if (!string.IsNullOrEmpty(keyaliasPass))
            {
                PlayerSettings.Android.keyaliasPass = keyaliasPass;
            }
        }
    }

    // Per-target output location. WebGL builds into a directory; standalone/
    // mobile targets build to a file with the platform's expected extension.
    internal static string LocationFor(BuildTarget target, string targetDir, string productName)
    {
        switch (target)
        {
            case BuildTarget.WebGL:
                return targetDir; // WebGL emits a folder (index.html, Build/, etc.)
            case BuildTarget.Android:
                return Path.Combine(targetDir,
                    productName + (EditorUserBuildSettings.buildAppBundle ? ".aab" : ".apk"));
            case BuildTarget.StandaloneWindows64:
            case BuildTarget.StandaloneWindows:
                return Path.Combine(targetDir, productName + ".exe");
            case BuildTarget.StandaloneLinux64:
                return Path.Combine(targetDir, productName + ".x86_64");
            case BuildTarget.StandaloneOSX:
                return Path.Combine(targetDir, productName + ".app");
            default:
                return Path.Combine(targetDir, productName);
        }
    }
}
