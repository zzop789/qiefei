using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // 只在编辑器播放。游戏和预览都逐帧采样，不改变模板上暂停的 Animator。
    internal struct ActorPreviewClock
    {
        public float Phase;
        public bool Playing { get; private set; }
        double previous;

        // Animator.speed 为零时 Unity 可能给出无限状态时长。静态或空状态也必须能拖动和循环。
        public static float Seconds(float stateLength, AnimationClip clip)
        {
            if (stateLength > 0 && float.IsFinite(stateLength)) return stateLength;
            float length = clip ? clip.length : 0;
            return length > 0 && float.IsFinite(length) ? length : 1f;
        }

        // 原生预览与真实模板共用暂停采样。混合状态用当前权重最高的片段做定位和时长回退。
        public static float ControllerSeconds(Animator animator, int layer, List<AnimatorClipInfo> clips,
            out AnimationClip clip)
        {
            var state = animator.GetCurrentAnimatorStateInfo(layer);
            animator.GetCurrentAnimatorClipInfo(layer, clips);
            clip = null;
            float weight = -1;
            foreach (var info in clips)
            {
                if (!info.clip || info.weight <= weight) continue;
                clip = info.clip;
                weight = info.weight;
            }
            return Seconds(state.length, clip);
        }

        public void Toggle(double now)
        {
            previous = now;
            Playing = !Playing;
        }

        public void Tick(double now, float duration)
        {
            if (!Playing || now <= previous) return;
            Phase = Mathf.Repeat(Phase + (float)(now - previous) / Mathf.Max(.02f, duration), 1);
            previous = now;
        }
    }

    // Preview either a catalog role or an unbound prefab, using the game's own
    // binding resolver. All animation and mesh baking stay in the private scene.
    public sealed class ActorPreviewWindow : EditorWindow
    {
        PreviewRenderUtility preview;
        ActorPreviewSkin surface;
        ActorArtTemplate instance;
        ActorClipSampler sampler;
        (Transform node, string name)[] anchors;
        readonly List<AnimatorClipInfo> stateClips = new();
        Bounds frame;
        [SerializeField] bool showAnchors;
        GameObject loaded;
        [SerializeField] GameObject temporary;
        [SerializeField] int role, action;
        float yaw;
        ActorPreviewClock clock;
        AnimationClip clip;
        float duration;
        string error;

        [MenuItem("Qiefei/角色动画/动作预览")]
        public static void Open() => OpenTemplate(0, null);

        internal static void OpenTemplate(int roleIndex, GameObject prefab)
        {
            var window = GetWindow<ActorPreviewWindow>("角色动作预览");
            window.minSize = new Vector2(350, 320);
            window.role = roleIndex;
            window.temporary = prefab;
            window.action = 0;
            window.ResetPreview();
            window.Repaint();
        }

        void OnDisable() => ResetPreview();
        void OnProjectChange() { ResetPreview(); Repaint(); }

        // Start from the prefab's rest pose even when two clips animate disjoint bones.
        void ResetPreview()
        {
            sampler?.Dispose();
            sampler = null;
            anchors = null;
            stateClips.Clear();
            surface?.Dispose();
            surface = null;
            preview?.Cleanup();
            preview = null;
            instance = null;
            loaded = null;
            clip = null;
            duration = 1;
            clock = default;
            error = null;
        }

        void OnGUI()
        {
            int picked = EditorGUILayout.Popup("角色", role, ActorTemplateEditor.Names);
            if (picked != role) { role = picked; temporary = null; action = 0; ResetPreview(); }
            temporary = (GameObject)EditorGUILayout.ObjectField("临时模板", temporary, typeof(GameObject), false);
            string id = ActorTemplateEditor.Roles[role];
            var prefab = temporary ? temporary : ActorTemplateEditor.Lookup(ActorTemplateEditor.Catalog, id);
            if (prefab != loaded) ResetPreview();
            var template = prefab ? prefab.GetComponent<ActorArtTemplate>() : null;
            if (!template)
            {
                EditorGUILayout.HelpBox("请指定带 Actor Art Template 根组件的预制件，或清空临时模板使用角色目录。", MessageType.Info);
                return;
            }

            var actions = ActorArtTemplate.RequiredActions(id);
            if (template.mode != ActorMotionMode.Static)
            {
                int chosen = EditorGUILayout.Popup("动作", action, Array.ConvertAll(actions, a => a.ToString()));
                if (action != chosen)
                {
                    action = chosen;
                    if (template.mode == ActorMotionMode.Controller) ResetPreview();
                    else { clock = default; clip = null; duration = 1; }
                }
                clock.Phase = EditorGUILayout.Slider("动作进度", clock.Phase, 0, 1);
            }
            else EditorGUILayout.LabelField("静态模型 · 无动作");
            yaw = EditorGUILayout.Slider("观察角度", yaw, -180, 180);
            showAnchors = EditorGUILayout.ToggleLeft("显示挂点", showAnchors);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(template.mode == ActorMotionMode.Static || error != null))
                    if (GUILayout.Button(clock.Playing ? "暂停" : "播放")) clock.Toggle(EditorApplication.timeSinceStartup);
                if (GUILayout.Button("定位模板")) Selection.activeObject = prefab;
                using (new EditorGUI.DisabledScope(!clip))
                    if (GUILayout.Button("定位片段")) Selection.activeObject = clip;
                if (GUILayout.Button("重新载入")) ResetPreview();
            }
            if (error != null) { EditorGUILayout.HelpBox(error, MessageType.Error); return; }
            var rect = GUILayoutUtility.GetRect(64, 20000, 96, 20000, GUILayout.ExpandHeight(true));
            if (Event.current.type != EventType.Repaint || rect.width < 2 || rect.height < 2) return;
            try
            {
                if (!instance) Load(id, prefab);
                if (clock.Playing)
                {
                    clock.Tick(EditorApplication.timeSinceStartup, duration);
                    Repaint();
                }
                Sample(actions[action]);
                Render(rect, surface.Refresh());
            }
            catch (Exception e) when (e is not ExitGUIException)
            {
                ResetPreview();
                loaded = prefab;
                error = e.Message;
                Repaint();
            }
        }

        void Load(string id, GameObject prefab)
        {
            ActorAssetBuilder.ValidateTemplate(id, prefab);
            loaded = prefab;
            preview = new PreviewRenderUtility();
            instance = preview.InstantiatePrefabInScene(prefab).GetComponent<ActorArtTemplate>();
            ActorAnimator.Prepare(instance);
            if (instance.mode == ActorMotionMode.Clips) sampler = new ActorClipSampler(instance);
            anchors = new[]
            {
                (instance.bodyOrigin, "躯干中心"), (instance.beak, "喙"), (instance.back, "背部"),
                (instance.grip, "抓取点"), (instance.foot, "脚底"), (instance.trail, "拖尾起点")
            };
            surface = new ActorPreviewSkin(instance.gameObject);
            frame = surface.Refresh();
            preview.lights[0].transform.rotation = Quaternion.Euler(38, -24, 0);
            preview.lights[0].intensity = 1.2f;
            preview.lights[1].intensity = .65f;
            preview.ambientColor = new Color(.55f, .59f, .64f);
        }

        void Sample(ActorAction selected)
        {
            ActorAnimator.SampleTemplate(instance, selected, clock.Phase, sampler);
            if (instance.mode == ActorMotionMode.Static) return;
            var binding = instance.Binding(selected);
            if (instance.mode == ActorMotionMode.Clips)
            {
                clip = binding.clip;
                duration = ActorPreviewClock.Seconds(0, clip);
                return;
            }
            duration = ActorPreviewClock.ControllerSeconds(instance.animator, binding.layer, stateClips, out clip);
        }

        // Frame the full geometry, including props and nested renderers, at any yaw.
        void Render(Rect rect, Bounds bounds)
        {
            // Keep a stable frame while scrubbing so squash and stretch remain visible.
            frame.Encapsulate(bounds);
            bounds = frame;
            if (showAnchors)
                foreach (var anchor in anchors)
                    if (anchor.node) bounds.Encapsulate(anchor.node.position);
            var camera = preview.camera;
            camera.transform.rotation = Quaternion.Euler(0, yaw, 0);
            float radius = Mathf.Max(bounds.extents.magnitude, .01f);
            float width = Mathf.Abs(camera.transform.right.x) * bounds.extents.x +
                          Mathf.Abs(camera.transform.right.z) * bounds.extents.z;
            camera.transform.position = bounds.center - camera.transform.forward * (3 * radius);
            camera.orthographic = true;
            camera.orthographicSize = 1.18f * Mathf.Max(.01f, Mathf.Max(bounds.extents.y, width * rect.height / rect.width));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.17f, .23f, .28f);
            camera.nearClipPlane = radius * .1f;
            camera.farClipPlane = radius * 5;
            preview.BeginPreview(rect, GUIStyle.none);
            preview.Render(true);
            GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill, false);
            if (!showAnchors) return;
            foreach (var (node, name) in anchors)
            {
                if (!node) continue;
                Vector3 point = camera.WorldToViewportPoint(node.position);
                float x = rect.x + point.x * rect.width;
                float y = rect.yMax - point.y * rect.height;
                EditorGUI.DrawRect(new Rect(x - 3, y - 3, 6, 6), Color.yellow);
                GUI.Label(new Rect(Mathf.Min(x + 5, rect.xMax - 62), y - 18, 62, 18), name, EditorStyles.whiteMiniLabel);
            }
        }
    }
}
