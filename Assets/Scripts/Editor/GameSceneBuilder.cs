using System.IO;
using System.Linq;
using RayneoIdle.Game;
using RayneoIdle.GameInput;
using RayneoIdle.Onboarding;
using RayneoIdle.Todo;
using RayneoIdle.UI;
using RayneoIdle.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RayneoIdle.EditorTools
{
    /// <summary>
    /// Builds the device game scene (ScenePath, Prototype 3) and puts it FIRST in Build Settings.
    /// The Prototype 2 scene is kept as an archive (ArchivedScenePath) and left out of Build Settings.
    /// Contents:
    ///   - RayNeo "XR Plugin" prefab (head camera, tag MainCamera)
    ///   - "Zones": AnchorZoneBootstrap with withDebugUi OFF (SLAM + store + detector + ModeManager only)
    ///   - "Game": GameSession, DemoMode, ZoneTodoService, InputAdapter, TreasureMapView, MainHud, PanelHost,
    ///     OnboardingController, EditorHeadLook (Editor only: W/A/S/D + right drag head look, Q / E snaps)
    /// Re-run after adding a game component, instead of editing the scene by hand (one owner per scene).
    /// Start: Tools > RayneoIdle > Build Game Scene, or the file Temp/build-game-scene.request.
    /// </summary>
    [InitializeOnLoad]
    public static class GameSceneBuilder
    {
        private const string LogTag = "[GameSceneBuilder]";
        public const string ScenePath = "Assets/Scenes/Game_Prototype3.unity";
        /// <summary>Prototype 2 game scene, kept for reference only (not in Build Settings).</summary>
        public const string ArchivedScenePath = "Assets/Scenes/Game_Prototype2.unity";
        /// <summary>Old name of the Prototype 2 scene; moved to ArchivedScenePath on the next build.</summary>
        private const string LegacyScenePath = "Assets/Scenes/Game.unity";
        private const string XrPluginPrefab = "Packages/com.unity.xr.rayneo.openxr/SDK/Runtime/Resources/Prefab/XR Plugin.prefab";
        private const string RequestFile = "Temp/build-game-scene.request";
        private const string ResultFile = "Temp/build-game-scene.result";

        private static double nextPoll;

        static GameSceneBuilder()
        {
            EditorApplication.update += Poll;
        }

        // Play check: Temp/play-game-scene.request opens the game scene, plays PlayCheckSeconds, then stops.
        // Look for exceptions in the Console / Editor.log between "[GameSceneBuilder] play check start/end".
        private const string PlayRequestFile = "Temp/play-game-scene.request";
        private const string PlayResultFile = "Temp/play-game-scene.result";
        private const float PlayCheckSeconds = 8f;
        private const string KeyPlayUntil = "RayneoIdle.GameScene.PlayUntil";
        private const string KeyPrevScene = "RayneoIdle.GameScene.PrevScene";

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;

            float until = SessionState.GetFloat(KeyPlayUntil, 0);
            if (until > 0)
            {
                if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup >= until) EditorApplication.ExitPlaymode();
                else if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.timeSinceStartup >= until)
                {
                    SessionState.SetFloat(KeyPlayUntil, 0);
                    Debug.Log($"{LogTag} play check end");
                    File.WriteAllText(PlayResultFile, "done");
                    string prev = SessionState.GetString(KeyPrevScene, "");
                    if (!string.IsNullOrEmpty(prev)) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
                }
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (File.Exists(RequestFile)) { File.Delete(RequestFile); Build(); }
            else if (File.Exists(PlayRequestFile)) { File.Delete(PlayRequestFile); PlayCheck(); }
        }

        [MenuItem("Tools/RayneoIdle/Play Check Game Scene")]
        private static void PlayCheck()
        {
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogTag} the open scene has unsaved changes, save it and run again");
                return;
            }
            SessionState.SetString(KeyPrevScene, SceneManager.GetActiveScene().path);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetFloat(KeyPlayUntil, (float)EditorApplication.timeSinceStartup + PlayCheckSeconds);
            Debug.Log($"{LogTag} play check start");
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/RayneoIdle/Build Game Scene")]
        public static void Build()
        {
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError($"{LogTag} the open scene has unsaved changes, save it and run again");
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrPluginPrefab);
            if (prefab == null)
            {
                Debug.LogError($"{LogTag} XR Plugin prefab not found at {XrPluginPrefab}");
                return;
            }
            string prevScene = SceneManager.GetActiveScene().path;

            // Trigger: the Prototype 2 scene still has its old name -> rename it inside Unity (keeps its GUID).
            if (File.Exists(LegacyScenePath) && !File.Exists(ArchivedScenePath))
            {
                if (prevScene == LegacyScenePath) prevScene = ArchivedScenePath;
                string err = AssetDatabase.MoveAsset(LegacyScenePath, ArchivedScenePath);
                if (!string.IsNullOrEmpty(err)) Debug.LogError($"{LogTag} could not archive {LegacyScenePath}: {err}");
                else Debug.Log($"{LogTag} archived {LegacyScenePath} as {ArchivedScenePath}");
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Head camera rig. RayNeo spec: solid black clear (= transparent), no skybox.
            var xr = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            xr.name = "XR Plugin";
            RenderSettings.skybox = null;

            // Zone system without its debug UI: the game's HUD / input / onboarding drive anchors.
            var zones = new GameObject("Zones");
            var boot = zones.AddComponent<AnchorZoneBootstrap>();
            var so = new SerializedObject(boot);
            var debugUi = so.FindProperty("withDebugUi");
            if (debugUi != null) { debugUi.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            else Debug.LogError($"{LogTag} AnchorZoneBootstrap.withDebugUi not found");

            var game = new GameObject("Game");
            game.AddComponent<GameSession>();
            game.AddComponent<DemoMode>();
            game.AddComponent<ZoneTodoService>();
            game.AddComponent<InputAdapter>();
            game.AddComponent<TreasureMapView>();
            game.AddComponent<MainHud>();
            game.AddComponent<PanelHost>();
            game.AddComponent<OnboardingController>();
            game.AddComponent<MapAimController>(); // head-aim pointer on the map (also adds GazeDotHider)
            game.AddComponent<EditorHeadLook>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError($"{LogTag} could not save {ScenePath}");
                return;
            }

            // Game scene first in Build Settings; keep the test scenes after it.
            // The archived Prototype 2 scene (old or new name) is left out of the APK.
            var list = EditorBuildSettings.scenes
                .Where(s => s.path != ScenePath && s.path != ArchivedScenePath && s.path != LegacyScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();

            Debug.Log($"{LogTag} built {ScenePath}; build order: {string.Join(", ", EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path)))}");
            File.WriteAllText(ResultFile, "done");

            if (!string.IsNullOrEmpty(prevScene) && prevScene != ScenePath) EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }
}
