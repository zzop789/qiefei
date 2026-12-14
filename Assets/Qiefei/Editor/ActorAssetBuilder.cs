using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Qiefei
{
    // Shared gate for binding, preview and builds. Validate the selected contract, never a demonstration rig's names.
    public static class ActorAssetBuilder
    {
        public const string Catalog = "Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset";
        internal static readonly string[] Roles = { "HeroPenguin", "SnowBatter", "Elephant", "Giraffe", "Runner", "RelayPenguin" };

        [MenuItem("Qiefei/角色动画/检查角色资产")]
        public static void Validate()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ActorPrefabCatalog>(Catalog);
            if (!catalog || catalog.actors == null || catalog.actors.Length != Roles.Length)
                throw new InvalidOperationException("角色目录需要六个唯一角色 " + Catalog);
            foreach (string role in Roles) ValidateTemplate(role, catalog.Find(role));
            Debug.Log("QIEFEI_ACTORS_READY " + Roles.Length);
        }

        // Calls: the wrapper editor checks its preview instance before saving, then checks the persisted prefab.
        public static void ValidateTemplate(string role, GameObject prefab)
        {
            void Check(bool condition, string reason)
            {
                if (!condition) throw new InvalidOperationException(role + " · " + reason);
            }
            Check(Array.IndexOf(Roles, role) >= 0, "角色未注册");
            Check(prefab && prefab.activeSelf, "模板缺失或未激活");
            var art = prefab.GetComponent<ActorArtTemplate>();
            Check(art, "根节点缺少 ActorArtTemplate");
            Check(string.IsNullOrEmpty(art.role) || art.role == role, "模板角色不匹配 " + art.role);
            bool Inside(Transform t) => t && t.IsChildOf(prefab.transform);
            // Prefab assets are not live scene objects. Check their saved activation flags up to the template root.
            bool Active(Transform node)
            {
                for (; node && node != prefab.transform; node = node.parent)
                    if (!node.gameObject.activeSelf) return false;
                return node == prefab.transform;
            }
            foreach (var point in new[] {art.modelRoot, art.beak, art.back, art.bodyOrigin, art.foot, art.grip, art.trail})
                Check(!point || Inside(point), "模型及挂点必须位于模板内部");
            Check(!art.animator || Inside(art.animator.transform), "Animator 必须位于模板内部");
            foreach (var driver in prefab.GetComponents<ActorPoseDriver>()) driver.ValidateRig();

            bool visible = false;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r.forceRenderingOff || !Active(r.transform)) continue;
                Mesh mesh;
                if (r is SkinnedMeshRenderer skin)
                {
                    mesh = skin.sharedMesh;
                    if (mesh && mesh.bindposeCount > 0)
                    {
                        var bones = skin.bones;
                        // An optimized FBX can keep all bones inside its Avatar instead of exposing scene transforms.
                        bool optimized = bones.Length == 0 && skin.GetComponentInParent<Animator>() &&
                            AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModelImporter { optimizeGameObjects: true };
                        Check(optimized || mesh.bindposeCount == bones.Length, "蒙皮绑定数量不符 " + r.name);
                        foreach (var bone in bones) Check(Inside(bone), "蒙皮骨骼缺失或在模板外 " + r.name);
                    }
                }
                else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter filter)) mesh = filter.sharedMesh;
                else continue;
                Check(mesh && mesh.vertexCount > 0 && mesh.subMeshCount > 0, "网格缺失或为空 " + r.name);
                var materials = r.sharedMaterials;
                Check(materials.Length >= mesh.subMeshCount, "材质槽少于子网格数量 " + r.name);
                for (int i = 0; i < materials.Length; i++)
                    Check(materials[i], r.name + " 材质槽 " + i + " 缺少材质");
                visible = true;
            }
            Check(visible, "没有可见的网格");
            if (art.mode == ActorMotionMode.Static) return;
            Check(art.animator && art.animator.enabled && !art.animator.applyRootMotion, "请指定已启用的 Animator 并关闭 Root Motion");
            Check(Active(art.animator.transform), "Animator 或其父节点未激活");
            AnimatorController controller = null;
            var overrides = art.animator.runtimeAnimatorController as AnimatorOverrideController;
            if (art.mode == ActorMotionMode.Controller)
            {
                var runtime = art.animator.runtimeAnimatorController;
                while (runtime is AnimatorOverrideController wrapper) runtime = wrapper.runtimeAnimatorController;
                controller = runtime as AnimatorController;
                Check(controller, "缺少 Animator Controller");
                if (!string.IsNullOrEmpty(art.actionParameter))
                    Check(Array.Exists(controller.parameters, p => p.name == art.actionParameter && p.type == AnimatorControllerParameterType.Int),
                        "找不到整数动作参数 " + art.actionParameter);
            }
            else Check(art.mode == ActorMotionMode.Clips, "未知动作模式");

            var mapped = new HashSet<ActorAction>();
            var clips = new HashSet<AnimationClip>();
            Check(art.actions != null, "缺少动作表");
            foreach (var slot in art.actions)
            {
                Check(slot != null && mapped.Add(slot.action), "动作槽为空或重复 " + slot?.action);
                if (art.mode == ActorMotionMode.Clips)
                {
                    Check(slot.clip && !slot.clip.legacy, slot.action + " 需要非 Legacy 动画片段");
                    clips.Add(slot.clip);
                    continue;
                }
                var layers = controller.layers;
                Check(slot.layer >= 0 && slot.layer < layers.Length, slot.action + " 层索引越界");
                var layer = layers[slot.layer];
                Check(layer.syncedLayerIndex < 0, slot.action + " 不能直接映射同步层，请选择源图层的状态");
                var motion = FindMotion(layer.stateMachine, layer.name, slot.statePath);
                Check(motion, slot.action + " 找不到带 Motion 的完整状态路径 " + slot.statePath);
                if (motion is AnimationClip clip)
                {
                    var actual = overrides ? overrides[clip] : null;
                    clips.Add(actual ? actual : clip);
                }
            }
            foreach (var action in ActorArtTemplate.RequiredActions(role))
                Check(mapped.Contains(action), "缺少动作 " + action);
            foreach (var clip in clips) WarnIfUnbound(role, art.animator, clip);
        }

        // Imported Generic clips address components relative to the assigned Animator, not the wrapper.
        // Optimized rigs and retargeted motion can resolve internally, so a mismatch is advisory only.
        static void WarnIfUnbound(string role, Animator animator, AnimationClip clip)
        {
            if (clip.humanMotion) return;
            var curves = AnimationUtility.GetCurveBindings(clip);
            var references = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            if (curves.Length + references.Length == 0) return;
            bool Matches(EditorCurveBinding binding) => AnimationUtility.GetAnimatedObject(animator.gameObject, binding);
            if (Array.Exists(curves, Matches) || Array.Exists(references, Matches)) return;
            Debug.LogWarning(role + " · " + clip.name + " 的曲线路径在 Animator 下均未匹配，请核对动画根节点或导入设置。", clip);
        }

        static Motion FindMotion(AnimatorStateMachine graph, string path, string target)
        {
            if (!graph) return null;
            foreach (var item in graph.states)
                if (item.state && path + "." + item.state.name == target) return item.state.motion;
            foreach (var item in graph.stateMachines)
            {
                if (!item.stateMachine) continue;
                var motion = FindMotion(item.stateMachine, path + "." + item.stateMachine.name, target);
                if (motion) return motion;
            }
            return null;
        }
    }
}
