using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Qiefei
{
    // Flow: one detached tuning snapshot -> deterministic key edges on the production rules
    // -> one row per attempt. The editor owns this harness. It cannot change the scene or player data.
    internal sealed class RangeStudy
    {
        internal enum Steering { Alternate, Coast, Tap, Dive }
        internal readonly struct Attempt
        {
            internal readonly int Seed, Release, Steps, Relays, Inputs;
            internal readonly RunPhase Phase;
            internal readonly float Metres, Seconds;

            internal Attempt(int seed, int release, int ticks, int catches, int inputs, RunFrame end, float dt)
            {
                Seed = seed;
                Release = release;
                Steps = ticks;
                Relays = catches;
                Inputs = inputs;
                Phase = end.Phase;
                Metres = end.Phase == RunPhase.Miss ? 0 : end.Distance;
                Seconds = dt * ticks;
            }
        }

        readonly RoundTuning tuning;
        readonly List<Attempt> rows = new List<Attempt>();
        readonly float dt;
        readonly int start, originTick;
        readonly bool broad;
        readonly Steering policy;
        internal string Revision { get; }
        internal int Count => rows.Count;
        internal int Total { get; }
        internal int Misses { get; private set; }
        internal int InBand { get; private set; }
        internal int Timeouts { get; private set; }
        internal bool Complete => Count == Total;
        internal bool Valid => Complete && Timeouts == 0;
        internal float MedianDistance { get; private set; }
        internal float MedianSeconds { get; private set; }
        internal Attempt this[int i] => rows[i];

        // Canonicalise once, before the first step. Edits made while the preview runs affect
        // only the next batch. The preview and study sample the same draft timing.
        internal RangeStudy(RoundTuning draft, float step, int firstSeed, int count,
            Steering steering = Steering.Alternate, bool wide = false)
        {
            if (!(step >= .001f && step <= 1f)) throw new ArgumentOutOfRangeException(nameof(step));
            if (count < 1 || count > 10000) throw new ArgumentOutOfRangeException(nameof(count));
            tuning = TuningSheet.Parse(TuningSheet.Format(draft));
            Revision = TuningSheet.Hash(tuning);
            dt = step;
            originTick = (int)Math.Round(LaunchPreview.SampleOriginSeconds(tuning.Flight) / step, MidpointRounding.AwayFromZero);
            start = firstSeed;
            Total = count;
            policy = steering;
            broad = wide;
        }

        internal void Next()
        {
            if (Complete) return;
            // The permutation covers each release tick once every 10 or 18 attempts.
            int offset = broad ? Count * 11 % 18 - 9 : Count * 7 % 10 - 5;
            var row = Play(unchecked(start + Count), Math.Max(1, originTick + offset));
            rows.Add(row);
            if (row.Phase == RunPhase.Miss) Misses++;
            else if (row.Phase != RunPhase.Finished) Timeouts++;
            if (row.Seconds >= 120f - .0001f && row.Seconds <= 180f + .0001f &&
                (row.Phase == RunPhase.Miss || row.Phase == RunPhase.Finished)) InBand++;
            // Never present a partial result as a median when some trajectories did not finish.
            if (Valid)
            {
                MedianDistance = Median(rows.Select(r => r.Metres));
                MedianSeconds = Median(rows.Select(r => r.Seconds));
            }
        }

        static float Median(IEnumerable<float> values)
        {
            float[] ordered = values.OrderBy(v => v).ToArray();
            return .5f * ordered[(ordered.Length - 1) / 2] + .5f * ordered[ordered.Length / 2];
        }

        // Calls: the preview and the command-line report run the same code. The safety limit
        // bounds a single editor experiment only. Passing it invalidates the batch.
        Attempt Play(int seed, int release)
        {
            var run = new PenguinRun(new ArcticCourse(seed, tuning), tuning.Flight);
            int handoffs = 0, inputs = 0, ticks = 0;
            int guard = (int)Math.Round(900d / dt);
            while (ticks < guard && run.Frame.Phase != RunPhase.Finished && run.Frame.Phase != RunPhase.Miss)
            {
                var frame = run.Frame;
                int tilt = 0;
                if (frame.Phase == RunPhase.Flight && frame.LockRemaining <= 0f)
                {
                    tilt = policy switch {
                        Steering.Alternate when frame.PhaseTime > .48f && frame.PhaseTime < .68f =>
                            (handoffs & 1) == 0 ? 1 : -1,
                        Steering.Tap when inputs < 4 => 1,
                        Steering.Dive => 1,
                        _ => 0
                    };
                }
                if (tilt != 0) inputs++;
                run.Step(dt, new RunInput { Pressed = ticks == 0, Released = ticks == release, Tilt = tilt });
                foreach (var fact in run.Events)
                    if (fact.Kind == EventKind.Catch) handoffs++;
                ticks++;
            }
            return new Attempt(seed, release, ticks, handoffs, inputs, run.Frame, dt);
        }

        internal string Csv()
        {
            if (!Complete) throw new InvalidOperationException("请等待整批试跑完成。");
            var csv = new StringBuilder("revision,policy,broad,dt,seed,releaseTicks,steps,phase,metres,seconds,catches,steeringTicks\n");
            foreach (var r in rows)
                csv.Append(FormattableString.Invariant(
                    $"{Revision},{policy},{broad},{dt:R},{r.Seed},{r.Release},{r.Steps},{r.Phase},{r.Metres:F3},{r.Seconds:F3},{r.Relays},{r.Inputs}\n"));
            return csv.ToString();
        }
    }
}
