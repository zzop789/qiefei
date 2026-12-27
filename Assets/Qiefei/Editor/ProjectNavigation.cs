using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei
{
    // Flow: Project menu -> active runtime catalog -> Unity Inspector.
    public sealed class ProjectNavigation : EditorWindow
    {
        const string ProjectRoot = "Assets/Qiefei/";
        const string HeroFolder = ProjectRoot + "Actors/HeroPenguin/";
        internal const string CatalogPath = ProjectRoot + "Runtime/Content/Resources/QiefeiContent.asset";
        static readonly string[,] Modules =
        {
            { "游戏流程", "Runtime/Flow/DemoGame.cs" },
            { "资源目录", "Runtime/Content/Resources/QiefeiContent.asset" },
            { "角色模板脚本", "Runtime/Content/ActorArtTemplate.cs" },
            { "动作采样脚本", "View/ActorAnimator.cs" },
            { "滑翔运动", "Runtime/Flight/PenguinMotion.cs" },
            { "变焦响应", "View/FlightCameraMotion.cs" },
            { "透视与地平线", "View/DollyLens.cs" },
            { "前方接力提示", "View/RelayForecast.cs" },
            { "最近十局统计", "Runtime/Flow/RecentRounds.cs" },
            { "音效设置", "Runtime/Audio/WindSound.cs" },
            { "场地与地表", "Runtime/Course/SceneCourse.cs" },
            { "接力规则", "Runtime/Relay/AnimalRelay.cs" },
            { "距离计分", "Runtime/Score/RunDistance.cs" }
        };
        Vector2 scroll;

        [MenuItem("Qiefei/项目导航")]
        public static void Open() => GetWindow<ProjectNavigation>("大飞企鹅 · 项目导航");

        // Artist templates may live anywhere. No legacy generator or controller is required.
        internal static void ValidateTargets()
        {
            for (int i = 0; i < Modules.GetLength(0); i++)
                RequireAsset(ProjectRoot + Modules[i, 1]);
            var catalog = ActorTemplateEditor.Catalog;
            foreach (var role in ActorTemplateEditor.Roles)
                if (!ActorTemplateEditor.Lookup(catalog, role))
                    throw new InvalidOperationException("角色目录缺少模板 " + role);
        }

        static UnityEngine.Object RequireAsset(string path) =>
            AssetDatabase.LoadMainAssetAtPath(path) ?? throw new InvalidOperationException("Missing project asset: " + path);

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("试玩场景", EditorStyles.boldLabel);
            if (GUILayout.Button("定位场景中的飞行与声音参数")) SelectSceneEntry();
            // 美术侧的自然尾流和镜头参数共用内容资源入口。
            if (GUILayout.Button("调节拖尾、自然气流与镜头")) SelectAsset(CatalogPath);
            if (GUILayout.Button("替换节点旗面与救援标志")) SelectAsset(CatalogPath);
            if (GUILayout.Button("查看节点旗原图")) SelectAsset(ProjectRoot + "Runtime/Content/NodeFlags");
            if (GUILayout.Button("打开数值工作台")) TuningWorkbench.Open();
            if (GUILayout.Button("批量试跑已发布航程")) RangeStudyWindow.Open();
            if (GUILayout.Button("查看飞行与变焦遥测")) FlightTelemetryWindow.Open();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("运行模块", EditorStyles.boldLabel);
            for (int i = 0; i < Modules.GetLength(0); i++)
                if (GUILayout.Button(Modules[i, 0])) SelectAsset(ProjectRoot + Modules[i, 1]);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("角色模板与资源", EditorStyles.boldLabel);
            if (GUILayout.Button("从模型创建角色模板")) ActorTemplateWindow.Open();
            if (GUILayout.Button("打开角色动作预览")) ActorPreviewWindow.Open();
            var catalog = ActorTemplateEditor.Catalog;
            AssetButton("角色目录", catalog);
            for (int i = 0; i < ActorTemplateEditor.Roles.Length; i++)
            {
                var prefab = ActorTemplateEditor.Lookup(catalog, ActorTemplateEditor.Roles[i]);
                var template = prefab ? prefab.GetComponent<ActorArtTemplate>() : null;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(ActorTemplateEditor.Names[i], GUILayout.Width(68));
                    AssetButton("模板", prefab);
                    AssetButton("模型", ModelSource(template));
                    var controller = template && template.mode == ActorMotionMode.Controller && template.animator
                        ? template.animator.runtimeAnimatorController : null;
                    AssetButton("状态机", controller);
                    var pose = template ? template.GetComponent<ActorPoseDriver>() : null;
                    AssetButton("控制", pose ? MonoScript.FromMonoBehaviour(pose) : null);
                    using (new EditorGUI.DisabledScope(!template))
                        if (GUILayout.Button("预览")) ActorPreviewWindow.OpenTemplate(i, null);
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("主角候选模板", EditorStyles.boldLabel);
            HeroCandidate(catalog, "雪冠企鹅", HeroFolder + "Snowcap/HeroPenguin.prefab");
            HeroCandidate(catalog, "标准企鹅", HeroFolder + "Standard/StandardPenguin.prefab");
            HeroCandidate(catalog, "原版企鹅", HeroFolder + "HeroPenguin.prefab");
            EditorGUILayout.EndScrollView();
        }

        // Optional shortcuts for comparing the shipped examples. No path here is a
        // build requirement, and selecting or previewing one never changes the roster.
        static void HeroCandidate(ActorPrefabCatalog catalog, string label, string path)
        {
            const string role = "HeroPenguin";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(68));
                if (!prefab) { EditorGUILayout.LabelField("未导入"); return; }
                AssetButton("定位", prefab);
                if (GUILayout.Button("预览"))
                    ActorPreviewWindow.OpenTemplate(Array.IndexOf(ActorTemplateEditor.Roles, role), prefab);
                bool active = ActorTemplateEditor.Lookup(catalog, role) == prefab;
                using (new EditorGUI.DisabledScope(active || !catalog || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (!GUILayout.Button(active ? "当前主角" : "绑定为主角")) return;
                    try { ActorTemplateEditor.Bind(catalog, role, prefab); }
                    catch (InvalidOperationException e) { EditorUtility.DisplayDialog("绑定失败", e.Message, "关闭"); }
                }
            }
        }

        static UnityEngine.Object ModelSource(ActorArtTemplate template)
        {
            if (!template) return null;
            var model = template.modelRoot ? template.modelRoot : template.transform;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject);
            if (source) return source;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin && skin.sharedMesh) return skin.sharedMesh;
            var filter = model.GetComponentInChildren<MeshFilter>(true);
            return filter && filter.sharedMesh ? filter.sharedMesh : model.gameObject;
        }

        static void AssetButton(string label, UnityEngine.Object asset)
        {
            using (new EditorGUI.DisabledScope(!asset))
                if (GUILayout.Button(label)) SelectAsset(asset);
        }

        // 打开 Inspector 中的显示项，工作台草稿与已发布参数都不发生写入。
        internal static void LocateNodeHint()
        {
            var target = RequireAsset(CatalogPath);
            using var catalog = new SerializedObject(target);
            var camera = catalog.FindProperty("flightCamera");
            if (camera != null) camera.isExpanded = true;
            var flags = catalog.FindProperty("worldFlags");
            if (flags != null) flags.isExpanded = true;
            SelectAsset(target);
        }

        static void SelectAsset(string path) => SelectAsset(RequireAsset(path));

        static void SelectAsset(UnityEngine.Object asset)
        {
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
