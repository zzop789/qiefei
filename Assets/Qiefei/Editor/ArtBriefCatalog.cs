using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // The imported Unity objects are authoritative. No scene, prefab stage or catalog is saved here.
    public static class ArtBriefCatalog
    {
        [Serializable] public sealed class Snapshot
        {
            public int format = 1;
            public string unity = Application.unityVersion;
            public string catalog = ActorAssetBuilder.Catalog;
            public List<Role> roles = new();
            public List<Template> templates = new();
            public string[] prefabs;
        }

        [Serializable] public sealed class Role
        {
            public string id, name, path;
            public string[] required;
        }

        [Serializable] public sealed class Template
        {
            public string path, guid, role, mode, driver, error;
            public string[] dependencies;
            public List<Mapping> actions = new();
            public List<Socket> sockets = new();
        }

        [Serializable] public sealed class Mapping
        {
            public string key, state, clip;
            public int layer;
        }

        [Serializable] public sealed class Socket
        {
            public string key, path;
        }

        // Use the same gate as binding a character. Drafts can fail individually. A broken
        // catalog is never a valid release and must leave the previous files untouched.
        public static Template Inspect(string path, GameObject root, string boundRole)
        {
            if (!root) throw new InvalidOperationException("无法读取 Prefab " + path);
            var art = root.GetComponent<ActorArtTemplate>();
            if (!art && boundRole == null) return null;
            var t = new Template
            {
                path = path, guid = AssetDatabase.AssetPathToGUID(path),
                role = boundRole ?? art.role ?? "",
                mode = art ? art.mode.ToString() : "",
                dependencies = AssetDatabase.GetDependencies(path, true)
                    .Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) && File.Exists(p))
                    .Append(path).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray()
            };
            try
            {
                ActorAssetBuilder.ValidateTemplate(t.role, root);
                // 与运行时一样按模板根节点的组件顺序列出所有动作校正。保留旧约束的具体类型。
                t.driver = string.Join("、", root.GetComponents<ActorPoseDriver>()
                    .Where(driver => driver.enabled)
                    .Select(driver => driver is ActorReachDriver reach
                        ? reach.constraint.ToString() : driver.GetType().Name));
                void Add(string key, Transform point)
                {
                    if (point) t.sockets.Add(new Socket
                    {
                        key = key,
                        path = point == root.transform ? "." : AnimationUtility.CalculateTransformPath(point, root.transform)
                    });
                }
                Add(nameof(art.bodyOrigin), art.bodyOrigin);
                Add(nameof(art.grip), art.grip);
                Add(nameof(art.trail), art.trail);
                Add(nameof(art.beak), art.beak);
                Add(nameof(art.back), art.back);
                Add(nameof(art.foot), art.foot);
                if (art.mode != ActorMotionMode.Static)
                    foreach (var slot in art.actions)
                    {
                        var controller = art.mode == ActorMotionMode.Controller;
                        t.actions.Add(new Mapping
                        {
                            key = slot.action.ToString(),
                            state = controller ? slot.statePath : "", layer = controller ? slot.layer : 0,
                            clip = controller ? "" : slot.clip.name
                        });
                    }
            }
            catch (Exception ex)
            {
                if (boundRole != null) throw new InvalidOperationException(path + " · " + ex.Message, ex);
                t.error = ex.Message;
                t.actions.Clear();
                t.sockets.Clear();
            }
            return t;
        }

        public static Snapshot Capture()
        {
            var catalog = ActorTemplateEditor.Catalog;
            if (!catalog || catalog.actors == null || catalog.actors.Length != ActorTemplateEditor.Roles.Length)
                throw new InvalidOperationException("请核对角色目录及唯一 ID");
            if (EditorUtility.IsDirty(catalog))
                throw new InvalidOperationException("角色目录有未保存修改，保存后再同步。");
            var snapshot = new Snapshot();
            var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < ActorTemplateEditor.Roles.Length; i++)
            {
                var id = ActorTemplateEditor.Roles[i];
                var path = AssetDatabase.GetAssetPath(catalog.Find(id));
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || bindings.ContainsKey(path))
                    throw new InvalidOperationException("角色模板引用缺失或重复 " + id);
                bindings.Add(path, id);
                snapshot.roles.Add(new Role
                {
                    id = id, name = ActorTemplateEditor.Names[i], path = path,
                    required = Array.ConvertAll(ActorArtTemplate.RequiredActions(id), a => a.ToString())
                });
            }
            snapshot.prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            foreach (var path in snapshot.prefabs)
            {
                bindings.TryGetValue(path, out var id);
                var template = Inspect(path, AssetDatabase.LoadAssetAtPath<GameObject>(path), id);
                if (template != null) snapshot.templates.Add(template);
                bindings.Remove(path);
            }
            if (bindings.Count > 0)
                throw new InvalidOperationException("正式模板尚未完成导入 " + string.Join(", ", bindings.Keys));
            return snapshot;
        }
    }
}
