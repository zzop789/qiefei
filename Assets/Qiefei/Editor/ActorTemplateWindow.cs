using System;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Open from a selected FBX/prefab or from the project's navigation window.
    public sealed class ActorTemplateWindow : EditorWindow
    {
        [SerializeField] GameObject source;
        [SerializeField] int role;
        [SerializeField] bool bind;

        [MenuItem("Assets/Qiefei/从模型创建角色模板")]
        [MenuItem("Qiefei/角色动画/从模型创建角色模板")]
        public static void Open()
        {
            var window = GetWindow<ActorTemplateWindow>("创建角色模板");
            window.minSize = new Vector2(380, 185);
            window.source = ActorTemplateEditor.IsSource(Selection.activeGameObject) ? Selection.activeGameObject : null;
            window.bind = false;
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("模型将作为子预制件保留引用。新模板默认为 Static，可稍后在根组件配置动画和挂点。", MessageType.Info);
            source = (GameObject)EditorGUILayout.ObjectField("模型 / 预制件", source, typeof(GameObject), false);
            role = EditorGUILayout.Popup("角色", role, ActorTemplateEditor.Names);
            bind = EditorGUILayout.ToggleLeft("创建后绑定到角色目录", bind);
            string id = ActorTemplateEditor.Roles[role];
            var catalog = ActorTemplateEditor.Catalog;
            if (bind)
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("将替换的模板", ActorTemplateEditor.Lookup(catalog, id), typeof(GameObject), false);
            using (new EditorGUI.DisabledScope(!ActorTemplateEditor.IsSource(source) || (bind && !catalog)))
            {
                if (!GUILayout.Button("另存为新模板…")) return;
                string path = EditorUtility.SaveFilePanelInProject("保存角色模板", source.name + "_" + id, "prefab", "为新模板选择未占用的路径。");
                if (string.IsNullOrEmpty(path)) return;
                try
                {
                    var created = ActorTemplateEditor.CreateTemplate(source, id, path, bind ? catalog : null);
                    Selection.activeObject = created;
                    EditorGUIUtility.PingObject(created);
                }
                catch (Exception e) { EditorUtility.DisplayDialog("创建或绑定失败", e.Message, "关闭"); }
            }
        }
    }
}
