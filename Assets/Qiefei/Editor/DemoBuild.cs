using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei
{
    // Flow: Unity menu or batchmode -> serialized entry scene -> Windows x64 player.
    public static class DemoBuild
    {
        private const string ScenePath = "Assets/Scenes/Flight.unity";

        [MenuItem("Qiefei/Prepare Demo Scene")]
        public static void Prepare()
        {
            // A runtime-created mesh cannot retain its shader through a scene reference.
            // A real Resources material keeps URP/Lit and its base-map variant in the player.
            const string materialPath = "Assets/Qiefei/View/Resources/ArcticLit.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(materialPath))
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                if (!lit) throw new InvalidOperationException("URP Lit shader is missing.");
                AssetDatabase.CreateAsset(new Material(lit), materialPath);
            }
            Scene scene;
            if (File.Exists(ScenePath))
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camera.tag = "MainCamera";
                camera.transform.position = new Vector3(0, 4, -18);
                camera.GetComponent<Camera>().orthographic = true;
            }
            var entry = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            if (entry == null) entry = new GameObject("Qiefei • Demo").AddComponent<DemoGame>();
            if (!entry.TryGetComponent<WindSound>(out _)) entry.gameObject.AddComponent<WindSound>();
            EnsureStrip("Track • start snow", SurfaceKind.Snow, 0, 12);
            EnsureStrip("Track • ice shelf", SurfaceKind.Ice, 12, 36);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "大飞企鹅";
            PlayerSettings.companyName = "Qiefei";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log("QIEFEI_SCENE_READY " + ScenePath);
        }

        // Ground strips remain editable in the scene. Rebuilding reuses authored overrides.
        private static void EnsureStrip(string name, SurfaceKind kind, float start, float end)
        {
            if (GameObject.Find(name) == null)
                new GameObject(name).AddComponent<CourseSurfaceStrip>().Configure(kind, start, end);
        }

        [MenuItem("Qiefei/Build Windows Demo")]
        public static void Windows()
        {
            Prepare();
            string output = Path.GetFullPath("Builds/Windows/Qiefei.exe");
            // CI and the second content branch can preserve both players side by side.
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-qiefei-output") output = Path.GetFullPath(args[i + 1]);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = output,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result);
            Debug.Log($"QIEFEI_PLAYER_READY {output} ({report.summary.totalSize} bytes)");
        }
    }
}
