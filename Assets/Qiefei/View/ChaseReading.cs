using UnityEngine;

namespace Qiefei
{
    // 模型和尾挂点均来自真实透视投影，换比例、变焦和换 Prefab 后仍跟随同一只企鹅。
    public readonly struct ChaseProjection
    {
        public readonly Vector2 Body, Trail;
        public readonly float BodyUnit;
        internal ChaseProjection(Vector2 body, Vector2 trail, float bodyUnit)
        {
            Body = body;
            Trail = trail;
            BodyUnit = bodyUnit;
        }
    }

    // Flow: 插值后的最远距离负责小地图，SnowReading.Remaining 则始终对应地面停点。
    // HUD、实机采样和测试共用同一个整数边界。倒数不会先显示 0 或提前写成 100%。
    public readonly struct ChaseReading
    {
        public readonly bool Visible, HasGoal, Hot, Tied, Passed, Boosting;
        public readonly float Ratio, Approach, Clock, BurstAge, Glow, PassedFor;
        public readonly int Tenths, Metres;
        public readonly float Target;

        // 即使动物把企鹅带回去，也不能撤销已经越过的雪痕。
        internal ChaseReading(RunFrame f, SnowReading snow, ChaseTuning tuning, bool showTrack)
        {
            Clock = f.Time;
            Visible = showTrack && f.LaunchSpeed > 0 && f.Phase != RunPhase.Finished;
            Target = snow.Target;
            HasGoal = Target > 0f;
            Ratio = HasGoal ? f.Distance / Target : 0f;
            Passed = HasGoal && (f.Chase.Crossed || f.Distance > Target);
            Tied = HasGoal && !Passed && f.Distance == Target;
            PassedFor = Passed ? Mathf.Max(0, Clock - f.Chase.CrossedAt) : 0f;
            float threshold = .01f * tuning.CountdownPercent;
            Hot = HasGoal && !Passed && !Tied && Ratio >= threshold;
            Approach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(threshold * .50f, threshold, Ratio));
            Tenths = HasGoal ? Mathf.FloorToInt(Mathf.Min(999999, Ratio * 1000f)) : 0;
            if (Passed) Tenths = Mathf.Max(1000, Tenths);
            else if (Tied) Tenths = 1000;
            else if (HasGoal) Tenths = Mathf.Min(999, Tenths);
            Metres = Tied ? 0 : Passed ? Mathf.Max(0, Mathf.FloorToInt(f.Distance - Target)) :
                HasGoal ? Mathf.Max(1, Mathf.CeilToInt(Target - f.Distance)) : Mathf.FloorToInt(f.Distance);
            var chase = f.Chase;
            BurstAge = chase.Started ? Mathf.Max(0, Clock - chase.StartedAt) : -1;
            Boosting = chase.Started && BurstAge < chase.Duration;
            // 完整保留惯性，只让画面效果自行消散。加入接力时加快退场，保持动物可辨。
            float tail = chase.Tail(Clock);
            Glow = chase.Started ? Mathf.Exp(-1.75f * tail) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.85f, 2, tail))) : 0;
            Glow *= chase.ContactFade(Clock);
        }
    }
}
