using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Bakes the BuildConfig backend profile for builds that do not go through
/// <see cref="PlayerBuilder.Build"/>.
/// </summary>
/// <remarks>
/// Why it exists: <see cref="PlayerBuilder.Build"/> is the only caller of
/// <see cref="BackendProfileBaker.Bake"/>, but the game-ci lane of the CI toolkit never calls it. It
/// runs game-ci's own <c>UnityBuilderAction.Builder.BuildProject</c> (CI run 51931359645 logs
/// <c>Found flag "executeMethod" with value "UnityBuilderAction.Builder.BuildProject"</c>), so a
/// cloud-test player was built with <c>BUILD_BACKEND_PROFILE</c> set and nothing baked. A build
/// pre-process callback runs under any build method, so the profile is baked here.
///
/// Behaviour:
/// <list type="bullet">
/// <item>No environment selected (<c>-backendProfile</c> and <c>BUILD_BACKEND_PROFILE</c> both
/// absent or blank): the hook does nothing.</item>
/// <item><see cref="PlayerBuilder.Build"/> already baked for this build
/// (<see cref="BackendProfileBaker.IsBaked"/>): the hook skips, so there is no double bake.
/// <see cref="PlayerBuilder"/> keeps ownership of the cleanup in its <c>finally</c>.</item>
/// <item>Otherwise the hook bakes and, because it owns that bake, removes the temporary resource in
/// <see cref="OnPostprocessBuild"/>, so build-time secrets do not linger.</item>
/// </list>
/// A failed build never reaches the post-process callback. Two safety nets cover that: the next
/// pre-process cleans up a bake left over by an earlier failed build in the same Editor session, and
/// <see cref="EditorApplication.quitting"/> cleans up when a batch-mode build exits.
/// Only the sources of the baked fields are logged (by <see cref="BackendProfileBaker.Bake"/>),
/// never host or key values.
/// </remarks>
public sealed class BackendProfileBuildHook : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    private const string Tag = "[BackendProfileBuildHook] ";

    /// <summary>What the hook does for one build.</summary>
    public enum Action
    {
        /// <summary>No backend environment selected; nothing to do.</summary>
        None,
        /// <summary>The profile is already baked for this build; do not bake it again.</summary>
        SkipAlreadyBaked,
        /// <summary>Bake the selected environment and remove it after the build.</summary>
        Bake,
    }

    // True while this hook (not PlayerBuilder) owns a baked profile that still has to be removed.
    private static bool s_ownsBake;
    private static bool s_quittingHooked;

    public int callbackOrder => 0;

    /// <summary>
    /// The pure decision: nothing when <paramref name="environment"/> is empty, skip when the profile
    /// is already baked, else bake.
    /// </summary>
    internal static Action Decide(string environment, bool alreadyBaked)
    {
        if (string.IsNullOrWhiteSpace(environment)) return Action.None;
        return alreadyBaked ? Action.SkipAlreadyBaked : Action.Bake;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        // A failed earlier build does not call post-process; remove what it left behind first.
        if (s_ownsBake) CleanupOwnedBake();

        string environment = BackendProfileBaker.ResolveEnvironment(
            flag => PlayerBuilder.ReadArg(Environment.GetCommandLineArgs(), flag),
            Environment.GetEnvironmentVariable);

        switch (Decide(environment, BackendProfileBaker.IsBaked))
        {
            case Action.None:
                return;
            case Action.SkipAlreadyBaked:
                Debug.Log(Tag + "Profile already baked by PlayerBuilder; skipping");
                return;
            case Action.Bake:
                BakeOwned(environment);
                return;
        }
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (s_ownsBake) CleanupOwnedBake();
    }

    private static void BakeOwned(string environment)
    {
        EnsureQuittingHooked();
        // Set before baking: Bake writes the resource before it can throw, so the cleanup must run
        // on every path that leaves the resource behind.
        s_ownsBake = true;
        try
        {
            BackendProfileBaker.Bake(environment);
        }
        catch (Exception e)
        {
            try
            {
                CleanupOwnedBake();
            }
            catch (Exception cleanupError)
            {
                Debug.LogError(Tag + "Cleanup after a failed bake also failed: " + cleanupError.Message);
            }

            throw new BuildFailedException(e);
        }

        Debug.Log(Tag + "Baked backend profile " + environment + " (build not started by PlayerBuilder)");
    }

    private static void CleanupOwnedBake()
    {
        // Cleared first so a throwing cleanup is not retried forever by every later callback.
        s_ownsBake = false;
        BackendProfileBaker.Cleanup();
    }

    private static void EnsureQuittingHooked()
    {
        if (s_quittingHooked) return;
        s_quittingHooked = true;
        // Batch mode exits right after a failed build without calling post-process.
        EditorApplication.quitting += OnEditorQuitting;
    }

    private static void OnEditorQuitting()
    {
        if (!s_ownsBake) return;
        try
        {
            CleanupOwnedBake();
        }
        catch (Exception e)
        {
            Debug.LogError(Tag + "Could not remove the baked backend profile on exit: " + e.Message);
        }
    }
}
