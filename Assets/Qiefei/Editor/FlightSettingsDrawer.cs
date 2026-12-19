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
            (nameof(FlightSettings.ChargeRiseSeconds), "按下至首次满力（秒）"),
            (nameof(FlightSettings.ChargeReturnSeconds), "回弹至空槽时间（秒）"),
            (nameof(FlightSettings.DropToSwingSeconds), "挥棒基准延迟（秒）"),
            (nameof(FlightSettings.RiseAdvanceSeconds), "上行最大提前（秒）"),
            (nameof(FlightSettings.ReboundDelaySeconds), "回弹最大推迟（秒）"),
            (nameof(FlightSettings.SwingSeconds), "挥棒时长（秒）"),
            (nameof(FlightSettings.MinimumLaunchSpeed), "最低击飞速度（米/秒）"),
            (nameof(FlightSettings.MaximumLaunchSpeed), "最高击飞速度（米/秒）"),
            (nameof(FlightSettings.ControlLock), "初击失控时间（秒）"),
            (nameof(FlightSettings.TurnAcceleration), "调姿角加速度（弧度/秒²）"),
            (nameof(FlightSettings.MaxAngularSpeed), "最大角速度（弧度/秒）"),
            (nameof(FlightSettings.ReferenceAirspeed), "力矩基准空速（米/秒）"),
            (nameof(FlightSettings.AlignmentTorque), "基准回正角加速度（弧度/秒²）"),
            (nameof(FlightSettings.AirAngularDamping), "基准气动旋转阻尼（1/秒）"),
            (nameof(FlightSettings.AlignmentSpeedPower), "回正随空速变化的指数"),
            (nameof(FlightSettings.DampingSpeedPower), "阻尼随空速变化的指数"),
            (nameof(FlightSettings.DragAreaPower), "阻力随迎风面积变化的指数"),
            (nameof(FlightSettings.NoseDrag), "正向阻力系数（1/米）"),
            (nameof(FlightSettings.SideDrag), "侧身阻力系数（1/米）"),
            (nameof(FlightSettings.StreamlineSpeed), "进入免重力空速（米/秒）"),
            (nameof(FlightSettings.MaintainGlideSpeed), "维持免重力空速（米/秒）"),
            (nameof(FlightSettings.EnterGlideDegrees), "进入免重力最大攻角（度）"),
            (nameof(FlightSettings.ExitGlideDegrees), "维持免重力最大攻角（度）"),
            // Expose the same two vertical responses when a scene overrides the published flight profile.
            (nameof(FlightSettings.FlapDeltaSpeed), "特技 · 扑翼向上增速（米/秒）"),
            (nameof(FlightSettings.BellyHopSpeed), "特技 · 肚皮跳初速（米/秒）"),
            (nameof(FlightSettings.IceDeceleration), "冰面滑动减速度（米/秒²）"),
            (nameof(FlightSettings.SnowDeceleration), "雪面滑动减速度（米/秒²）"),
            (nameof(FlightSettings.PowderDeceleration), "粉雪滑动减速度（米/秒²）")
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
