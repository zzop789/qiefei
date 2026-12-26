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
            // A pair of numeric rows per knot keeps both coordinates editable in the spreadsheet.
            foreach (var row in Fields("Camera,Default", profile.Camera)) yield return row;
            foreach (var row in Points("Speed", profile.Camera.Speed)) yield return row;
            foreach (var row in Points("Acceleration", profile.Camera.Acceleration)) yield return row;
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
            // Append this group so the designer's existing CSV rows keep their order and values.
            foreach (var row in Fields("Snow,Default", profile.Snow)) yield return row;
            // 雪痕追逐整组向后兼容，和已有雪痕、音频及动物行各自独立。
            foreach (var row in Fields("Chase,Default", profile.Chase)) yield return row;
        }

        static IEnumerable<Cell> Points(string name, ZoomPoint[] points)
        {
            for (int i = 0; i < points.Length; i++)
                foreach (var row in Fields($"Camera,{name}{i + 1:00}", points[i])) yield return row;
        }

        public static string Format(RoundTuning profile)
        {
            return Header + "\n" + string.Join("\n", Cells(profile).Select(c => "1," + c.Key + "," + c.Read().ToString("R", Inv))) + "\n";
        }

        // Numeric schema has no free-text columns. Accept Excel's quoted identifiers/numbers and UTF-8 BOM.
        internal static string[] Columns(string s) => s.Split(',').Select(x => x.Trim().Trim('"')).ToArray();

        public static RoundTuning Parse(string source)
        {
            var profile = new RoundTuning();
            var cells = Cells(profile).ToDictionary(c => c.Key, StringComparer.Ordinal);
            var locations = new Dictionary<string, int>();
            string[] lines = source.TrimStart('\uFEFF').Replace("\r\n", "\n").TrimEnd('\n','\r').Split('\n');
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
                bool signed = col[3] == "ViewBottom" || col[3].StartsWith("Pivot") || col[3] == "LaunchDegrees" ||
                    (col[1] == "Camera" && col[2].StartsWith("Acceleration", StringComparison.Ordinal));
                if (v > 1000 || v < (signed ? -1000 : 0)) throw new FormatException($"第 {i+1} 行 {key} 的 value 超出范围。");
            }
            // An old complete sheet may omit the entire extension. A partial group is always an error.
            bool legacy = !locations.Keys.Any(key => key.StartsWith("Snow,", StringComparison.Ordinal));
            bool preChase = !locations.Keys.Any(key => key.StartsWith("Chase,", StringComparison.Ordinal));
            foreach (string key in cells.Keys)
                if (!locations.ContainsKey(key) && !(legacy && key.StartsWith("Snow,", StringComparison.Ordinal)) &&
                    !(preChase && key.StartsWith("Chase,", StringComparison.Ordinal)))
                    throw new FormatException("缺少必填行 " + key);
            void Check(bool ok, string key, string message)
            {
                if (!ok) throw new FormatException($"第 {locations[key]} 行 {key} 的 value：{message}");
            }
            var f = profile.Flight;
            void Flight(bool ok, string key, string message) => Check(ok, "Flight,Default," + key, message);
            Flight(f.ViewHeight >= 3, "ViewHeight", "取景高度至少 3 米。");
            Flight(f.Gravity > 0, "Gravity", "重力必须大于零。");
            // These are vertical impulses. Keep a zero-cost no-op or extreme impulse out of the live bank.
            Flight(f.FlapDeltaSpeed > 0 && f.FlapDeltaSpeed <= 40, "FlapDeltaSpeed", "扑翼的竖直增速须在 (0,40] 米/秒。");
            Flight(f.BellyHopSpeed > 0 && f.BellyHopSpeed <= 40, "BellyHopSpeed", "肚皮跳初速须在 (0,40] 米/秒。");
            Flight(f.ChargeRiseSeconds >= .05f && f.ChargeRiseSeconds <= 30, "ChargeRiseSeconds", "蓄满时间应在 0.05–30 秒。");
            Flight(f.ChargeReturnSeconds >= .05f && f.ChargeReturnSeconds <= 30, "ChargeReturnSeconds", "回弹时间应在 0.05–30 秒。");
            Flight(f.DropToSwingSeconds <= 10, "DropToSwingSeconds", "下落至挥棒的基准延迟不能超过 10 秒。");
            Flight(f.RiseAdvanceSeconds <= LaunchTiming.MaxOffset(f.ChargeRiseSeconds), "RiseAdvanceSeconds",
                $"上行提前量不能超过蓄满时间的 0.95 / π（当前上限 {LaunchTiming.MaxOffset(f.ChargeRiseSeconds):G5} 秒），以免球棒倒转。");
            Flight(f.ReboundDelaySeconds <= LaunchTiming.MaxOffset(f.ChargeReturnSeconds), "ReboundDelaySeconds",
                $"回弹推迟量不能超过回弹时间的 0.95 / π（当前上限 {LaunchTiming.MaxOffset(f.ChargeReturnSeconds):G5} 秒），以免球棒倒转。");
            Flight(f.SwingSeconds >= .05f && f.SwingSeconds <= 5, "SwingSeconds", "挥棒时长应在 0.05–5 秒。");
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
            ValidateCamera(profile.Camera, Check);
            if (!legacy) ValidateSnow(profile.Snow, Check);
            if (!preChase) ValidateChase(profile.Chase, Check);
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
                    Check(a.LaunchSpeed > 0 && a.LaunchSpeed <= 180, key+"LaunchSpeed", "释放速度须在 (0,180] 米/秒。");
                }
            }
            Check(reach > 0, "Animal,Elephant,Weight", "至少一个物种权重须大于零。");
            Check(c.GapMin >= Math.Max(4f, 2f*reach + 1f), "Course,Default,GapMin", "区间需容纳启用动物的两侧接取区和巡跑范围。");
            for (int i=0; i<Layers.Length; i++) Check(profile.Gains[i] <= 1, "Audio,"+Layers[i]+",Gain", "增益为 0–1。");
            return profile;
        }

        // Distinguish a muted layer from a degenerate fade. Both toggle values must round-trip exactly.
        // 正在玩的局不会读到未发布的半组参数。错误定位到实际 CSV 行。
        static void ValidateChase(ChaseTuning c, Action<bool, string, string> check)
        {
            void Field(bool ok, string key, string error) => check(ok, "Chase,Default," + key, error);
            Field(c.BoostEnabled == 0 || c.BoostEnabled == 1, nameof(c.BoostEnabled), "冲刺开关只能是 0 或 1。");
            Field(c.SoftFlash == 0 || c.SoftFlash == 1, nameof(c.SoftFlash), "柔和闪光只能是 0 或 1。");
            Field(c.CountdownPercent >= 1 && c.CountdownPercent < 100, nameof(c.CountdownPercent), "起始百分比须在 [1,100)。");
            Field(c.DigitBounce <= 1.5f, nameof(c.DigitBounce), "数字弹跳为 0–1.5。");
            Field(c.BurstIntensity <= 1.5f, nameof(c.BurstIntensity), "冲刺特效为 0–1.5。");
            Field(c.BoostSpeed >= 1 && c.BoostSpeed <= 250, nameof(c.BoostSpeed), "目标速度为 1–250 米/秒。");
            Field(c.LiftSpeed > 0 && c.LiftSpeed <= Math.Min(40, c.BoostSpeed), nameof(c.LiftSpeed), "离地速度须大于 0，不超过目标速度和 40 米/秒。");
            Field(c.BoostSeconds >= .05f && c.BoostSeconds <= 5, nameof(c.BoostSeconds), "全速时长为 0.05–5 秒。");
            Field(c.RushGain <= 1, nameof(c.RushGain), "附加冲刺风声增益为 0–1。");
            Field(c.AirSize >= 1 && c.AirSize <= 2, nameof(c.AirSize), "高空外观倍率为 1–2。");
            Field(c.SwayAmount <= 2, nameof(c.SwayAmount), "平飞摆幅为 0–2。");
            Field(c.SwayRate >= .1f && c.SwayRate <= 3, nameof(c.SwayRate), "摆动频率倍率为 0.1–3。");
        }

        static void ValidateSnow(SnowTuning s, Action<bool, string, string> check)
        {
            void Field(bool ok, string key, string error) => check(ok, "Snow,Default," + key, error);
            Field(s.TrackEnabled == 0 || s.TrackEnabled == 1, nameof(s.TrackEnabled), "雪痕开关只能是 0 或 1。");
            Field(s.SkimEnabled == 0 || s.SkimEnabled == 1, nameof(s.SkimEnabled), "掠雪声开关只能是 0 或 1。");
            Field(s.ApproachMetres >= 1 && s.ApproachMetres <= 1000, nameof(s.ApproachMetres), "临近距离为 1–1000 米。");
            Field(s.TrackLength >= 1 && s.TrackLength <= 12, nameof(s.TrackLength), "雪痕长度为 1–12 米。");
            Field(s.MarkerOpacity <= 1, nameof(s.MarkerOpacity), "地面标记不透明度为 0–1。");
            Field(s.PassSeconds <= 6, nameof(s.PassSeconds), "越过后的提示时长为 0–6 秒。");
            Field(s.SkimStartHeight > 0 && s.SkimStartHeight <= 100, nameof(s.SkimStartHeight), "起声高度为 (0,100] 米。");
            Field(s.SkimFullHeight < s.SkimStartHeight, nameof(s.SkimFullHeight), "最强高度须低于起声高度。");
            Field(s.SkimGain <= 1, nameof(s.SkimGain), "掠雪声增益为 0–1。");
            Field(s.SkimResponseSeconds >= .01f && s.SkimResponseSeconds <= 1, nameof(s.SkimResponseSeconds), "响应时间为 0.01–1 秒。");
        }

        // Reject ambiguous interpolation before a draft can be auditioned or published.
        static void ValidateCamera(CameraZoomTuning camera, Action<bool, string, string> check)
        {
            foreach (var cell in Fields("Camera,Default", camera))
                check(cell.Read() >= .01f && cell.Read() <= 3f, cell.Key, "镜头响应时间应在 0.01–3 秒。");
            void Curve(string name, ZoomPoint[] points, bool signed)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    var point = points[i];
                    string key = $"Camera,{name}{i+1:00},";
                    check(i == 0 || point.Input > points[i-1].Input, key + "Input", "输入点须严格递增。");
                    check(Math.Abs(point.Response) <= 1, key + "Response", "响应幅度不能超过 1。");
                    if (!signed && i == 0 || signed && i == points.Length / 2)
                    {
                        check(point.Input == 0, key + "Input", "基准点输入须为 0。");
                        check(point.Response == 0, key + "Response", "基准点响应须为 0。");
                    }
                }
            }
            Curve("Speed", camera.Speed, false);
            Curve("Acceleration", camera.Acceleration, true);
        }

        public static string Hash(RoundTuning profile)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Format(profile)))).Replace("-", "").ToLowerInvariant();
        }
    }
}
