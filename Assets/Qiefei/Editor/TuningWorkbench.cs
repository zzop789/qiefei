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
        string loaded, filter = "", message = "";
        string[] lines = Array.Empty<string>();
        Vector2 scroll;
        [MenuItem("Qiefei/数值工作台")]
        public static void Open() => GetWindow<TuningWorkbench>("数值工作台");
        void OnEnable() => Reload();

        void Reload()
        {
            if (!File.Exists(Sheet)) return;
            loaded = File.ReadAllText(Sheet);
            lines = loaded.Replace("\r\n","\n").TrimEnd('\r','\n').Split('\n');
            message = "";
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
                if (GUILayout.Button("重新载入 CSV")) Reload();
                if (GUILayout.Button("定位 CSV")) Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(Sheet);
                if (GUILayout.Button("预览差异")) Check(false);
                if (GUILayout.Button("保存并发布")) Check(true);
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
            for (int i=1; i<lines.Length; i++)
            {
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
            EditorGUILayout.EndScrollView();
        }

        static string Describe(string key)
        {
            string[] parts = key.Split(',');
            if (parts.Length != 4) return key;
            string name = parts[2] switch { "Elephant"=>"大象", "Runner"=>"奔跑野人", "Giraffe"=>"长颈鹿",
                "Penguin"=>"接力企鹅", "Default"=>parts[1], _=>parts[2] };
            string field = parts[3] switch { "Weight"=>"权重", "HoldSeconds"=>"接持时间 (s)", "Radius"=>"接取半径 (m)",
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

