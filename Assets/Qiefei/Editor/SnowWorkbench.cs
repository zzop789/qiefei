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
        internal const string Title = "节点旗、伙伴救援与冲刺";
        // 轻摆单独设入口，和完整追逐页编辑同一份草稿。
        internal const string GlideTitle = "平飞摆幅";
        const string Prefix = "1,Snow,Default,";
        const string ChasePrefix = "1,Chase,Default,";
        bool simulate = true;
        float metres = 500;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // The simulated stop is passed to a single editor audition, never to Publish or PlayerPrefs.
        internal float TrialMetres => simulate ? metres : 0f;

        internal void DrawTrial()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                simulate = EditorGUILayout.ToggleLeft("仅试跑时模拟伙伴位置", simulate, GUILayout.Width(166));
                using (new EditorGUI.DisabledScope(!simulate))
                {
                    float value = EditorGUILayout.FloatField(metres);
                    if (!float.IsNaN(value) && !float.IsInfinity(value)) metres = Mathf.Clamp(value, 1, 1000000);
                    GUILayout.Label("米", GUILayout.Width(22));
                }
            }
            EditorGUILayout.HelpBox("运行 Flight 后，用同种子试跑草稿或已发布值。模拟距离仅用于本轮预览，取消勾选可查看上局伙伴位置。", MessageType.Info);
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
            else rows = TuningSheet.MigrateChase(rows);
            return rows;
        }

        static string[] Defaults(string prefix) => TuningSheet.Format(new RoundTuning()).Split('\n')
            .Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        // Both the quick section and ordinary search show the same names and units.
        internal static string Label(string name) => name switch
        {
            nameof(SnowTuning.TrackEnabled) => "伙伴 · 显示小地图和雪坑",
            nameof(SnowTuning.ApproachMetres) => "伙伴 · 标记开始显现距离 (m)",
            nameof(SnowTuning.TrackLength) => "伙伴 · 飞出距离 (m)",
            nameof(SnowTuning.MarkerOpacity) => "伙伴 · 标记不透明度 (0–1)",
            nameof(SnowTuning.PassSeconds) => "伙伴 · 飞出时间 (s)",
            nameof(SnowTuning.SkimEnabled) => "掠雪声 · 开启近地气流",
            nameof(SnowTuning.SkimStartHeight) => "掠雪声 · 起声高度 (m)",
            nameof(SnowTuning.SkimFullHeight) => "掠雪声 · 最强高度 (m)",
            nameof(SnowTuning.SkimGain) => "掠雪声 · 增益 (0–1)",
            nameof(SnowTuning.SkimResponseSeconds) => "掠雪声 · 淡入淡出时间常数 (s)",
            nameof(ChaseTuning.MapRestDivisor) => "小地图 · 常态缩小倍数 (1–4)",
            nameof(ChaseTuning.MapExpandPercent) => "小地图 · 展开起点 (%)",
            nameof(ChaseTuning.NodeSpacing) => "节点间距 (m)",
            nameof(ChaseTuning.MapReturnSeconds) => "小地图 · 收回时间 (秒)",
            nameof(ChaseTuning.CountdownPercent) => "小地图 · 倒数起点 (%)",
            nameof(ChaseTuning.DigitBounce) => "小地图和气泡 · 数字弹跳 (0–1.5)",
            nameof(ChaseTuning.BoostEnabled) => "救援 · 开启一次全速飞行",
            nameof(ChaseTuning.BoostSpeed) => "救援 · 目标合速度 (m/s)",
            nameof(ChaseTuning.BoostMinSeconds) => "救援 · 最短时间 (秒)",
            nameof(ChaseTuning.BoostMaxSeconds) => "救援 · 最长时间 (秒)",
            nameof(ChaseTuning.LiftSpeed) => "救援 · 滑行起飞竖直速度 (m/s)",
            nameof(ChaseTuning.BurstIntensity) => "救援 · 冲刺特效 (0–1.5)",
            nameof(ChaseTuning.SoftFlash) => "救援 · 柔和闪光",
            nameof(ChaseTuning.RushGain) => "救援 · 额外风声 (0–1)",
            nameof(ChaseTuning.AirSize) => "平飞 · 高空外观倍率 (1–2)",
            nameof(ChaseTuning.SwayAmount) => "平飞 · 左右摆幅 (0–2)",
            nameof(ChaseTuning.SwayHeight) => "平飞 · 上下起伏 (0–2)",
            nameof(ChaseTuning.SwayRate) => "平飞 · 频率倍率 (0.1–3)",
            _ => name
        };

        // Flow: 滑条和数值框只改草稿，试跑与发布走整表校验。异常输入留在原行供修正。
        internal static void DrawGlide(string[] lines)
        {
            EditorGUILayout.LabelField("平飞轻摆", EditorStyles.boldLabel);
            Slider(nameof(ChaseTuning.SwayAmount), 0, 2);
            Slider(nameof(ChaseTuning.SwayHeight), 0, 2);
            Slider(nameof(ChaseTuning.SwayRate), .1f, 3);
            EditorGUILayout.HelpBox("左右摆幅默认 0.4，设为 0 关闭附加轻摆。上下起伏是相对倍率，设为 0 只保留左右动作。频率只改节奏。", MessageType.None);
            Row(lines, nameof(ChaseTuning.AirSize), false, ChasePrefix);
            EditorGUILayout.HelpBox("高空外观倍率默认 1，保持模型原寸。调高后，企鹅在下降时会逐渐缩回原寸。", MessageType.None);

            void Slider(string key, float min, float max)
            {
                string start = ChasePrefix + key + ",";
                int at = Array.FindIndex(lines, line => line.StartsWith(start, StringComparison.Ordinal));
                if (at < 1 || !float.TryParse(lines[at].Substring(start.Length), NumberStyles.Float, Invariant, out float current)
                    || !(current >= min && current <= max))
                {
                    Row(lines, key, false, ChasePrefix);
                    return;
                }
                EditorGUI.BeginChangeCheck();
                float next = EditorGUILayout.Slider(new GUIContent(Label(key), start), current, min, max);
                if (EditorGUI.EndChangeCheck()) lines[at] = start + next.ToString("0.###", Invariant);
            }
        }

        // Write only on a deliberate edit. Invalid numbers remain editable until full-sheet validation.
        internal static void DrawRows(string[] lines)
        {
            EditorGUILayout.LabelField("节点旗", EditorStyles.boldLabel);
            Row(lines, nameof(ChaseTuning.NodeSpacing), false, ChasePrefix);
            EditorGUILayout.HelpBox("第一面旗立在一个间距处，之后等距。每 5 面同级旗合为 1 面高一级旗。间距独立于动物排布和伙伴位置。", MessageType.None);
            EditorGUILayout.HelpBox("左下显示前方 150 米的旗。右侧气泡的提示距离在资源目录的「镜头与撞击反馈」下修改，0 关闭气泡。气泡与小地图共用下方的数字弹跳。", MessageType.None);
            EditorGUILayout.HelpBox("在「地面旗与卷飞」调整场景旗的宽度、卷飞时长、前移和扬起高度。面板、地图和气泡的旗面尺寸不变。", MessageType.None);
            if (GUILayout.Button("定位地面旗、卷飞、气泡距离和旗面素材")) ProjectNavigation.LocateNodeHint();
            EditorGUILayout.LabelField("伙伴救援", EditorStyles.boldLabel);
            Row(lines, nameof(SnowTuning.TrackEnabled), true);
            Row(lines, nameof(SnowTuning.ApproachMetres));
            Row(lines, nameof(SnowTuning.TrackLength));
            Row(lines, nameof(SnowTuning.MarkerOpacity));
            Row(lines, nameof(SnowTuning.PassSeconds));
            // Flow: 试跑按钮和普通查找共用同一批草稿行，外观和运动可以分别试听、对照。
            // 放大跟随进度，不依赖飞行速度。小地图缩回并不结束冲刺。
            Row(lines, nameof(ChaseTuning.MapRestDivisor), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.MapExpandPercent), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.MapReturnSeconds), false, ChasePrefix);
            EditorGUILayout.HelpBox("缩小倍数填 3 时宽高各为完整地图的三分之一。越线时达到最大，随后按游戏时间收回。", MessageType.None);
            Row(lines, nameof(ChaseTuning.CountdownPercent), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.DigitBounce), false, ChasePrefix);
            EditorGUILayout.HelpBox("小地图按本次最远距离对比上局停点。关闭标记只隐藏地图和伙伴。地面节点、面板及冲刺规则不变。", MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("全速飞行", EditorStyles.boldLabel);
            Row(lines, nameof(ChaseTuning.BoostEnabled), true, ChasePrefix);
            Row(lines, nameof(ChaseTuning.BoostSpeed), false, ChasePrefix);
            // 一局一个结果，锁种复现。试玩时长从实际推进开始累计。
            Row(lines, nameof(ChaseTuning.BoostMinSeconds), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.BoostMaxSeconds), false, ChasePrefix);
            EditorGUILayout.HelpBox("每局在两端之间均匀抽一次。锁种可复现，填相同值可固定时长。动物接住时停表，放手后继续。", MessageType.None);
            Row(lines, nameof(ChaseTuning.LiftSpeed), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.BurstIntensity), false, ChasePrefix);
            Row(lines, nameof(ChaseTuning.SoftFlash), true, ChasePrefix);
            Row(lines, nameof(ChaseTuning.RushGain), false, ChasePrefix);
            EditorGUILayout.Space();
            DrawGlide(lines);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("空中掠过雪面", EditorStyles.boldLabel);
            Row(lines, nameof(SnowTuning.SkimEnabled), true);
            Row(lines, nameof(SnowTuning.SkimStartHeight));
            Row(lines, nameof(SnowTuning.SkimFullHeight));
            Row(lines, nameof(SnowTuning.SkimGain));
            Row(lines, nameof(SnowTuning.SkimResponseSeconds));
            EditorGUILayout.HelpBox("按旋转中心离地高度淡入。最强高度须低于起声高度。只在飞行时工作，滑行摩擦仍由 Audio / Ground 控制。", MessageType.None);
            if (GUILayout.Button("仅还原本页的节点、救援和掠雪声草稿"))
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
