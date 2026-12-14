using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei
{
    // Only the editor binds a template to a role. The catalog stays untouched until the
    // artist opts in, so importing a model never displaces an existing character.
    public static class ActorTemplateEditor
    {
        internal static string[] Roles => ActorAssetBuilder.Roles;
        internal static readonly string[] Names = Array.ConvertAll(Roles, role => role switch
        {
            "HeroPenguin" => "主角企鹅", "SnowBatter" => "挥棒雪人",
            "Elephant" => "大象", "Giraffe" => "长颈鹿",
            "Runner" => "奔跑野人", "RelayPenguin" => "接力企鹅",
            _ => role
        });
        internal static ActorPrefabCatalog Catalog => AssetDatabase.LoadAssetAtPath<ActorPrefabCatalog>(ActorAssetBuilder.Catalog);

        internal static GameObject Lookup(ActorPrefabCatalog catalog, string role)
        {
            if (catalog && catalog.actors != null)
                foreach (var entry in catalog.actors)
                    if (entry.id == role) return entry.prefab;
            return null;
        }

        internal static bool IsSource(GameObject source) =>
            source && AssetDatabase.IsMainAsset(source) && PrefabUtility.IsPartOfPrefabAsset(source);

        internal static ActorActionBinding[] Slots(string role) =>
            Array.ConvertAll(ActorArtTemplate.RequiredActions(role), action => new ActorActionBinding { action = action });

        // Explicit editor convenience only. Names are neither required nor consulted when the game runs.
        // Ambiguous nodes stay empty so a duplicated bone can never silently capture the wrong socket.
        public static int FillStandardSockets(ActorArtTemplate template)
        {
            var data = new SerializedObject(template);
            var nodes = template.GetComponentsInChildren<Transform>(true);
            int filled = 0;
            void Map(string field, string socketName)
            {
                var slot = data.FindProperty(field);
                if (slot.objectReferenceValue) return;
                Transform candidate = null;
                foreach (var node in nodes)
                {
                    if (node.name != socketName) continue;
                    if (candidate) return;
                    candidate = node;
                }
                if (!candidate) return;
                slot.objectReferenceValue = candidate;
                filled++;
            }
            Map(nameof(template.bodyOrigin), "SO_Origin");
            Map(nameof(template.grip), "SO_Grip");
            Map(nameof(template.beak), "SO_Beak");
            Map(nameof(template.back), "SO_Back");
            Map(nameof(template.foot), "SO_Foot");
            Map(nameof(template.trail), "SO_Trail");
            if (filled > 0) data.ApplyModifiedProperties();
            return filled;
        }

        // Wrap the source instance rather than unpacking it. Subsequent artist edits
        // propagate through the nested prefab; the wrapper owns all game bindings.
        public static GameObject CreateTemplate(GameObject source, string role, string outputPath, ActorPrefabCatalog bindTo = null)
        {
            if (!IsSource(source)) throw new ArgumentException("请选择 Project 中的模型或预制件根资源。");
            if (Array.IndexOf(Roles, role) < 0) throw new ArgumentException("未知角色 " + role);
            if (string.IsNullOrEmpty(outputPath) || !outputPath.StartsWith("Assets/", StringComparison.Ordinal) ||
                !outputPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                outputPath.Contains("/../") || outputPath.Contains('\\') ||
                !AssetDatabase.IsValidFolder(outputPath.Substring(0, outputPath.LastIndexOf('/'))))
                throw new ArgumentException("请选择 Assets 下现有文件夹中的 .prefab 路径。");
            if (File.Exists(outputPath) || AssetDatabase.LoadMainAssetAtPath(outputPath))
                throw new InvalidOperationException("目标已存在。请为新模板另取文件名，原资源不会被覆盖。");
            if (bindTo) EntryIndex(bindTo, role);

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(Path.GetFileNameWithoutExtension(outputPath));
                SceneManager.MoveGameObjectToScene(root, scene);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                model.transform.SetParent(root.transform, false);
                var template = root.AddComponent<ActorArtTemplate>();
                template.role = role;
                template.modelRoot = model.transform;
                template.animator = model.GetComponentInChildren<Animator>(true);
                template.mode = ActorMotionMode.Static;
                template.actions = Slots(role);
                // Fail before creating an asset if the requested immediate binding
                // would be invalid. Unbound drafts may still be saved for editing.
                if (bindTo) ActorAssetBuilder.ValidateTemplate(role, root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, outputPath);
                if (!prefab) throw new InvalidOperationException("保存模板失败 " + outputPath);
                if (bindTo) Bind(bindTo, role, prefab);
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static int EntryIndex(ActorPrefabCatalog catalog, string role)
        {
            if (!catalog || catalog.actors == null) throw new InvalidOperationException("找不到角色目录。");
            int index = Array.FindIndex(catalog.actors, item => item.id == role);
            if (index < 0) throw new InvalidOperationException("角色目录中没有 " + role);
            return index;
        }

        internal static void Bind(ActorPrefabCatalog catalog, string role, GameObject prefab)
        {
            var index = EntryIndex(catalog, role);
            ActorAssetBuilder.ValidateTemplate(role, prefab);
            Undo.RecordObject(catalog, "绑定角色模板");
            catalog.actors[index].prefab = prefab;
            EditorUtility.SetDirty(catalog);
            if (EditorUtility.IsPersistent(catalog)) AssetDatabase.SaveAssetIfDirty(catalog);
        }
    }
}
