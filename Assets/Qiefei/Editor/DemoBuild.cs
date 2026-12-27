using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei
{
    // Flow: Unity menu or batchmode -> serialized entry scene -> Windows x64 player.
    public static class DemoBuild
    {
        internal const string ScenePath = "Assets/Scenes/Flight.unity";

        [MenuItem("Qiefei/Prepare Demo Scene")]
        public static void Prepare()
        {
            // Scene repair is an explicit authoring action. Preserve unsaved work on a menu invocation.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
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
            var entries = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = entries.FindIndex(item => item.path == ScenePath);
            if (index >= 0) entries.RemoveAt(index);
            entries.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = entries.ToArray();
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
            // Build the saved authoring state. Validation reports a bad reference without repairing the scene.
            Validate();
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

        [MenuItem("Qiefei/Validate Demo")]
        public static void Validate()
        {
            TuningWorkbench.ValidatePublished();
            ActorAssetBuilder.Validate();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new BuildFailedException("Missing demo scene: " + ScenePath);
            if (!Array.Exists(EditorBuildSettings.scenes, item => item.enabled && item.path == ScenePath))
                throw new BuildFailedException("Enable Flight.unity in the build scene list.");
            ProjectNavigation.ValidateTargets();
            var catalog = AssetDatabase.LoadAssetAtPath<ContentCatalog>(ProjectNavigation.CatalogPath);
            if (catalog == null || catalog.StageMaterial == null || catalog.WakeMaterial == null || catalog.HudFont == null)
                throw new BuildFailedException("The demo requires stage and wake materials and a HUD font in the content catalog.");
            if (!catalog.FlightMusic || catalog.FlightMusic.samples <= 0)
                throw new BuildFailedException("检查 QiefeiContent 的背景音乐引用和音频导入设置。");
            if (!catalog.WinterLight || ShaderUtil.ShaderHasError(catalog.WinterLight))
                throw new BuildFailedException("检查 QiefeiContent 的冬日天空与山岚着色器。");
            // 两个版本都必须能独立解析小地图切片和冲刺效果，禁止缺图时静默出包。
            if (!catalog.ChaseArt || catalog.ChaseArt.width != 1024 || catalog.ChaseArt.height != 1024 ||
                !catalog.ChaseIce || ShaderUtil.ShaderHasError(catalog.ChaseIce))
                throw new BuildFailedException("检查 QiefeiContent 的追逐图集与着色器。");
            if (!catalog.FlagCloth || catalog.WorldFlags == null)
                throw new BuildFailedException("检查 QiefeiContent 的场景旗布着色器和卷飞参数。");
            if (ShaderUtil.ShaderHasError(catalog.FlagCloth))
            {
                foreach (var issue in ShaderUtil.GetShaderMessages(catalog.FlagCloth))
                    Debug.LogError($"WorldFlag.shader ({issue.line}) {issue.message}");
                throw new BuildFailedException("场景旗布着色器编译失败。");
            }
            if (!catalog.RescueBadge || catalog.FlagKinds < 2)
                throw new BuildFailedException("QiefeiContent 需要伙伴救援标志以及普通和进阶旗面。");
            for (int rank = 0; rank < catalog.FlagKinds; rank++)
                if (!catalog.NodeFlag(rank)) throw new BuildFailedException($"第 {rank+1} 级节点旗面未设置。");

            // A preview scene inspects the saved file without switching the user's open scene or saving it.
            var preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                int activeEntries = 0;
                foreach (var root in preview.GetRootGameObjects())
                {
                    foreach (var child in root.GetComponentsInChildren<Transform>(true))
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                            throw new BuildFailedException("Missing script on " + child.name + " in " + ScenePath);
                    foreach (var entry in root.GetComponentsInChildren<DemoGame>(true))
                    {
                        if (!entry.isActiveAndEnabled) continue;
                        activeEntries++;
                        if (!entry.TryGetComponent<WindSound>(out var sound) || !sound.enabled)
                            throw new BuildFailedException("The demo entry needs an enabled WindSound for authored mix settings.");
                    }
                }
                if (activeEntries != 1) throw new BuildFailedException("Flight.unity needs exactly one active DemoGame.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            Debug.Log("QIEFEI_SCENE_VALIDATED " + ScenePath);
        }
    }
}
