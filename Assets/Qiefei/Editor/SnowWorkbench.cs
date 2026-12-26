using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Flow: TuningWorkbench edits its own CSV lines. A test landmark is separate from these lines.
    internal sealed class SnowWorkbench
    {
        internal const string Title = "雪痕追逐、冲刺与掠雪声";
        const string Prefix = "1,Snow,Default,";
        const string ChasePrefix = "1,Chase,Default,";
        bool simulate = true;
        float metres = 320;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // The simulated stop is passed to a single editor audition, never to Publish or PlayerPrefs.
        internal float TrialMetres => simulate ? metres : 0f;

        internal void DrawTrial()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                simulate = EditorGUILayout.ToggleLeft("仅试跑时模拟上局停点", simulate, GUILayout.Width(166));
                using (new EditorGUI.DisabledScope(!simulate))
                {
                    float value = EditorGUILayout.FloatField(metres);
                    if (!float.IsNaN(value) && !float.IsInfinity(value)) metres = Mathf.Clamp(value, 1, 1000000);
                    GUILayout.Label("米", GUILayout.Width(22));
                }
            }
            EditorGUILayout.HelpBox("运行 Flight 后，用同种子试跑草稿或已发布值。模拟距离仅用于本轮预览，取消勾选可查看真实雪痕。", MessageType.Info);
        }

        // Older full tables get a complete default section in memory. Never repair a partial section silently.
        internal static string[] Extend(string[] source)
        {
            // Excel sometimes quotes every column. Normalize just this panel's rows in the draft
            // using the publisher's own splitter. Preserve the source and row numbers on failure.
            bool found = false, chase = false;
            string[] rows = source;
            for (int i = 1; i < source.Length; i++)
            {
                var columns = TuningSheet.Columns(source[i]);
                if (columns.Length < 2 || (columns[1] != "Snow" && columns[1] != "Chase")) continue;
                if (columns[1] == "Snow") found = true;
                else chase = true;
                string line = string.Join(",", columns);
                if (line == source[i]) continue;
                if (rows == source) rows = (string[])source.Clone();
                rows[i] = line;
            }
            // 只为完全缺失的旧组补默认值，部分缺行继续报错，不能覆盖手调间距。
            if (!found) rows = rows.Concat(Defaults(Prefix)).ToArray();
            if (!chase) rows = rows.Concat(Defaults(ChasePrefix)).ToArray();
            return rows;
        }

        static string[] Defaults(string prefix) => TuningSheet.Format(new RoundTuning()).Split('\n')
            .Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        // Both the quick section and ordinary search show the same names and units.
        internal static string Label(string name) => name switch
        {
            nameof(SnowTuning.TrackEnabled) => "雪痕 · 显示上局目标和滑痕",
            nameof(SnowTuning.ApproachMetres) => "雪痕 · 地标开始显现距离 (m)",
            nameof(SnowTuning.TrackLength) => "雪痕 · 印痕长度 (m)",
            nameof(SnowTuning.MarkerOpacity) => "雪痕 · 地标不透明度 (0–1)",
            nameof(SnowTuning.PassSeconds) => "雪痕 · 越过后留字 (s)",
            nameof(SnowTuning.SkimEnabled) => "掠雪声 · 开启近地气流",
            nameof(SnowTuning.SkimStartHeight) => "掠雪声 · 起声高度 (m)",
            nameof(SnowTuning.SkimFullHeight) => "掠雪声 · 最强高度 (m)",
            nameof(SnowTuning.SkimGain) => "掠雪声 · 增益 (0–1)",
            nameof(SnowTuning.SkimResponseSeconds) => "掠雪声 · 淡入淡出时间常数 (s)",
            nameof(ChaseTuning.CountdownPercent) => "小地图 · 倒数起点 (%)",
            nameof(ChaseTuning.DigitBounce) => "小地图 · 数字弹跳 (0–1.5)",
            nameof(ChaseTuning.BoostEnabled) => "越线 · 开启一次全速飞行",
            nameof(ChaseTuning.BoostSpeed) => "越线 · 目标合速度 (m/s)",
            nameof(ChaseTuning.BoostSeconds) => "越线 · 全速时长 (s)",
            nameof(ChaseTuning.LiftSpeed) => "越线 · 滑行起飞竖直速度 (m/s)",
            nameof(ChaseTuning.BurstIntensity) => "越线 · 冲刺特效 (0–1.5)",
            nameof(ChaseTuning.SoftFlash) => "越线 · 柔和闪光",
            nameof(ChaseTuning.RushGain) => "越线 · 额外风声 (0–1)",
            nameof(ChaseTuning.AirSize) => "平飞 · 高空外观倍率 (1–2)",
            nameof(ChaseTuning.SwayAmount) => "平飞 · 摆幅 (0–2)",
            nameof(ChaseTuning.SwayRate) => "平飞 · 频率倍率 (0.1–3)",
            _ => name
        };

        // Write only on a deliberate edit. Invalid numbers remain editable until full-sheet validation.
        internal static void DrawRows(string[] lines)
        {
            EditorGUILayout.LabelField("上局目标", EditorStyles.boldLabel);
            Row(lines, nameof(SnowTuning.TrackEnabled), true);
            Row(lines, nameof(SnowTuning.ApproachMetres));
            Row(lines, nameof(SnowTuning.TrackLength));
            Row(lines, nameof(SnowTuning.MarkerOpacity));
            Row(lines, nameof(SnowTuning.PassSeconds));
            // Flow: 试跑按钮和普通查找共用同一批草稿行，外观和运动可以分别试听、对照。
            Row(lines, nameof(ChaseTuning.CountdownPercent), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.DigitBounce), false, ChasePrefix);
            EditorGUILayout.HelpBox("小地图按本次最远距离对比上局停点。关闭雪痕只隐藏地图、地标和印痕。", MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("全速飞行与平飞轻摆", EditorStyles.boldLabel);
            Row(lines, nameof(ChaseTuning.BoostEnabled), true, ChasePrefix);
            Row(lines, nameof(ChaseTuning.BoostSpeed), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.BoostSeconds), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.LiftSpeed), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.BurstIntensity), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.SoftFlash), true, ChasePrefix);
            Row(lines, nameof(ChaseTuning.RushGain), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.AirSize), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.SwayAmount), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.SwayRate), false, ChasePrefix);
            EditorGUILayout.HelpBox("飞行中保留升降速度，接力中越线在脱手时启动。滑行越线轻抬离地。强度或摆幅调到 0 可单独对照画面。", MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("空中掠过雪面", EditorStyles.boldLabel);
            Row(lines, nameof(SnowTuning.SkimEnabled), true);
            Row(lines, nameof(SnowTuning.SkimStartHeight));
            Row(lines, nameof(SnowTuning.SkimFullHeight));
            Row(lines, nameof(SnowTuning.SkimGain));
            Row(lines, nameof(SnowTuning.SkimResponseSeconds));
            EditorGUILayout.HelpBox("按旋转中心离地高度淡入。最强高度须低于起声高度。只在飞行时工作，滑行摩擦仍由 Audio / Ground 控制。", MessageType.None);
            if (GUILayout.Button("仅还原本页的雪痕、追逐和掠雪声草稿"))
            {
                foreach (string row in Defaults(Prefix).Concat(Defaults(ChasePrefix)))
                {
                    string start = row.Substring(0, row.LastIndexOf(',') + 1);
                    int i = Array.FindIndex(lines, entry => entry.StartsWith(start, StringComparison.Ordinal));
                    if (i > 0) lines[i] = row;
                }
                GUI.FocusControl(null);
                GUI.changed = true;
            }
        }

        static void Row(string[] lines, string field, bool toggle = false, string prefix = Prefix)
        {
            string start = prefix + field + ",";
            int index = Array.FindIndex(lines, line => line.StartsWith(start, StringComparison.Ordinal));
            if (index < 1)
            {
                EditorGUILayout.HelpBox("找不到 " + start + " 请核对源表或先校验发布为标准行。", MessageType.Warning);
                return;
            }
            string raw = lines[index].Substring(start.Length);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent(Label(field), start), GUILayout.ExpandWidth(true));
                EditorGUI.BeginChangeCheck();
                if (toggle && float.TryParse(raw, NumberStyles.Float, Invariant, out float flag) && (flag == 0 || flag == 1))
                {
                    bool value = EditorGUILayout.Toggle(flag == 1, GUILayout.Width(86));
                    if (EditorGUI.EndChangeCheck()) lines[index] = start + (value ? "1" : "0");
                }
                else
                {
                    string value = EditorGUILayout.TextField(raw, GUILayout.Width(86));
                    if (EditorGUI.EndChangeCheck()) lines[index] = start + value;
                }
            }
        }
    }
}
