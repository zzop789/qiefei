using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Flow: immutable draft from TuningWorkbench or published snapshot -> responsive preview.
    // Only a deliberate CSV export writes to disk. The preview can run without entering Play.
    public sealed class RangeStudyWindow : EditorWindow
    {
        static readonly string[] Choices = { "接力后交替短按 D / A", "全程松手", "首飞轻点 D 四步", "解锁后持续按 D" };
        static readonly int[] Counts = { 100, 500, 1000 };
        static readonly string[] CountNames = { "100 局", "500 局", "1,000 局" };
        int first = 10001, size, selected;
        bool broad;
        string origin, error;
        RangeStudy batch;
        RoundTuning snapshot;
        Vector2 scroll;

        [MenuItem("Qiefei/航程试跑")]
        public static void Open() => ShowSnapshot(TuningCatalog.Load().OpenRound(), "已发布值");

        internal static void ShowSnapshot(RoundTuning tuning, string label)
        {
            var view = GetWindow<RangeStudyWindow>("航程试跑");
            view.minSize = new Vector2(366f, 370f);
            view.ResetStudy(tuning, label);
        }

        void ResetStudy(RoundTuning tuning, string label)
        {
            snapshot = tuning;
            origin = label;
            batch = null;
            error = "";
            Repaint();
        }

        void Update()
        {
            if (batch == null || batch.Complete) return;
            try
            {
                // Yield back to the editor between attempts. No Unity objects cross a worker thread.
                double until = EditorApplication.timeSinceStartup + .008;
                do { batch.Next(); }
                while (!batch.Complete && EditorApplication.timeSinceStartup < until);
            }
            catch (Exception e) { error = e.Message; batch = null; }
            Repaint();
        }

        void OnGUI()
        {
            if (snapshot == null) ResetStudy(TuningCatalog.Load().OpenRound(), "已发布值");
            bool active = batch != null && !batch.Complete;
            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            EditorGUILayout.LabelField($"航程试跑  ·  {origin}", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("只读快照。使用实际规则与随机赛道，无画面、无存档。结果是脚本输入样本。修改草稿后请从数值工作台重新送入。", MessageType.Info);
            using (new EditorGUI.DisabledScope(active))
            {
                EditorGUI.BeginChangeCheck();
                first = EditorGUILayout.IntField("首个种子", first);
                size = EditorGUILayout.Popup("连续样本", size, CountNames);
                selected = EditorGUILayout.Popup("调姿操作", selected, Choices);
                broad = EditorGUILayout.Toggle("扩大松手范围", broad);
                if (EditorGUI.EndChangeCheck()) batch = null;
                EditorGUILayout.LabelField(broad ? "建议松手时刻前 9 步至后 8 步，计入挥空" : "建议松手时刻前 5 步至后 4 步，计入挥空");
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("开始试跑"))
                    {
                        error = "";
                        try { batch = new RangeStudy(snapshot, Time.fixedDeltaTime, first, Counts[size],
                            (RangeStudy.Steering)selected, broad); }
                        catch (Exception e) { error = e.Message; }
                    }
                    if (GUILayout.Button("改用已发布值")) ResetStudy(TuningCatalog.Load().OpenRound(), "已发布值");
                }
            }
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (batch == null) return;
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(false, 20f), (float)batch.Count / batch.Total,
                $"{batch.Count} / {batch.Total}    ·    {batch.Revision.Substring(0, 12)}");
            if (!batch.Complete)
            {
                if (GUILayout.Button("取消试跑")) batch = null;
                return;
            }
            if (batch.Valid)
            {
                EditorGUILayout.LabelField("距离中位数", $"{batch.MedianDistance:N1} 米", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("时长中位数", $"{batch.MedianSeconds:F2} 秒", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("用时 120–180 秒", $"{batch.InBand} 局   ·   {(float)batch.InBand / batch.Count:P1}");
            }
            else EditorGUILayout.HelpBox($"有 {batch.Timeouts} 局超过 900 秒，已停算该批中位数。游戏中没有这个时间限制。", MessageType.Warning);
            EditorGUILayout.LabelField("挥空计零", $"{batch.Misses} 局   ·   {(float)batch.Misses / batch.Count:P1}");
            if (GUILayout.Button("导出逐局 CSV"))
            {
                string path = EditorUtility.SaveFilePanel("导出逐局 CSV", "", "Qiefei-" + first, "csv");
                if (string.IsNullOrEmpty(path)) return;
                try { File.WriteAllText(path, batch.Csv(), new UTF8Encoding(false)); }
                catch (Exception e) { error = e.Message; }
            }
        }

        // Batch entry for a reproducible, non-interactive report from the actual published catalog.
        public static void RunPublished()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-qiefei-study");
            if (flag < 0 || flag + 1 >= args.Length) throw new ArgumentException("缺少 -qiefei-study 输出目录");
            TuningWorkbench.ValidatePublished();
            var published = TuningCatalog.Load().OpenRound();
            string folder = Path.GetFullPath(args[flag + 1]);
            Directory.CreateDirectory(folder);
            foreach (bool broad in new[] { false, true })
            {
                var study = new RangeStudy(published, Time.fixedDeltaTime, 10001, 1000, RangeStudy.Steering.Alternate, broad);
                while (!study.Complete) study.Next();
                string filename = broad ? "wide.csv" : "standard.csv";
                File.WriteAllText(Path.Combine(folder, filename), study.Csv(), new UTF8Encoding(false));
                if (!study.Valid) throw new InvalidOperationException($"试跑未全部结算，超时 {study.Timeouts} 局。");
                Debug.Log($"QIEFEI_RANGE {filename} {study.Count} median {study.MedianDistance:F2} m / {study.MedianSeconds:F2} s, in band {study.InBand}, missed {study.Misses}");
            }
        }
    }
}
