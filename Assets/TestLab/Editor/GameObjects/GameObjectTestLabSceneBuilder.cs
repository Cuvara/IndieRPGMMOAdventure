namespace TestLab.Editor
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using Cuvara.Netcode.GameObjects;
    using Cuvara.Netcode.GameObjects.Entities;
    using Cuvara.Netcode.GameObjects.Overlay;
    using Cuvara.Netcode.GameObjects.Pooling;
    using TestLab.GameObjects;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Builds and validates <c>Assets/Scenes/Tests/GameObjectTestLab.unity</c>, the TestLab scene
    /// that presents the world through the netcode GameObject path (<c>Cuvara.Netcode.GameObjects</c>)
    /// instead of DOTS, together with its primitive prefab assets and their
    /// <see cref="NetworkPrefabLibrary"/>. Generated from MainScene, never edited by hand.
    /// </summary>
    /// <remarks>
    /// <para><b>What changes against MainScene.</b> The <c>DotsWorldBridge</c> is removed (no DOTS
    /// ingress, prediction or view feed); <c>MainSceneScope</c> is replaced on the same object by
    /// <see cref="GameObjectLabScope"/>, which runs MainScene's installer and so the same session
    /// flow and markers; a <c>NetworkWorld</c> root carries the package's
    /// <see cref="NetworkWorldPresenter"/>, <see cref="NetworkInputSender"/> and
    /// <see cref="NetworkGameEventRouter"/> plus <see cref="GameObjectLabSession"/>; the main camera
    /// gets a <see cref="CameraFollowRig"/>; and the shared TestLab arena
    /// (<see cref="TestLabSceneBuilder.AddArena"/>) is added. Camera, light and volume are kept.</para>
    /// <para><b>Prefabs.</b> One prefab per row of <see cref="PrimitiveViewPrefabs.All"/>, saved to
    /// <see cref="PrefabFolder"/>, and the library asset <see cref="LibraryPath"/>. Existing assets
    /// are overwritten in place, so their GUIDs and the scene's references survive a rebuild.</para>
    /// <para><b>Batch use.</b> The assembly compiles only with <c>CUVARA_TESTLAB</c> or
    /// <c>UNITY_INCLUDE_TESTS</c> (the Editor with the Test Framework installed):
    /// <c>Unity -batchmode -quit -projectPath . -executeMethod TestLab.Editor.GameObjectTestLabSceneBuilder.Build
    /// [-testlabMap ../rpg-mmo-server/backend/content/maps/map_01.json]</c>, then
    /// <c>-executeMethod TestLab.Editor.GameObjectTestLabSceneBuilder.Validate</c>, which exits
    /// non-zero when any check fails. Build logs <c>[GameObjectTestLabScene] BUILD OK</c>; Validate
    /// logs <c>VALIDATE PASS</c> or <c>VALIDATE FAIL (n)</c>.</para>
    /// <para>The scene is not added to <c>EditorBuildSettings</c>: <c>PlayerBuilder -bootScene</c>
    /// adds a scene that exists on disk for that build only, and the release player must keep
    /// booting MainScene.</para>
    /// </remarks>
    public static class GameObjectTestLabSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Tests/GameObjectTestLab.unity";
        public const string SourceScenePath = TestLabSceneBuilder.SourceScenePath;
        public const string PrefabFolder = "Assets/TestLab/GameObjects/Prefabs";
        public const string LibraryPath = PrefabFolder + "/GameObjectLabPrefabLibrary.asset";
        public const string ScopeObjectName = "GameObjectLabScope";
        public const string WorldObjectName = "NetworkWorld";
        public const string EntitiesObjectName = "Entities";
        public const string LogTag = "[GameObjectTestLabScene]";

        /// <summary>The DOTS integration assembly; no component of it may remain in the scene.</summary>
        public const string DotsIntegrationAssembly = "NDC.Scripts.Integration.Dots";

        /// <summary>The camera offset <c>DotsWorldBridge</c> serializes in MainScene, kept for the same view.</summary>
        public static readonly Vector3 CameraOffset = new Vector3(0f, 10f, -8f);

        /// <summary>The entity types the scene must be able to draw (G11 contract item 1).</summary>
        public static readonly string[] RequiredEntityTypes =
        {
            PrimitiveViewPrefabs.Player,
            PrimitiveViewPrefabs.Mob,
            PrimitiveViewPrefabs.Npc,
            PrimitiveViewPrefabs.Projectile,
        };

        [MenuItem("Tools/TestLab/Rebuild GameObjectTestLab scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildScene(null);
            Debug.Log(LogTag + " BUILD OK " + ScenePath);
        }

        /// <summary>Batch entry point; see the class remarks.</summary>
        public static void Build()
        {
            string map = ReadArg("-testlabMap");
            try
            {
                BuildScene(map);
                Debug.Log(LogTag + " BUILD OK " + ScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogError(LogTag + " BUILD FAILED: " + ex);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>Batch entry point: open the scene and check it; exits 0 only when every check passes.</summary>
        public static void Validate()
        {
            int failures;
            string report;
            try
            {
                failures = ValidateScene(out report);
            }
            catch (Exception ex)
            {
                failures = 1;
                report = "FAIL validation threw: " + ex;
            }

            Debug.Log(LogTag + " " + report.Replace("\n", "\n" + LogTag + " "));
            Debug.Log(failures == 0 ? LogTag + " VALIDATE PASS" : $"{LogTag} VALIDATE FAIL ({failures})");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(failures == 0 ? 0 : 1);
            }
        }

        public static void BuildScene(string mapJsonPath)
        {
            var scene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);

            // Prefabs first, inside the open scene: the templates are destroyed before it is saved.
            var library = BuildPrefabAssets();

            int bridges = RemoveDotsIntegration(scene);
            if (bridges == 0)
            {
                throw new InvalidOperationException(
                    "no DotsWorldBridge found in " + SourceScenePath + "; MainScene changed, review this builder");
            }

            var scope = ReplaceMainSceneScope(scene);

            var world = new GameObject(WorldObjectName);
            var presenter = world.AddComponent<NetworkWorldPresenter>();
            var sender = world.AddComponent<NetworkInputSender>();
            var router = world.AddComponent<NetworkGameEventRouter>();
            var session = world.AddComponent<GameObjectLabSession>();
            presenter.InputSender = sender;
            var entities = new GameObject(EntitiesObjectName).transform;
            entities.SetParent(world.transform, false);

            var rig = EnsureCameraRig(scene);

            scope.SetSceneReferences(library, presenter, sender, router, session, rig, entities);

            TestLabSceneBuilder.AddArena(mapJsonPath);

            foreach (var dirty in new UnityEngine.Object[] { scope, presenter, sender, router, session, rig })
            {
                EditorUtility.SetDirty(dirty);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath, saveAsCopy: false))
            {
                throw new InvalidOperationException("SaveScene returned false for " + ScenePath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        /// <summary>Saves one prefab per <see cref="PrimitiveViewPrefabs.All"/> row and the library that lists them.</summary>
        public static NetworkPrefabLibrary BuildPrefabAssets()
        {
            EnsureFolder(PrefabFolder);
            var entries = new List<NetworkPrefabLibrary.Entry>(PrimitiveViewPrefabs.All.Length);
            foreach (var spec in PrimitiveViewPrefabs.All)
            {
                string path = PrefabFolder + "/" + spec.PrefabName + ".prefab";
                var template = PrimitiveViewPrefabs.CreateTemplate(spec);
                GameObject prefab;
                try
                {
                    prefab = PrefabUtility.SaveAsPrefabAsset(template, path, out bool saved);
                    if (!saved || prefab == null)
                    {
                        throw new InvalidOperationException("SaveAsPrefabAsset failed for " + path);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(template);
                }

                entries.Add(new NetworkPrefabLibrary.Entry(spec.EntityType, null, prefab, spec.PrewarmCount));
            }

            var library = AssetDatabase.LoadAssetAtPath<NetworkPrefabLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<NetworkPrefabLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            library.SetEntries(entries);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            var problems = new List<string>();
            if (!library.Validate(problems))
            {
                throw new InvalidOperationException("prefab library invalid: " + string.Join("; ", problems));
            }

            return library;
        }

        /// <summary>Returns the number of failed checks; <paramref name="report"/> lists every check.</summary>
        public static int ValidateScene(out string report)
        {
            var lines = new System.Text.StringBuilder();
            int failures = 0;

            void Check(bool ok, string what)
            {
                lines.Append(ok ? "PASS " : "FAIL ").Append(what).Append('\n');
                if (!ok)
                {
                    failures++;
                }
            }

            Check(File.Exists(ScenePath), "scene file exists: " + ScenePath);
            if (failures > 0)
            {
                report = lines.ToString().TrimEnd('\n');
                return failures;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid() && scene.isLoaded, "scene opens");

            int missing = 0;
            bool hasArena = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                }

                hasArena |= root.name == TestLabSceneBuilder.ArenaName;
            }

            Check(missing == 0, $"no missing scripts (found {missing})");
            Check(hasArena, "arena root present: " + TestLabSceneBuilder.ArenaName);

            var scopes = FindAll<GameObjectLabScope>(scene);
            Check(scopes.Count == 1, $"exactly one GameObjectLabScope (found {scopes.Count})");
            Check(CountNamed(scene, "MainSceneScope") == 0, "no MainSceneScope (replaced by GameObjectLabScope)");
            Check(CountNamed(scene, "DotsWorldBridge") == 0, "no DotsWorldBridge (no DOTS ingress)");
            int dots = CountFromAssembly(scene, DotsIntegrationAssembly);
            Check(dots == 0, $"no component from {DotsIntegrationAssembly} (found {dots})");

            var presenters = FindAll<NetworkWorldPresenter>(scene);
            Check(presenters.Count == 1, $"exactly one NetworkWorldPresenter (found {presenters.Count})");
            Check(FindAll<NetworkInputSender>(scene).Count == 1, "exactly one NetworkInputSender");
            Check(FindAll<NetworkGameEventRouter>(scene).Count == 1, "exactly one NetworkGameEventRouter");
            Check(FindAll<GameObjectLabSession>(scene).Count == 1, "exactly one GameObjectLabSession");
            Check(FindAll<CameraFollowRig>(scene).Count == 1, "exactly one CameraFollowRig");

            if (presenters.Count == 1)
            {
                Check(presenters[0].InputSender != null, "presenter InputSender assigned");
            }

            if (scopes.Count == 1)
            {
                var scope = scopes[0];
                Check(scope.Presenter != null, "scope presenter assigned");
                Check(scope.InputSender != null, "scope input sender assigned");
                Check(scope.EventRouter != null, "scope event router assigned");
                Check(scope.Session != null, "scope session component assigned");
                Check(scope.CameraRig != null, "scope camera rig assigned");

                var library = scope.AssignedLibrary;
                Check(library != null, "scope prefab library assigned: " + LibraryPath);
                if (library != null)
                {
                    Check(AssetDatabase.GetAssetPath(library) == LibraryPath,
                        $"library is the generated asset (found '{AssetDatabase.GetAssetPath(library)}')");
                    var problems = new List<string>();
                    Check(library.Validate(problems), "library rows valid" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : string.Empty));
                    foreach (var type in RequiredEntityTypes)
                    {
                        Check(library.TryResolve(type, null, out var prefab) && prefab != null, $"library resolves '{type}'");
                    }
                }
            }

            report = lines.ToString().TrimEnd('\n');
            return failures;
        }

        /// <summary>Removes every component of the DOTS integration assembly, and its object when nothing else is on it.</summary>
        private static int RemoveDotsIntegration(Scene scene)
        {
            int bridges = 0;
            var doomed = new List<MonoBehaviour>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null)
                    {
                        continue;
                    }

                    var type = behaviour.GetType();
                    if (type.Name == "DotsWorldBridge")
                    {
                        bridges++;
                        doomed.Add(behaviour);
                    }
                    else if (type.Assembly.GetName().Name == DotsIntegrationAssembly)
                    {
                        doomed.Add(behaviour);
                    }
                }
            }

            foreach (var behaviour in doomed)
            {
                var go = behaviour.gameObject;
                UnityEngine.Object.DestroyImmediate(behaviour);
                // Transform is the only component left on an emptied object.
                if (go.GetComponents<Component>().Length == 1 && go.transform.childCount == 0)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            return bridges;
        }

        /// <summary>Replaces <c>MainSceneScope</c> with <see cref="GameObjectLabScope"/> on the same object.</summary>
        private static GameObjectLabScope ReplaceMainSceneScope(Scene scene)
        {
            MonoBehaviour mainScope = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && behaviour.GetType().Name == "MainSceneScope")
                    {
                        mainScope = behaviour;
                        break;
                    }
                }

                if (mainScope != null)
                {
                    break;
                }
            }

            if (mainScope == null)
            {
                throw new InvalidOperationException("no MainSceneScope found in " + SourceScenePath);
            }

            var host = mainScope.gameObject;
            UnityEngine.Object.DestroyImmediate(mainScope);
            host.name = ScopeObjectName;
            return host.AddComponent<GameObjectLabScope>();
        }

        /// <summary>The main camera (tag MainCamera, else the first camera, else a new one) with a follow rig.</summary>
        private static CameraFollowRig EnsureCameraRig(Scene scene)
        {
            Camera camera = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var candidate in root.GetComponentsInChildren<Camera>(true))
                {
                    if (candidate.CompareTag("MainCamera"))
                    {
                        camera = candidate;
                        break;
                    }

                    if (camera == null)
                    {
                        camera = candidate;
                    }
                }

                if (camera != null && camera.CompareTag("MainCamera"))
                {
                    break;
                }
            }

            if (camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                camera = go.AddComponent<Camera>();
            }

            if (!camera.TryGetComponent(out CameraFollowRig rig))
            {
                rig = camera.gameObject.AddComponent<CameraFollowRig>();
            }

            rig.Offset = CameraOffset;
            return rig;
        }

        private static List<T> FindAll<T>(Scene scene)
            where T : Component
        {
            var found = new List<T>();
            foreach (var root in scene.GetRootGameObjects())
            {
                found.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return found;
        }

        private static int CountNamed(Scene scene, string typeName)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && behaviour.GetType().Name == typeName)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static int CountFromAssembly(Scene scene, string assemblyName)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && behaviour.GetType().Assembly.GetName().Name == assemblyName)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetFolder));
        }

        private static string ReadArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
