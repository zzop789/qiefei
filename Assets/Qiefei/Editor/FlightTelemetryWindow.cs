using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // A read-only live scope for the committed rules frame, using the same axes as the side view.
    public sealed class FlightTelemetryWindow : EditorWindow
    {
        DemoGame game;

        [MenuItem("Qiefei/飞行遥测")]
        public static void Open() => GetWindow<FlightTelemetryWindow>("飞行遥测");

        void OnInspectorUpdate() => Repaint();

        void OnGUI()
        {
            if (Application.isPlaying && game == null)
                game = Object.FindFirstObjectByType<DemoGame>();
            if (!Application.isPlaying || game == null || !game.HasFrame)
            {
                EditorGUILayout.HelpBox("打开 Flight 场景并进入 Play，观察最近提交的物理步。", MessageType.Info);
                return;
            }

            RunFrame f = game.Frame;
            EditorGUILayout.LabelField("阶段", f.Phase.ToString());
            EditorGUILayout.LabelField("旋转中心（米）", $"{f.X:F2}, {f.Y:F2}");
            // Report the rule bank and the remaining arc separately, even while a carrier owns the pose.
            var tricks = f.Stunts;
            EditorGUILayout.LabelField("特技积分 / 可用动作", $"{tricks.Points} / {StuntState.Cost}    {tricks.Available}");
            EditorGUILayout.LabelField("本圈转角 / 已完成", $"{tricks.TurnFraction * 360:F1}°    {tricks.Turns} 圈");
            EditorGUILayout.LabelField("扑翼 / 肚皮跳", $"{tricks.Flaps} 次    {tricks.Hops} 次");
            var lens = game.CameraPose;
            EditorGUILayout.LabelField("蓄力 / 方向", $"{f.Charge:P0}  {(f.ChargeReturning ? "回弹" : "上行")}");
            EditorGUILayout.LabelField("击球计时 / 下落（秒）", $"{f.ShotTime:F3}    {f.FallTime:F3}");
            EditorGUILayout.LabelField("实时挥棒偏移（秒）", f.SwingDelay.ToString("F3"));
            if (f.Phase == RunPhase.Charging || f.Phase == RunPhase.Drop)
                EditorGUILayout.LabelField("棒头至旋转中心", $"{f.LineDegrees:F2}°");
            if (f.LaunchSpeed > 0)
                EditorGUILayout.LabelField("离棒角度 / 速度", $"{f.LaunchDegrees:F2}°    {f.LaunchSpeed:F2} m/s");
            // The projection locks both physical anchors. Report optical travel separately from speed.
            EditorGUILayout.LabelField("速度变焦量 / 滤波加速度", $"{lens.ZoomFraction:P1}    {lens.SpeedChange:F2} m/s²");
            EditorGUILayout.LabelField("垂直视场角 / 机距", $"{lens.Lens.FieldOfView:F1}°    {lens.Lens.Distance:F2} m");
            EditorGUILayout.LabelField("实际倍率 / 挥棒特写权重", $"{lens.Lens.Magnification:F2}×    {lens.Lens.SwingWeight:P0}");
            EditorGUILayout.LabelField("地平线 / 可见宽度", $"{.5f - lens.CenterY / (2f * lens.HalfHeight):P2}    {lens.Lens.HalfWidth * 2:F1} m");
            if (f.Phase != RunPhase.Flight) return;
            var air = new Vector2(f.Vx, f.Vy);
            EditorGUILayout.LabelField("空速（米/秒）", air.magnitude.ToString("F2"));
            EditorGUILayout.LabelField("攻角（度）", (f.AttackAngle * Mathf.Rad2Deg).ToString("F1"));
            EditorGUILayout.LabelField("角速度（弧度/秒）", f.Omega.ToString("F2"));
            EditorGUILayout.LabelField("按键角加速度（弧度/秒²）", f.InputAcceleration.ToString("F2"));
            EditorGUILayout.LabelField("回正角加速度（弧度/秒²）", f.AlignmentAcceleration.ToString("F2"));
            EditorGUILayout.LabelField("阻尼角加速度（弧度/秒²）", f.DampingAcceleration.ToString("F2"));
            EditorGUILayout.LabelField("迎风面积比 / 阻力减速度", $"{f.Area:F2} / {f.DragAcceleration:F2} 米/秒²");
            EditorGUILayout.LabelField("免重力 / 旋转中心触顶", $"{f.GravityFree} / {f.CeilingContact}");
            EditorGUILayout.LabelField("蓝色：航迹方向     橙色：头部方向");
            Rect diagram = GUILayoutUtility.GetRect(140, 125, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(diagram, new Color(0.11f, 0.14f, 0.17f));
            Vector2 center = diagram.center;
            Handles.BeginGUI();
            Color previous = Handles.color;
            Arrow(center, new Vector2(air.x, -air.y).normalized, 52, Color.cyan);
            Arrow(center, new Vector2(Mathf.Cos(f.Angle), -Mathf.Sin(f.Angle)), 40, new Color(1f, 0.62f, 0.24f));
            Handles.color = previous;
            Handles.EndGUI();
        }

        static void Arrow(Vector2 origin, Vector2 direction, float length, Color color)
        {
            Handles.color = color;
            Vector2 end = origin + direction * length;
            Vector2 cross = new Vector2(-direction.y, direction.x) * 4;
            Handles.DrawLine(origin, end);
            Handles.DrawLine(end, end - direction * 8 + cross);
            Handles.DrawLine(end, end - direction * 8 - cross);
        }
    }
}
