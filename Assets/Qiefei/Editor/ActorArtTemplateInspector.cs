using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Qiefei
{
    // All edits use SerializedProperty so Prefab Mode, nested overrides and Undo work
    // without changing the imported asset or writing into its animation controller.
    [CustomEditor(typeof(ActorArtTemplate))]
    public sealed class ActorArtTemplateInspector : Editor
    {
        ActorArtTemplate Template => (ActorArtTemplate)target;
        SerializedProperty Field(string name) => serializedObject.FindProperty(name);

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var role = Field(nameof(ActorArtTemplate.role));
            int index = Array.IndexOf(ActorTemplateEditor.Roles, role.stringValue);
            int selected = EditorGUILayout.Popup("角色", index, ActorTemplateEditor.Names);
            if (selected >= 0 && selected != index) role.stringValue = ActorTemplateEditor.Roles[selected];
            Node<Transform>(nameof(ActorArtTemplate.modelRoot), "模型根");
            EditorGUILayout.PropertyField(Field(nameof(ActorArtTemplate.offset)), new GUIContent("外观位置校正"));
            if (role.stringValue == "RelayPenguin")
                EditorGUILayout.PropertyField(Field(nameof(ActorArtTemplate.heldOffset)), new GUIContent("叠滑外观校正", "接住主角后额外叠加的局部偏移，单位为米。"));
            var mode = Field(nameof(ActorArtTemplate.mode));
            EditorGUILayout.PropertyField(mode, new GUIContent("动作模式"));
            if (selected < 0)
                EditorGUILayout.HelpBox("请选择目标角色以列出动作、预览和绑定。", MessageType.Info);
            if ((ActorMotionMode)mode.enumValueIndex != ActorMotionMode.Static)
            {
                Node<Animator>(nameof(ActorArtTemplate.animator), "动画组件");
                DrawAnimatorOptions(Field(nameof(ActorArtTemplate.animator)).objectReferenceValue as Animator);
                if (selected >= 0) DrawActions(role.stringValue, (ActorMotionMode)mode.enumValueIndex);
            }
            else EditorGUILayout.HelpBox("静态展示，无需 Animator 或动作片段。已有映射会保留。", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("挂点（可选）", EditorStyles.boldLabel);
            Node<Transform>(nameof(ActorArtTemplate.bodyOrigin), "躯干中心");
            Node<Transform>(nameof(ActorArtTemplate.beak), "喙");
            Node<Transform>(nameof(ActorArtTemplate.back), "背部");
            Node<Transform>(nameof(ActorArtTemplate.grip), "接力抓取点");
            Node<Transform>(nameof(ActorArtTemplate.foot), "脚底");
            Node<Transform>(nameof(ActorArtTemplate.trail), "拖尾起点");
            serializedObject.ApplyModifiedProperties();
            if (GUILayout.Button("按标准名补齐空挂点"))
            {
                int count = ActorTemplateEditor.FillStandardSockets(Template);
                EditorUtility.DisplayDialog("标准挂点", $"已补齐 {count} 个挂点。已填、重名或找不到的节点保持原样。", "关闭");
            }
            if (selected >= 0) Tools(selected);
        }

        // Only write an explicit override on the animator inside the open template.
        // Never apply the override to the FBX, nested prefab source or a scene instance.
        void DrawAnimatorOptions(Animator animator)
        {
            if (!animator)
            {
                EditorGUILayout.HelpBox("在预制件模式下，为动画所对应的模型根添加或选择 Animator。", MessageType.Info);
                return;
            }
            if (!animator.transform.IsChildOf(Template.transform))
            {
                EditorGUILayout.HelpBox("请选择模板内部的 Animator。", MessageType.Error);
                return;
            }
            if (!animator.applyRootMotion) return;
            EditorGUILayout.HelpBox("角色位移由游戏控制。请在外层模板中关闭 Animator 的 Root Motion。", MessageType.Warning);
            var stage = PrefabStageUtility.GetPrefabStage(Template.gameObject);
            if (stage == null || stage.prefabContentsRoot != Template.gameObject || EditorUtility.IsPersistent(animator))
            {
                if (ActorTemplateEditor.IsSource(Template.gameObject) && GUILayout.Button("打开模板预制件"))
                    AssetDatabase.OpenAsset(Template.gameObject);
                return;
            }
            if (!GUILayout.Button("仅在模板中关闭 Root Motion")) return;
            Undo.RecordObject(animator, "关闭角色模板 Root Motion");
            animator.applyRootMotion = false;
            if (PrefabUtility.IsPartOfPrefabInstance(animator))
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }

        // Pick by relative hierarchy, including inactive bones in model prefabs.
        void Node<T>(string field, string title) where T : Component
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(Field(field), new GUIContent(title));
                if (!GUILayout.Button("选择", GUILayout.Width(45))) return;
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("清空"), false, () => Assign(null));
                foreach (var component in Template.GetComponentsInChildren<T>(true))
                {
                    string path = AnimationUtility.CalculateTransformPath(component.transform, Template.transform);
                    // A menu item that doubles as a submenu cannot be clicked.
                    if (string.IsNullOrEmpty(path)) path = "模板根";
                    else if (component.transform.childCount > 0) path += "/选中此节点";
                    menu.AddItem(new GUIContent(path),
                        Field(field).objectReferenceValue == component, () => Assign(component));
                }
                menu.ShowAsContext();
            }

            void Assign(T node)
            {
                if (!target) return;
                serializedObject.Update();
                Field(field).objectReferenceValue = node;
                serializedObject.ApplyModifiedProperties();
            }
        }

        void DrawActions(string role, ActorMotionMode mode)
        {
            bool controller = mode == ActorMotionMode.Controller;
            var parameter = Field(nameof(ActorArtTemplate.actionParameter));
            if (controller) EditorGUILayout.PropertyField(parameter, new GUIContent("整数参数（选填）"));
            var actions = Field(nameof(ActorArtTemplate.actions));
            var required = ActorArtTemplate.RequiredActions(role);
            string names = string.Join(" · ", required);
            EditorGUILayout.HelpBox("本角色需要 " + names, MessageType.Info);
            if (GUILayout.Button("补齐角色动作"))
            {
                foreach (var action in required)
                {
                    if (Template.Binding(action) != null) continue;
                    // Unity duplicates the last serialized array item on growth. Clear
                    // the new row so a missing action can never inherit another pose.
                    int i = actions.arraySize++;
                    var row = actions.GetArrayElementAtIndex(i);
                    row.FindPropertyRelative("action").enumValueIndex = (int)action;
                    row.FindPropertyRelative("statePath").stringValue = "";
                    row.FindPropertyRelative("layer").intValue = 0;
                    row.FindPropertyRelative("parameterValue").intValue = 0;
                    row.FindPropertyRelative("clip").objectReferenceValue = null;
                }
            }
            for (int i = 0; i < actions.arraySize; i++)
            {
                var row = actions.GetArrayElementAtIndex(i);
                using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("action"), new GUIContent("游戏动作"));
                    if (GUILayout.Button("移除", GUILayout.Width(45)))
                    {
                        actions.DeleteArrayElementAtIndex(i);
                        break;
                    }
                }
                if (!controller)
                {
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("clip"), new GUIContent("动画片段"));
                    continue;
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("statePath"), new GUIContent("完整状态路径"));
                    if (GUILayout.Button("选择", GUILayout.Width(45))) ChooseState(row.propertyPath);
                }
                EditorGUILayout.PropertyField(row.FindPropertyRelative("layer"), new GUIContent("层索引"));
                if (!string.IsNullOrEmpty(parameter.stringValue))
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("parameterValue"), new GUIContent("整数参数值"));
            }
        }

        // State names alone need not be unique. Retain both layer index and the
        // complete nested path even when an override controller supplies the clips.
        void ChooseState(string rowPath)
        {
            var runtime = Template.animator ? Template.animator.runtimeAnimatorController : null;
            while (runtime is AnimatorOverrideController overrides) runtime = overrides.runtimeAnimatorController;
            var menu = new GenericMenu();
            if (runtime is AnimatorController controller)
            {
                var layers = controller.layers;
                for (int i = 0; i < layers.Length; i++)
                {
                    if (layers[i].syncedLayerIndex >= 0)
                    {
                        menu.AddDisabledItem(new GUIContent(layers[i].name + "（同步层，请选择对应主层）"));
                        continue;
                    }
                    AddStates(layers[i].stateMachine, i, layers[i].name);
                }
            }
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("请先为 Animator 配置状态机"));
            menu.ShowAsContext();

            void AddStates(AnimatorStateMachine machine, int layer, string prefix)
            {
                if (!machine) return;
                foreach (var child in machine.states)
                {
                    if (!child.state || !child.state.motion) continue;
                    string path = prefix + "." + child.state.name;
                    menu.AddItem(new GUIContent(path), false, () =>
                    {
                        if (!target) return;
                        serializedObject.Update();
                        var row = Field(rowPath);
                        if (row == null) return;
                        row.FindPropertyRelative("statePath").stringValue = path;
                        row.FindPropertyRelative("layer").intValue = layer;
                        serializedObject.ApplyModifiedProperties();
                    });
                }
                foreach (var child in machine.stateMachines)
                    AddStates(child.stateMachine, layer, prefix + "." + child.stateMachine.name);
            }
        }

        // Never insert a scene object or an unsaved Prefab Mode instance in Resources.
        void Tools(int role)
        {
            var prefab = Template.gameObject;
            var stage = PrefabStageUtility.GetPrefabStage(prefab);
            if (stage != null && stage.prefabContentsRoot == prefab && !stage.scene.isDirty)
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath);
            if (!ActorTemplateEditor.IsSource(prefab))
            {
                EditorGUILayout.HelpBox("将根组件保存为预制件后即可检查、预览和绑定。", MessageType.Info);
                return;
            }
            string id = ActorTemplateEditor.Roles[role];
            try
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("检查模板"))
                    {
                        ActorAssetBuilder.ValidateTemplate(id, prefab);
                        EditorUtility.DisplayDialog("检查模板", "角色模板检查通过。", "关闭");
                    }
                    if (GUILayout.Button("预览模板")) ActorPreviewWindow.OpenTemplate(role, prefab);
                }
                var catalog = ActorTemplateEditor.Catalog;
                var current = ActorTemplateEditor.Lookup(catalog, id);
                if (current == prefab) EditorGUILayout.LabelField("当前角色已绑定此模板。");
                else if (GUILayout.Button("绑定到角色目录"))
                    ActorTemplateEditor.Bind(catalog, id, prefab);
            }
            catch (InvalidOperationException e) { EditorUtility.DisplayDialog("模板检查失败", e.Message, "关闭"); }
        }
    }
}
