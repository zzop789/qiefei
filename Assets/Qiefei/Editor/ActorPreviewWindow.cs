using System;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Scrub native animation assets against their real rig in a private preview scene.
    public sealed class ActorPreviewWindow : EditorWindow
    {
        static readonly string[] Names = { "主角企鹅", "挥棒雪人", "大象", "长颈鹿", "奔跑野人", "接力企鹅" };
        PreviewRenderUtility preview;
        ActorPreviewSkin surface;
        GameObject model;
        int role, action;
        float phase;
        float yaw;
        bool play;
        double lastTick;

        [MenuItem("Qiefei/角色动画/动作预览")]
        public static void Open()
        {
            var window = GetWindow<ActorPreviewWindow>("角色动作预览");
            window.minSize = new Vector2(350, 300);
        }

        void OnDisable()
        {
            surface?.Dispose();
            surface = null;
            preview?.Cleanup();
            preview = null;
            model = null;
        }

        void OnGUI()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ActorPrefabCatalog>(ActorAssetBuilder.Catalog);
            if (!catalog) { EditorGUILayout.HelpBox("先生成角色预制件。", MessageType.Info); return; }
            var picked = EditorGUILayout.Popup("角色", role, Names);
            if (picked != role) { OnDisable(); role = picked; action = 0; phase = 0; }
            string id = ActorAssetBuilder.Roles[role];
            var prefab = catalog.Find(id);
            string[] states = ActorClipAuthoring.States(id);
            int chosen = EditorGUILayout.Popup("动作", action, states);
            if (chosen != action) { action = chosen; phase = 0; }
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Qiefei/Actors/"+id+"/Animation/"+states[action]+".anim");
            if (!clip) { EditorGUILayout.HelpBox("缺少动作片段 " + states[action], MessageType.Error); return; }
            phase = EditorGUILayout.Slider("动作进度", phase, 0, 1);
            yaw = EditorGUILayout.Slider("观察角度", yaw, -90, 90);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(play ? "暂停" : "播放")) { play = !play; lastTick=EditorApplication.timeSinceStartup; }
                if (GUILayout.Button("定位预制件")) Selection.activeObject = prefab;
                if (GUILayout.Button("定位片段")) Selection.activeObject = clip;
            }
            var rect = GUILayoutUtility.GetRect(64, 20000, 96, 20000, GUILayout.ExpandHeight(true));
            if (Event.current.type != EventType.Repaint || rect.width < 2 || rect.height < 2) return;
            if (preview == null)
            {
                preview = new PreviewRenderUtility();
                model = preview.InstantiatePrefabInScene(prefab);
                model.GetComponent<Animator>().enabled = false;
                surface = new ActorPreviewSkin(model);
                preview.lights[0].transform.rotation = Quaternion.Euler(38, -24, 0);
                preview.lights[0].intensity = 1.2f;
                preview.lights[1].intensity = .65f;
                preview.ambientColor = new Color(.55f,.59f,.64f);
            }
            if (play)
            {
                var now = EditorApplication.timeSinceStartup;
                phase = Mathf.Repeat(phase + (float)(now - lastTick) / Mathf.Max(.02f,clip.length), 1);
                lastTick = now;
                Repaint();
            }
            clip.SampleAnimation(model, phase * clip.length);
            surface.Refresh();
            bool penguin = id.EndsWith("Penguin", StringComparison.Ordinal);
            Vector3 center = penguin ? Vector3.zero : new Vector3(.35f, id == "Giraffe" ? 1.85f : 1.15f, 0);
            var camera = preview.camera;
            camera.transform.rotation = Quaternion.Euler(0,yaw,0);
            camera.transform.position = center - camera.transform.forward * 8f;
            camera.orthographic = true;
            camera.orthographicSize = (penguin ? .90f : id == "Giraffe" ? 2.25f : 1.85f) * Mathf.Max(1,rect.height/rect.width);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.17f,.23f,.28f);
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 25f;
            preview.BeginPreview(rect, GUIStyle.none);
            preview.Render(true);
            GUI.DrawTexture(rect,preview.EndPreview(),ScaleMode.StretchToFill,false);
        }
    }
}
