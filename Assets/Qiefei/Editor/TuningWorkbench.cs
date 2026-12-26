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
        // The audition landmark lives only in the window. The published table contains presentation settings.
        readonly SnowWorkbench snow = new SnowWorkbench();
        Vector2 scroll;
        int previewSeed = 13;
        int stuntSeed = 51;
        static readonly string[] Directions = { "前翻 A", "后翻 D" };
        int stuntDirection = 1;
        float airWait = .20f, slideWait = .44f;
        [MenuItem("Qiefei/数值工作台")]
        public static void Open() => GetWindow<TuningWorkbench>("数值工作台");
        void OnEnable() => Reload();

        void Reload()
        {
            if (!File.Exists(Sheet)) return;
            loaded = File.ReadAllText(Sheet);
            lines = SnowWorkbench.Extend(loaded.Replace("\r\n","\n").TrimEnd('\r','\n').Split('\n'));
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
            EditorGUI.BeginChangeCheck();
            filter = EditorGUILayout.TextField("筛选分组 / 物种 / 字段", filter);
            if (EditorGUI.EndChangeCheck()) preview = "";
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("蓄力与击球")) { filter = "击球"; preview = ""; scroll = Vector2.zero; }
                // Filter the draft rows without changing the active round.
                if (GUILayout.Button("特技")) { filter = "特技"; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button("镜头点位")) { filter = "Camera"; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button("动物间距")) { filter = "Course"; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button("全部")) { filter = preview = ""; scroll = Vector2.zero; }
            }
            // 同一份草稿的两个入口。平飞动作可单独试跑，无须设置模拟伙伴位置。
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(SnowWorkbench.GlideTitle)) { filter = SnowWorkbench.GlideTitle; preview = ""; scroll = Vector2.zero; }
                if (GUILayout.Button(SnowWorkbench.Title)) { filter = SnowWorkbench.Title; preview = ""; scroll = Vector2.zero; }
            }
            bool snowPanel = filter == SnowWorkbench.Title;
            bool glidePanel = filter == SnowWorkbench.GlideTitle;
            if (snowPanel) snow.DrawTrial();
            if (filter == "Camera") EditorGUILayout.HelpBox(
                "速度与有符号加速度相加后，响应限制在 0–1。越大取景越远，减速时拉近。挥棒特写和低速放大比例在 QiefeiContent 的镜头设置中调整。", MessageType.Info);
            if (filter == "特技")
            {
                EditorGUILayout.HelpBox("翻一圈存 100 分，最多存一次。扑翼增加向上速度，肚皮跳从滑行起跳。用过后需接力才能再攒。下方种子、方向和等候时间仅供试算。", MessageType.Info);
                EditorGUI.BeginChangeCheck();
                using (new EditorGUILayout.HorizontalScope())
                {
                    stuntSeed = EditorGUILayout.IntField("试算种子", stuntSeed);
                    stuntDirection = GUILayout.Toolbar(stuntDirection, Directions, GUILayout.Width(150));
                }
                airWait = EditorGUILayout.Slider("可扑翼后等候（秒）", airWait, 0, 2);
                slideWait = EditorGUILayout.Slider("可起跳后等候（秒）", slideWait, 0, 3);
                if (EditorGUI.EndChangeCheck()) preview = "";
                if (GUILayout.Button("用草稿对比同一棒的五条路线"))
                {
                    try { preview = StuntStudy.Describe(TuningSheet.Parse(string.Join("\n", lines)),
                        stuntSeed, stuntDirection == 0 ? -1 : 1, airWait, slideWait); }
                    catch (Exception e) { preview = e.Message; }
                }
                if (preview.Length > 0) EditorGUILayout.HelpBox(preview, MessageType.Info);
            }
            if (filter == "Course")
            {
                EditorGUILayout.HelpBox("首只距离从起点算。此后每次都在相同的最小、最大间距之间均匀抽取。两值相等时固定间距。权重按比例生效，设为 0 可停用该种动物。", MessageType.Info);
                EditorGUI.BeginChangeCheck();
                previewSeed = EditorGUILayout.IntField("预览种子", previewSeed);
                if (EditorGUI.EndChangeCheck()) preview = "";
                if (GUILayout.Button("用草稿预览前 6 个动物的生成位置"))
                {
                    try { preview = DescribeCourse(TuningSheet.Parse(string.Join("\n", lines)), previewSeed); }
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
            // 始终使用与搜索表格相同的 CSV 行，切换面板不丢失草稿。
            if (snowPanel) SnowWorkbench.DrawRows(lines);
            if (glidePanel) SnowWorkbench.DrawGlide(lines);
            for (int i=1; !snowPanel && !glidePanel && i<lines.Length; i++)
            {
                if (points != null && points.Contains(i)) continue;
                int comma = lines[i].LastIndexOf(',');
                if (comma < 0) continue;
                string key = lines[i].Substring(0, comma), value = lines[i].Substring(comma+1);
                string label = Describe(key);
                // Keep the four species weights next to spacing without changing how rows are saved.
                bool showWeight = filter == "Course" && key.StartsWith("1,Animal,", StringComparison.Ordinal)
                    && key.EndsWith(",Weight", StringComparison.Ordinal);
                if (!showWeight && (key + " " + label).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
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

        // Flow: a private copy of the generator previews spawn anchors without advancing the live round.
        internal static string DescribeCourse(RoundTuning draft, int seed)
        {
            var course = new ArcticCourse(seed, draft);
            var output = new StringBuilder();
            float previous = 0;
            for (int i = 0; i < 6; i++)
            {
                var actor = course.SpawnAt(i);
                string distance = i == 0 ? "距起点" : "间距";
                output.AppendLine($"{i+1}   {ActorLabel(actor.Kind.ToString())}   {actor.X:0.##} m   ·   {distance} {actor.X - previous:0.##} m");
                previous = actor.X;
            }
            return output.Append("显示初始位置，奔跑和叠滑会改变实际接取点。").ToString();
        }

        internal static string ActorLabel(string id) => id switch {
            "Elephant"=>"大象", "Runner"=>"奔跑野人", "Giraffe"=>"长颈鹿", "Penguin"=>"接力企鹅", _=>id };

        static string Describe(string key)
        {
            string[] parts = key.Split(',');
            if (parts.Length != 4) return key;
            // 小地图与越线参数在全局过滤时仍显示工作台的中文名和单位。
            if (parts[1] == "Snow" || parts[1] == "Chase") return SnowWorkbench.Label(parts[3]);
            if (parts[1] == "Camera" && parts[2] != "Default")
            {
                bool accel = parts[2].StartsWith("Acceleration", StringComparison.Ordinal);
                string num = parts[2].Substring(parts[2].Length - 2);
                string units = accel ? "加速度 (m/s²)" : "速度 (m/s)";
                return (accel ? "变速 " : "速度 ") + num + "  /  " +
                    (parts[3] == "Input" ? units : accel ? "响应 (−1 ~ 1)" : "响应 (0 ~ 1)");
            }
            string name = parts[2] == "Default" ? parts[1] : ActorLabel(parts[2]);
            string field = parts[3] switch { "Weight"=>"权重", "HoldSeconds"=>"接持时间 (s)", "Radius"=>"接取半径 (m)",
                "ChargeRiseSeconds"=>"击球 · 按下至首次满力 (s)", "ChargeReturnSeconds"=>"击球 · 回弹时间 (s)",
                "DropToSwingSeconds"=>"击球 · 挥棒基准延迟 (s)", "RiseAdvanceSeconds"=>"击球 · 上行最大提前 (s)",
                "ReboundDelaySeconds"=>"击球 · 回弹最大推迟 (s)",
                "SwingSeconds"=>"击球 · 挥棒时长 (s)", "MaximumLaunchSpeed"=>"击球 · 最高初速 (m/s)",
                "MinimumLaunchSpeed"=>"击球 · 最低初速 (m/s)", "ControlLock"=>"击球 · 失控时间 (s)",
                "FlapDeltaSpeed"=>"特技 · 扑翼向上增速 (m/s)", "BellyHopSpeed"=>"特技 · 肚皮跳初速 (m/s)",
                "FirstMin"=>"首只最近 (m)", "FirstMax"=>"首只最远 (m)", "GapMin"=>"最小间距 (m)", "GapMax"=>"最大间距 (m)",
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
                // Both A/B buttons use the same optional landmark and actual course.
                float mark = filter == SnowWorkbench.Title ? snow.TrialMetres : 0;
                game.Audition(candidate, useDraft ? TuningSheet.Hash(candidate) : null, mark);
                message = "练习种子 " + game.Seed + " · 配置 " + game.Revision.Substring(0,12);
                if (mark > 0) message += $" · 模拟上局 {mark:0.#} 米";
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
