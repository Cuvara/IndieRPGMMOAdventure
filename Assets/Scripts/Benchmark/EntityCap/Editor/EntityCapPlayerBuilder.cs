#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap.Editor
{
    using System;
    using System.IO;
    using UnityEditor;
    using UnityEditor.Build.Reporting;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Batch-mode builder for the entity-cap measurement player: generates a minimal boot scene
    /// through the Editor API, bakes the run plan into it, builds a Windows64 or Android player with
    /// that scene as the only (index 0) scene, then deletes the generated scene again.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nothing is committed and nothing persists.</b> The scene list goes through
    /// <see cref="BuildPlayerOptions.scenes"/>, so <c>EditorBuildSettings</c> is never written; the
    /// generated scene lives under <see cref="GeneratedFolder"/> only for the duration of the build
    /// and is deleted in a <c>finally</c>; on Android <c>buildAppBundle</c> is forced off for the
    /// build (an APK installs with <c>adb install</c>) and restored afterwards. The player lands
    /// under <c>Builds/</c>, which is gitignored.
    /// </para>
    /// <para>
    /// The target is the Editor's active build target, which <c>-buildTarget</c> sets at launch:
    /// </para>
    /// <code>
    /// Unity.exe -quit -batchmode -nographics -projectPath &lt;project&gt; -buildTarget Win64 \
    ///   -executeMethod Scripts.Benchmark.EntityCap.Editor.EntityCapPlayerBuilder.Build \
    ///   -entityCapArm dots -entityCapPhases 50:30,100:30,200:30,400:30,800:30 \
    ///   -logFile &lt;project&gt;/Builds/entitycap-build.log
    /// </code>
    /// <para>
    /// Output: <c>&lt;-buildOutput, default Builds/EntityCap&gt;/&lt;target&gt;-&lt;arm&gt;/EntityCap-&lt;arm&gt;.exe|.apk</c>.
    /// One player per arm: the arm is baked, because an Android player cannot be given
    /// <c>-benchArm</c>. A desktop player still accepts the run-time <c>-bench*</c> flags
    /// (<see cref="EntityCapArgs"/>) over its baked values.
    /// </para>
    /// <para>
    /// <c>-development</c> makes a development player (profiler counters, development console).
    /// A measurement should use the same choice for both arms and record which.
    /// </para>
    /// </remarks>
    public static class EntityCapPlayerBuilder
    {
        public const string GeneratedFolder = "Assets/Scripts/Benchmark/EntityCap/Generated";
        public const string ScenePath = GeneratedFolder + "/EntityCapBoot.unity";
        public const string LogTag = "[ENTITY-CAP-BUILD]";

        /// <summary>The camera sees the whole orbit area (half-size 40) from above and behind.</summary>
        public static readonly Vector3 CameraPosition = new Vector3(0f, 70f, -55f);

        /// <summary><c>-executeMethod</c> entry point. Throws on failure, so batch mode exits non-zero.</summary>
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            if (!EntityCapBuildArgs.TryParse(args, out var baked, out var error))
            {
                throw new ArgumentException($"{LogTag} {error}");
            }

            var target = EditorUserBuildSettings.activeBuildTarget;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.Android)
            {
                throw new InvalidOperationException(
                    $"{LogTag} active build target is {target}; this builder makes Win64 or Android players " +
                    "(pass -buildTarget Win64 or -buildTarget Android to Unity).");
            }

            var outputRoot = EntityCapBuildArgs.ValueOf(args, EntityCapBuildArgs.OutputFlag) ?? EntityCapBuildArgs.DefaultOutputRoot;
            var location = LocationFor(target, outputRoot, baked.Arm);
            var development = EntityCapBuildArgs.HasFlag(args, EntityCapBuildArgs.DevelopmentFlag);

            // The generated scene replaces the open ones; in an interactive Editor ask first.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                throw new OperationCanceledException($"{LogTag} cancelled: open scenes have unsaved changes.");
            }

            BuildPlayer(target, baked, location, development);
        }

        /// <summary>The player's path: <c>&lt;root&gt;/&lt;target&gt;-&lt;arm&gt;/EntityCap-&lt;arm&gt;.exe|.apk</c>.</summary>
        public static string LocationFor(BuildTarget target, string outputRoot, string arm)
        {
            var dir = Path.Combine(outputRoot, target + "-" + arm);
            var extension = target == BuildTarget.Android ? ".apk" : ".exe";
            return Path.Combine(dir, "EntityCap-" + arm + extension);
        }

        /// <summary>Generates the scene, builds, and always deletes the generated scene.</summary>
        public static BuildReport BuildPlayer(BuildTarget target, EntityCapBakedSettings baked, string location, bool development)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(location));
            var previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                GenerateScene(baked);
                if (target == BuildTarget.Android)
                {
                    EditorUserBuildSettings.buildAppBundle = false;
                }

                Debug.Log($"{LogTag} building {target} arm={baked.Arm} phases={baked.Phases} seed={baked.Seed} " +
                          $"snapshotHz={baked.SnapshotHz} warmup={baked.WarmupSeconds}s settle={baked.SettleSeconds}s " +
                          $"autoQuit={baked.AutoQuit} development={development} -> {location}");

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = location,
                    target = target,
                    targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                    options = development ? BuildOptions.Development : BuildOptions.None,
                });

                var summary = report.summary;
                if (summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"{LogTag} build {summary.result} for {target}: {summary.totalErrors} error(s).");
                }

                Debug.Log($"{LogTag} BUILD OK {target} arm={baked.Arm} -> {location} ({summary.totalTime})");
                return report;
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
                DeleteGeneratedScene();
            }
        }

        /// <summary>
        /// Creates and saves the boot scene: a camera over the orbit area, a directional light and
        /// one <see cref="EntityCapBoot"/> carrying <paramref name="baked"/>. Leaves it open.
        /// </summary>
        public static void GenerateScene(EntityCapBakedSettings baked)
        {
            DeleteGeneratedScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            camera.farClipPlane = 500f;
            cameraObject.transform.position = CameraPosition;
            cameraObject.transform.LookAt(Vector3.zero);

            var lightObject = new GameObject("Directional Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var boot = new GameObject("EntityCapBoot").AddComponent<EntityCapBoot>();
            boot.Baked = baked;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

            if (!AssetDatabase.IsValidFolder(GeneratedFolder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(GeneratedFolder).Replace('\\', '/'), Path.GetFileName(GeneratedFolder));
            }

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"{LogTag} SaveScene returned false for {ScenePath}");
            }
        }

        /// <summary>Deletes the generated folder (scene and metas). Safe when absent.</summary>
        public static void DeleteGeneratedScene()
        {
            if (AssetDatabase.IsValidFolder(GeneratedFolder))
            {
                // A fresh empty scene first, so the scene being deleted is not the open one.
                if (SceneManager.GetActiveScene().path == ScenePath)
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                }

                AssetDatabase.DeleteAsset(GeneratedFolder);
            }
        }
    }
}
#endif
