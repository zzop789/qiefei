using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Qiefei
{
    // Schema is the public scalar fields of the rule settings. Linking rows must succeed before any asset is published.
    public static class TuningSheet
    {
        public const string Header = "schema,group,id,field,value";
        static readonly string[] Layers = { "Air", "Steady", "Roll", "Acceleration", "Braking", "Ground", "Actions" };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public sealed class Cell
        {
            public string Key;
            public Func<float> Read;
            public Action<float> Write;
        }

        static IEnumerable<Cell> Fields(string prefix, object source)
        {
            foreach (var field in source.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal))
                if (field.FieldType == typeof(float))
                    yield return new Cell { Key = prefix + "," + field.Name, Read = () => (float)field.GetValue(source),
                        Write = v => field.SetValue(source, v) };
        }

        public static IEnumerable<Cell> Cells(RoundTuning profile)
        {
            foreach (var row in Fields("Flight,Default", profile.Flight)) yield return row;
            foreach (var row in Fields("Course,Default", profile.Course)) yield return row;
            for (int i = 0; i < profile.Animals.Length; i++)
            {
                var kind = (AnimalKind)(i + 1);
                foreach (var row in Fields("Animal," + kind, profile.Animals[i]))
                    if (kind != AnimalKind.Penguin || !row.Key.Contains(",Launch")) yield return row;
            }
            for (int i = 0; i < Layers.Length; i++)
            {
                int slot = i;
                yield return new Cell { Key = "Audio," + Layers[i] + ",Gain", Read = () => profile.Gains[slot],
                    Write = v => profile.Gains[slot] = v };
            }
        }

        public static string Format(RoundTuning profile)
        {
            return Header + "\n" + string.Join("\n", Cells(profile).Select(c => "1," + c.Key + "," + c.Read().ToString("R", Inv))) + "\n";
        }

        // Numeric schema has no free-text columns. Accept Excel's quoted identifiers/numbers and UTF-8 BOM.
        public static RoundTuning Parse(string source)
        {
            var profile = new RoundTuning();
            var cells = Cells(profile).ToDictionary(c => c.Key, StringComparer.Ordinal);
            var locations = new Dictionary<string, int>();
            string[] lines = source.TrimStart('\uFEFF').Replace("\r\n", "\n").TrimEnd('\n','\r').Split('\n');
            string[] Columns(string s) => s.Split(',').Select(x => x.Trim().Trim('"')).ToArray();
            if (string.Join(",", Columns(lines[0])) != Header) throw new FormatException("第 1 行：需要列 " + Header);
            for (int i = 1; i < lines.Length; i++)
            {
                var col = Columns(lines[i]);
                if (col.Length != 5 || col[0] != "1") throw new FormatException($"第 {i+1} 行：需要 schema=1 和五列。");
                string key = string.Join(",", col, 1, 3);
                if (!cells.TryGetValue(key, out var cell) || locations.ContainsKey(key))
                    throw new FormatException($"第 {i+1} 行 group/id/field：未知或重复的 {key}");
                if (!float.TryParse(col[4], NumberStyles.Float, Inv, out float v) || float.IsNaN(v) || float.IsInfinity(v))
                    throw new FormatException($"第 {i+1} 行 {key} 的 value 需要有限数字。");
                locations.Add(key, i + 1);
                cell.Write(v);
                bool signed = col[3] == "ViewBottom" || col[3].StartsWith("Pivot") || col[3] == "LaunchDegrees";
                if (v > 1000 || v < (signed ? -1000 : 0)) throw new FormatException($"第 {i+1} 行 {key} 的 value 超出范围。");
            }
            foreach (string key in cells.Keys)
                if (!locations.ContainsKey(key)) throw new FormatException("缺少必填行 " + key);
            void Check(bool ok, string key, string message)
            {
                if (!ok) throw new FormatException($"第 {locations[key]} 行 {key} 的 value：{message}");
            }
            var f = profile.Flight;
            void Flight(bool ok, string key, string message) => Check(ok, "Flight,Default," + key, message);
            Flight(f.ViewHeight >= 3, "ViewHeight", "取景高度至少 3 米。");
            Flight(f.Gravity > 0, "Gravity", "重力必须大于零。");
            Flight(f.MaximumLaunchSpeed >= f.MinimumLaunchSpeed && f.MinimumLaunchSpeed > 0, "MaximumLaunchSpeed", "最高速度须大于等于最低速度，两者均须大于零。");
            Flight(f.ReferenceAirspeed > 0, "ReferenceAirspeed", "参考空速须大于零。");
            Flight(f.MaxAngularSpeed > 0, "MaxAngularSpeed", "角速上限须大于零。");
            foreach (string name in new[] { "AlignmentSpeedPower", "DampingSpeedPower", "DragAreaPower" })
            {
                string key = "Flight,Default," + name;
                float exponent = cells[key].Read();
                Check(exponent >= 0.1f && exponent <= 4, key, "响应指数须在 0.1–4。");
            }
            Flight(f.SideDrag >= f.NoseDrag, "SideDrag", "侧向阻力须大于等于正向阻力。");
            Flight(f.StreamlineSpeed >= f.MaintainGlideSpeed && f.MaintainGlideSpeed > 0, "StreamlineSpeed", "进入速度须大于等于维持速度，且两者须为正。");
            Flight(f.EnterGlideDegrees <= f.ExitGlideDegrees && f.ExitGlideDegrees <= 90, "ExitGlideDegrees", "退出角在进入角与 90° 之间。");
            var c = profile.Course;
            Check(c.FirstMin >= 3 && c.FirstMin <= c.FirstMax, "Course,Default,FirstMin", "首只距离至少 3 米，下限须不大于上限。");
            Check(c.GapMin <= c.GapMax, "Course,Default,GapMax", "上限须不小于下限。");
            float reach = 0;
            for (int i = 0; i < profile.Animals.Length; i++)
            {
                var kind = (AnimalKind)(i+1);
                var a = profile.Animals[i];
                string key = "Animal," + kind + ",";
                Check(a.HoldSeconds >= 0.05f && a.HoldSeconds <= 10, key+"HoldSeconds", "接持时间须在 0.05–10 秒。");
                Check(a.Radius > 0 && a.Radius <= 5, key+"Radius", "接取半径须大于零且不超过 5 米。");
                if (a.Weight > 0) reach = Math.Max(reach, a.Radius + (kind == AnimalKind.Runner ? 3.1f : 0f));
                if (kind != AnimalKind.Penguin)
                {
                    Check(a.LaunchDegrees >= -90 && a.LaunchDegrees <= 90, key+"LaunchDegrees", "释放角须在 ±90° 内。");
                    Check(a.LaunchSpeed > 0 && a.LaunchSpeed <= 80, key+"LaunchSpeed", "释放速度须在 (0,80] 米/秒。");
                }
            }
            Check(reach > 0, "Animal,Elephant,Weight", "至少一个物种权重须大于零。");
            Check(c.GapMin >= Math.Max(4f, 2f*reach + 1f), "Course,Default,GapMin", "区间需容纳启用动物的两侧接取区和巡跑范围。");
            for (int i=0; i<Layers.Length; i++) Check(profile.Gains[i] <= 1, "Audio,"+Layers[i]+",Gain", "增益为 0–1。");
            return profile;
        }

        public static string Hash(RoundTuning profile)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Format(profile)))).Replace("-", "").ToLowerInvariant();
        }
    }
}

