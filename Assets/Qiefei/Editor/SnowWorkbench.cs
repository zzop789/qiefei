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
        internal const string Title = "雪痕与掠雪声";
        const string Prefix = "1,Snow,Default,";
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
            bool found = false;
            string[] rows = source;
            for (int i = 1; i < source.Length; i++)
            {
                var columns = TuningSheet.Columns(source[i]);
                if (columns.Length < 2 || columns[1] != "Snow") continue;
                found = true;
                string line = string.Join(",", columns);
                if (line == source[i]) continue;
                if (rows == source) rows = (string[])source.Clone();
                rows[i] = line;
            }
            return found ? rows : source.Concat(Defaults()).ToArray();
        }

        static string[] Defaults() => TuningSheet.Format(new RoundTuning()).Split('\n')
            .Where(line => line.StartsWith(Prefix, StringComparison.Ordinal)).ToArray();

        // Both the quick section and ordinary search show the same names and units.
        internal static string Label(string name) => name switch
        {
            nameof(SnowTuning.TrackEnabled) => "雪痕 · 显示上局目标和滑痕",
            nameof(SnowTuning.ApproachMetres) => "雪痕 · 开始显示剩余米数 (m)",
            nameof(SnowTuning.TrackLength) => "雪痕 · 印痕长度 (m)",
            nameof(SnowTuning.MarkerOpacity) => "雪痕 · 地标不透明度 (0–1)",
            nameof(SnowTuning.PassSeconds) => "雪痕 · 越过后留字 (s)",
            nameof(SnowTuning.SkimEnabled) => "掠雪声 · 开启近地气流",
            nameof(SnowTuning.SkimStartHeight) => "掠雪声 · 起声高度 (m)",
            nameof(SnowTuning.SkimFullHeight) => "掠雪声 · 最强高度 (m)",
            nameof(SnowTuning.SkimGain) => "掠雪声 · 增益 (0–1)",
            nameof(SnowTuning.SkimResponseSeconds) => "掠雪声 · 淡入淡出时间常数 (s)",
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
            EditorGUILayout.HelpBox("远处显示上局停点，靠近后显示还差几米。留字或地标不透明度设为 0 可分别关闭越过提示或地标。", MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("空中掠过雪面", EditorStyles.boldLabel);
            Row(lines, nameof(SnowTuning.SkimEnabled), true);
            Row(lines, nameof(SnowTuning.SkimStartHeight));
            Row(lines, nameof(SnowTuning.SkimFullHeight));
            Row(lines, nameof(SnowTuning.SkimGain));
            Row(lines, nameof(SnowTuning.SkimResponseSeconds));
            EditorGUILayout.HelpBox("按旋转中心离地高度淡入。最强高度须低于起声高度。只在飞行时工作，滑行摩擦仍由 Audio / Ground 控制。", MessageType.None);
            if (GUILayout.Button("仅把雪痕与掠雪声还原为默认草稿"))
            {
                foreach (string row in Defaults())
                {
                    string start = row.Substring(0, row.LastIndexOf(',') + 1);
                    int i = Array.FindIndex(lines, entry => entry.StartsWith(start, StringComparison.Ordinal));
                    if (i > 0) lines[i] = row;
                }
                GUI.FocusControl(null);
                GUI.changed = true;
            }
        }

        static void Row(string[] lines, string field, bool toggle = false)
        {
            string start = Prefix + field + ",";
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
