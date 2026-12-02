using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Labels map directly to the serialized scene fields. Undo and prefab overrides stay with Unity.
    [CustomPropertyDrawer(typeof(FlightSettings))]
    public sealed class FlightSettingsDrawer : PropertyDrawer
    {
        static readonly (string field, string label)[] Rows =
        {
            (nameof(FlightSettings.ViewBottom), "取景底线（米）"),
            (nameof(FlightSettings.ViewHeight), "取景高度（米）"),
            (nameof(FlightSettings.PivotForward), "旋转中心前向偏移（米）"),
            (nameof(FlightSettings.PivotUp), "旋转中心向上偏移（米）"),
            (nameof(FlightSettings.Gravity), "重力加速度（米/秒²）"),
            (nameof(FlightSettings.MinimumLaunchSpeed), "最低击飞速度（米/秒）"),
            (nameof(FlightSettings.MaximumLaunchSpeed), "最高击飞速度（米/秒）"),
            (nameof(FlightSettings.ControlLock), "初击失控时间（秒）"),
            (nameof(FlightSettings.StreamlineSpeed), "正向免重力速度门槛（米/秒）")
        };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
            EditorGUIUtility.singleLineHeight + (property.isExpanded ? Rows.Length * RowHeight : 0);

        static float RowHeight => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, "飞行与镜头参数", true);
            if (property.isExpanded)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    foreach (var item in Rows)
                    {
                        row.y += RowHeight;
                        EditorGUI.PropertyField(row, property.FindPropertyRelative(item.field), new GUIContent(item.label));
                    }
                }
            }
            EditorGUI.EndProperty();
        }
    }
}
