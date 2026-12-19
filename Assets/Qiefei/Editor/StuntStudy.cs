using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Qiefei
{
    // Flow: workbench draft or validated catalog -> five matched trials -> first catch and final distance.
    // Only the first leg is controlled. No scene, live course or stored score is touched by this study.
    public static class StuntStudy
    {
        internal enum Route { Coast, Keep, Settle, Flap, Hop }

        internal struct Result
        {
            internal int FirstIndex, Filled, Spent, Steps;
            internal float FirstMetres, Metres, VxBefore, VyBefore, VxAfter, VyAfter;
            internal AnimalKind First;
            internal RunPhase Phase;
        }

        // Keep and Hop share their steering. Settle and Flap release the tilt together when full.
        // This isolates the cost of the turn from the result of actually spending the bank.
        internal static Result Play(RoundTuning draft, float dt, int seed, int turn, Route route,
            float airDelay = .20f, float slideDelay = .44f)
        {
            if (!(dt >= .001f && dt <= 1f)) throw new ArgumentOutOfRangeException(nameof(dt));
            if (turn != -1 && turn != 1) throw new ArgumentOutOfRangeException(nameof(turn));
            var result = new Result { FirstIndex = -1, Filled = -1, Spent = -1 };
            var run = new PenguinRun(new ArcticCourse(seed, draft), draft.Flight);
            int Ticks(float seconds) => (int)Math.Round(seconds / dt, MidpointRounding.AwayFromZero);
            int release = Math.Max(1, Ticks(LaunchPreview.SampleOriginSeconds(draft.Flight)));
            int air = Ticks(airDelay), slide = Ticks(slideDelay);
            int limit = Ticks(900); // Editor guard only. A timed-out row can never pass batch validation.
            bool settle = route == Route.Settle || route == Route.Flap;
            for (int i = 0; i < limit; i++)
            {
                var f = run.Frame;
                var input = new RunInput { Pressed = i == 0, Released = i == release };
                if (result.FirstIndex < 0 && result.Spent < 0 && route != Route.Coast)
                {
                    if (f.Phase == RunPhase.Flight && f.LockRemaining <= 0 &&
                        !(settle && f.Stunts.Points == StuntState.Cost)) input.Tilt = turn;
                    if ((route == Route.Flap && f.Stunts.Available == StuntAction.WingFlap && air-- == 0) ||
                        (route == Route.Hop && f.Stunts.Available == StuntAction.BellyHop && slide-- == 0))
                        input.Pressed = true;
                }
                run.Step(dt, input);
                var next = run.Frame;
                result.Steps = i + 1;
                for (int j = 0; j < run.Events.Count; j++)
                {
                    var e = run.Events[j];
                    if (e.Kind == EventKind.StuntReady && result.Filled < 0) result.Filled = i + 1;
                    if (e.Kind == EventKind.WingFlap || e.Kind == EventKind.BellyHop)
                    {
                        result.Spent = i + 1;
                        result.VxBefore = f.Vx;
                        result.VyBefore = f.Vy;
                        result.VxAfter = next.Vx;
                        result.VyAfter = next.Vy;
                    }
                    if (e.Kind == EventKind.Catch && result.FirstIndex < 0)
                    {
                        result.First = e.Animal;
                        result.FirstIndex = next.HolderIndex;
                        result.FirstMetres = next.Distance;
                    }
                }
                if (next.Phase == RunPhase.Finished || next.Phase == RunPhase.Miss) break;
            }
            result.Phase = run.Frame.Phase;
            result.Metres = result.Phase == RunPhase.Miss ? 0 : run.Frame.Distance;
            return result;
        }

        static readonly string[] Labels = { "稳飞", "翻转留分", "满分松键", "空中扑翼", "肚皮跳" };

        internal static string Describe(RoundTuning draft, int seed, int turn, float air, float slide)
        {
            var summary = new StringBuilder("自动输入    首次接力    /    本局最远\n");
            foreach (Route route in Enum.GetValues(typeof(Route)))
            {
                var row = Play(draft, Time.fixedDeltaTime, seed, turn, route, air, slide);
                var state = row.Phase == RunPhase.Miss ? "挥空" : row.Phase != RunPhase.Finished ? "试跑超时" :
                    row.FirstIndex < 0 ? "无接力" : $"{TuningWorkbench.ActorLabel(row.First.ToString())} {row.FirstMetres:F1} m";
                var remark = row.Spent >= 0 ? $"  ·  使用前水平速度 {row.VxBefore:F1} m/s"
                    : route == Route.Hop || route == Route.Flap ? "  ·  未施放" : "";
                summary.Append($"{Labels[(int)route]}    {state}    /    {row.Metres:F1} m{remark}\n");
            }
            return summary.Append("翻转留分和肚皮跳持续转到落地，另两条翻转路线在满分时松开方向键。首次接力后均放手。").ToString();
        }

        // Batch entry mirrors the workbench defaults for both turn directions, with matching seed pairs.
        public static void RunPublished()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-qiefei-stunts");
            if (flag < 0 || flag + 1 >= args.Length) throw new ArgumentException("缺少 -qiefei-stunts 输出目录");
            TuningWorkbench.ValidatePublished();
            var draft = TuningCatalog.Load().OpenRound();
            string rev = TuningSheet.Hash(draft);
            string folder = Path.GetFullPath(args[flag + 1]);
            Directory.CreateDirectory(folder);
            float dt = Time.fixedDeltaTime;
            using var output = new StreamWriter(Path.Combine(folder, "stunts.csv"), false, new UTF8Encoding(false));
            output.WriteLine("revision,dt,seed,turn,route,filledStep,spentStep,vxBefore,vyBefore,vxAfter,vyAfter,firstIndex,firstKind,firstMetres,phase,metres,seconds");
            int count = 0, spent = 0;
            foreach (int turn in new[] { 1, -1 })
            for (int seed = 1; seed <= 200; seed++)
            foreach (Route route in Enum.GetValues(typeof(Route)))
            {
                var r = Play(draft, dt, seed, turn, route);
                if (r.Phase != RunPhase.Finished && r.Phase != RunPhase.Miss)
                    throw new InvalidOperationException($"特技试跑超时 {seed} / {turn} / {route}");
                output.WriteLine(FormattableString.Invariant(
                    $"{rev},{dt:R},{seed},{turn},{route},{r.Filled},{r.Spent},{r.VxBefore:R},{r.VyBefore:R},{r.VxAfter:R},{r.VyAfter:R},{r.FirstIndex},{r.First},{r.FirstMetres:F3},{r.Phase},{r.Metres:F3},{dt*r.Steps:F3}"));
                if (r.Spent >= 0) spent++;
                count++;
            }
            Debug.Log($"QIEFEI_STUNT_STUDY {count} trials / {spent} moves");
        }
    }
}
