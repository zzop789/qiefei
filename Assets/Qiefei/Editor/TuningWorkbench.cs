using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Qiefei
{
    // Flow: CSV or a filtered editor row -> validate complete candidate -> publish one numbered snapshot for the next round.
    public sealed class TuningWorkbench : EditorWindow
    {
        public const string Sheet = "Assets/Qiefei/Tuning/Balance.csv";
        public const string Asset = "Assets/Qiefei/Runtime/Content/Resources/RoundTuning.asset";
        string loaded, filter = "", message = "", preview = "";
        string[] lines = Array.Empty<string>();
        CameraPointTable cameraPoints;
        Vector2 scroll;
        [MenuItem("Qiefei/数值工作台")]
        public static void Open() => GetWindow<TuningWorkbench>("数值工作台");
        void OnEnable() => Reload();

        void Reload()
        {
            if (!File.Exists(Sheet)) return;
            loaded = File.ReadAllText(Sheet);
            lines = loaded.Replace("\r\n","\n").TrimEnd('\r','\n').Split('\n');
            cameraPoints = CameraPointTable.Bind(lines);
            message = preview = "";
        }

        public static void ValidatePublished()
        {
            var draft = TuningSheet.Parse(File.ReadAllText(Sheet));
            var target = AssetDatabase.LoadAssetAtPath<TuningCatalog>(Asset);
            if (!target || target.Revision != TuningSheet.Hash(draft) || target.Revision != TuningSheet.Hash(target.OpenRound()))
                throw new BuildFailedException("数值表与运行配置不同步。请在 Qiefei → 数值工作台校验并发布。");
        }

        // Batch import and editor use the same transaction. Generation from defaults happens only on an explicit first setup.
        public static void Import()
        {
            if (!File.Exists(Sheet)) throw new FileNotFoundException("缺少数值源表", Sheet);
            Publish(File.ReadAllText(Sheet), null);
        }

        public static void Publish(string source, string expected)
        {
            var profile = TuningSheet.Parse(source);
            string canonical = TuningSheet.Format(profile), hash = TuningSheet.Hash(profile);
            string previous = File.ReadAllText(Sheet);
            if (expected != null && previous != expected) throw new IOException("CSV 已由其他编辑器修改，请先重新载入。");
            var catalog = AssetDatabase.LoadAssetAtPath<TuningCatalog>(Asset);
            string old = catalog ? EditorJsonUtility.ToJson(catalog) : null;
            bool created = false, changed = expected != null && previous != canonical;
            try
            {
                if (!catalog) catalog = CreateInstance<TuningCatalog>();
                catalog.Publish(profile, hash);
                if (old == null) { AssetDatabase.CreateAsset(catalog, Asset); created = true; }
                else EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
                if (expected != null && File.ReadAllText(Sheet) != previous)
                    throw new IOException("发布过程中 CSV 被修改。请重新载入。");
                if (changed) ReplaceSource(canonical);
                AssetDatabase.ImportAsset(Sheet);
            }
            catch
            {
                if (changed && File.ReadAllText(Sheet) == canonical) ReplaceSource(previous);
                if (created) AssetDatabase.DeleteAsset(Asset);
                else if (old != null)
                {
                    EditorJsonUtility.FromJsonOverwrite(old, catalog);
                    EditorUtility.SetDirty(catalog);
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }
                throw;
            }
        }

        static void ReplaceSource(string text)
        {
            string temp = Sheet + "." + Guid.NewGuid().ToString("N") + "~";
            try { File.WriteAllText(temp, text, new UTF8Encoding(false)); File.Replace(temp, Sheet, null); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("数值表 · 下局生效", EditorStyles.boldLabel);
            filter = EditorGUILayout.TextField("筛选分组 / 物种 / 字段", filter);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("蓄力与击球")) { filter = "击球"; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button("镜头点位")) { filter = "Camera"; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button("动物间距")) { filter = "Course"; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button("全部")) filter = "";
            }
            if (filter == "Camera") EditorGUILayout.HelpBox(
                "速度与有符号加速度相加后，响应限制在 0–1。越大取景越远，减速时拉近。挥棒特写和低速放大比例在 QiefeiContent 的镜头设置中调整。", MessageType.Info);
            // Show actual sampling ranges from the production course rather than a second formula.
            if (filter == "Course")
            {
                EditorGUILayout.HelpBox("每个锚点按里程取随机间距。偏移比例为 0 时全程均匀抽取，为 0.9 时使用总区间的 10%，由近端过渡到远端。", MessageType.Info);
                if (GUILayout.Button("用草稿查看前段、中点和后段间距"))
                {
                    try
                    {
                        var course = TuningSheet.Parse(string.Join("\n", lines)).Course;
                        string Range(float km)
                        {
                            course.GapAt(km * 1000f, out var low, out var high);
                            return $"{km:0.##} 公里   {low:0.##}–{high:0.##} 米";
                        }
                        preview = string.Join("\n", Range(course.GapStartKm),
                            Range((course.GapStartKm + course.GapEndKm) * .5f), Range(course.GapEndKm));
                    }
                    catch (Exception e) { preview = e.Message; }
                }
                if (preview.Length > 0) EditorGUILayout.HelpBox(preview, MessageType.Info);
            }
            if (filter == "击球")
            {
                EditorGUILayout.HelpBox("从按下开始计时，松手只让企鹅下落。力度与棒头位置持续变化，接触时才确定初速和角度。两项偏移都设为 0 时可单独校准基础挥棒时机。改完后请试算三次松手。", MessageType.Info);
                if (GUILayout.Button("用草稿试算三次离棒"))
                {
                    try { preview = LaunchPreview.Describe(TuningSheet.Parse(string.Join("\n", lines))); }
                    catch (Exception e) { preview = e.Message; }
                }
                if (!string.IsNullOrEmpty(preview)) EditorGUILayout.HelpBox(preview, MessageType.Info);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重新载入 CSV")) Reload();
                if (GUILayout.Button("定位 CSV")) Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(Sheet);
                if (GUILayout.Button("预览差异")) Check(false);
                if (GUILayout.Button("保存并发布")) Check(true);
            }
            if (GUILayout.Button("用当前草稿批量试跑航程"))
            {
                try { RangeStudyWindow.ShowSnapshot(TuningSheet.Parse(string.Join("\n", lines)), "工作台草稿"); }
                catch (Exception e) { message = e.Message; }
            }
            if (message.Length > 0) EditorGUILayout.HelpBox(message, MessageType.Info);
            if (Application.isPlaying)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("同种子试跑草稿")) Audition(true);
                    if (GUILayout.Button("同种子试跑已发布值")) Audition(false);
                }
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();
            var points = filter == "Camera" ? cameraPoints : null;
            for (int i=1; i<lines.Length; i++)
            {
                if (points != null && points.Contains(i)) continue;
                int comma = lines[i].LastIndexOf(',');
                if (comma < 0) continue;
                string key = lines[i].Substring(0, comma), value = lines[i].Substring(comma+1);
                string label = Describe(key);
                if ((key + " " + label).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.SelectableLabel(label, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                    lines[i] = key + "," + EditorGUILayout.TextField(value, GUILayout.Width(85));
                }
            }
            points?.Draw(lines);
            if (EditorGUI.EndChangeCheck()) preview = "";
            EditorGUILayout.EndScrollView();
        }

        static string Describe(string key)
        {
            string[] parts = key.Split(',');
            if (parts.Length != 4) return key;
            if (parts[1] == "Camera" && parts[2] != "Default")
            {
                bool accel = parts[2].StartsWith("Acceleration", StringComparison.Ordinal);
                string num = parts[2].Substring(parts[2].Length - 2);
                string units = accel ? "加速度 (m/s²)" : "速度 (m/s)";
                return (accel ? "变速 " : "速度 ") + num + "  /  " +
                    (parts[3] == "Input" ? units : accel ? "响应 (−1 ~ 1)" : "响应 (0 ~ 1)");
            }
            string name = parts[2] switch { "Elephant"=>"大象", "Runner"=>"奔跑野人", "Giraffe"=>"长颈鹿",
                "Penguin"=>"接力企鹅", "Default"=>parts[1], _=>parts[2] };
            string field = parts[3] switch { "Weight"=>"权重", "HoldSeconds"=>"接持时间 (s)", "Radius"=>"接取半径 (m)",
                "ChargeRiseSeconds"=>"击球 · 按下至首次满力 (s)", "ChargeReturnSeconds"=>"击球 · 回弹时间 (s)",
                "DropToSwingSeconds"=>"击球 · 挥棒基准延迟 (s)", "RiseAdvanceSeconds"=>"击球 · 上行最大提前 (s)",
                "ReboundDelaySeconds"=>"击球 · 回弹最大推迟 (s)",
                "SwingSeconds"=>"击球 · 挥棒时长 (s)", "MaximumLaunchSpeed"=>"击球 · 最高初速 (m/s)",
                "MinimumLaunchSpeed"=>"击球 · 最低初速 (m/s)", "ControlLock"=>"击球 · 失控时间 (s)",
                "FirstMin"=>"首只最近 (m)", "FirstMax"=>"首只最远 (m)", "GapMin"=>"最小间距 (m)", "GapMax"=>"最大间距 (m)",
                "GapBias"=>"间距偏移比例 (0–0.95)", "GapStartKm"=>"过渡开始 (km)", "GapEndKm"=>"过渡结束 (km)",
                "AccelerationSeconds"=>"加速度滤波 (s)", "ExpandSeconds"=>"开阔视野半程 (s)", "ContractSeconds"=>"收窄视野半程 (s)",
                "LaunchDegrees"=>"释放角 (°)", "LaunchSpeed"=>"释放速度 (m/s)", "Gain"=>"增益 (0–1)", _=>parts[3] };
            return name + "  /  " + field;
        }

        void Audition(bool useDraft)
        {
            try
            {
                var game = FindFirstObjectByType<DemoGame>();
                if (!game || !game.HasFrame) throw new InvalidOperationException("请先运行 Flight 场景。");
                var candidate = useDraft ? TuningSheet.Parse(string.Join("\n", lines)) : null;
                game.Audition(candidate, useDraft ? TuningSheet.Hash(candidate) : null);
                message = "练习种子 " + game.Seed + " · 配置 " + game.Revision.Substring(0,12);
            }
            catch (Exception e) { message = e.Message; }
        }

        void Check(bool save)
        {
            try
            {
                string candidate = string.Join("\n", lines) + "\n";
                var draft = TuningSheet.Parse(candidate);
                if (save)
                {
                    Publish(candidate, loaded);
                    Reload(); message = "已发布，下局读取 " + TuningSheet.Hash(draft).Substring(0, 12); return;
                }
                var target = AssetDatabase.LoadAssetAtPath<TuningCatalog>(Asset);
                var current = TuningSheet.Cells(target ? target.OpenRound() : new RoundTuning()).ToDictionary(c=>c.Key,c=>c.Read());
                var differences = TuningSheet.Cells(draft).Where(c => c.Read() != current[c.Key])
                    .Select(c => c.Key + "   " + current[c.Key] + " → " + c.Read()).ToArray();
                message = differences.Length == 0 ? "校验通过，数值相同。" : string.Join("\n", differences);
            }
            catch (Exception e) { message = e.Message; }
        }
    }

    // Run the same check for Build Profiles and CI as the project's own build menu.
    internal sealed class TuningBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => TuningWorkbench.ValidatePublished();
    }
}
