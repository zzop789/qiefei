using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei
{
    // Flow: Project menu -> real runtime asset or role folder -> Unity Inspector.
    public sealed class ProjectNavigation : EditorWindow
    {
        const string ProjectRoot = "Assets/Qiefei/";
        internal const string CatalogPath = ProjectRoot + "Runtime/Content/Resources/QiefeiContent.asset";
        static readonly string[,] Modules =
        {
            { "游戏流程", "Runtime/Flow/DemoGame.cs" },
            { "资源目录", "Runtime/Content/Resources/QiefeiContent.asset" },
            { "滑翔运动", "Runtime/Flight/PenguinMotion.cs" },
            { "音效设置", "Runtime/Audio/WindSound.cs" },
            { "场地与地表", "Runtime/Course/SceneCourse.cs" },
            { "接力规则", "Runtime/Relay/AnimalRelay.cs" },
            { "距离计分", "Runtime/Score/RunDistance.cs" }
        };
        static readonly string[,] Actors =
        {
            { "主角企鹅", "HeroPenguin" }, { "挥棒雪人", "SnowBatter" },
            { "大象", "Elephant" }, { "长颈鹿", "Giraffe" },
            { "奔跑野人", "Runner" }, { "接力企鹅", "RelayPenguin" }
        };
        Vector2 scroll;

        [MenuItem("Qiefei/项目导航")]
        public static void Open() => GetWindow<ProjectNavigation>("大飞企鹅 · 项目导航");

        // Validate the same targets the buttons expose, including folders in a fresh checkout.
        internal static void ValidateTargets()
        {
            for (int i = 0; i < Modules.GetLength(0); i++)
                RequireAsset(ProjectRoot + Modules[i, 1]);
            for (int i = 0; i < Actors.GetLength(0); i++)
            {
                string id = Actors[i, 1];
                string root = ProjectRoot + "Actors/" + id;
                RequireAsset(root + "/Scripts/" + id + "Visual.cs");
                RequireAsset(root + "/" + id + ".prefab");
                RequireAsset(root + "/Animation/" + id + ".controller");
                foreach (string slot in new[] { "Model", "Animation", "Audio" })
                    if (!AssetDatabase.IsValidFolder(root + "/" + slot))
                        throw new InvalidOperationException("Missing actor resource folder: " + root + "/" + slot);
            }
        }

        static UnityEngine.Object RequireAsset(string path) =>
            AssetDatabase.LoadMainAssetAtPath(path) ?? throw new InvalidOperationException("Missing project asset: " + path);

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("试玩场景", EditorStyles.boldLabel);
            if (GUILayout.Button("定位场景中的飞行与声音参数")) SelectSceneEntry();
            if (GUILayout.Button("调节拖尾、尾流环与镜头")) SelectAsset(CatalogPath);
            if (GUILayout.Button("打开数值工作台")) TuningWorkbench.Open();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("运行模块", EditorStyles.boldLabel);
            for (int i = 0; i < Modules.GetLength(0); i++)
                if (GUILayout.Button(Modules[i, 0])) SelectAsset(ProjectRoot + Modules[i, 1]);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("角色脚本与资源", EditorStyles.boldLabel);
            if (GUILayout.Button("打开角色动作预览")) ActorPreviewWindow.Open();
            for (int i = 0; i < Actors.GetLength(0); i++)
            {
                string id = Actors[i, 1], root = ProjectRoot + "Actors/" + id;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(Actors[i, 0], GUILayout.Width(80));
                    if (GUILayout.Button("角色脚本")) SelectAsset(root + "/Scripts/" + id + "Visual.cs");
                    if (GUILayout.Button("预制件")) SelectAsset(root + "/" + id + ".prefab");
                    if (GUILayout.Button("状态机")) SelectAsset(root + "/Animation/" + id + ".controller");
                    if (GUILayout.Button("资源目录")) SelectAsset(root);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        static void SelectAsset(string path)
        {
            var asset = RequireAsset(path);
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        // Navigate to an already open Flight scene by default; respect any unsaved editing session.
        static void SelectSceneEntry()
        {
            var scene = SceneManager.GetSceneByPath(DemoBuild.ScenePath);
            if (!scene.isLoaded)
            {
                if (EditorApplication.isPlaying ||
                    !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(DemoBuild.ScenePath);
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                var entry = root.GetComponentInChildren<DemoGame>(true);
                if (entry == null) continue;
                Selection.activeGameObject = entry.gameObject;
                EditorGUIUtility.PingObject(entry.gameObject);
                return;
            }
            Debug.LogError("Flight 场景缺少 DemoGame 入口。");
        }
    }
}
