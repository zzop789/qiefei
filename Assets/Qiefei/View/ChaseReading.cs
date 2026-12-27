using UnityEngine;

namespace Qiefei
{
    // 模型和尾挂点均来自真实透视投影，换比例、变焦和换 Prefab 后仍跟随同一只企鹅。
    public readonly struct ChaseProjection
    {
        public readonly Vector2 Body, Trail;
        internal readonly Vector3 Partner;
        internal readonly DollyLens Lens;
        public readonly float BodyUnit;
        // 旗脚与伙伴均在运动平面上投影。运动可能回退，旗脚不能跟随最远数值漂移。
        internal readonly float Travel, Ground, Pivot, Span;
        internal ChaseProjection(Vector2 body, Vector2 trail, float bodyUnit, DollyLens lens, float travel, Vector3 partner = default)
        {
            Lens = lens;
            Body = body;
            Partner = partner;
            Trail = trail;
            BodyUnit = bodyUnit;
            Travel = travel;
            Span = 2 * lens.HalfWidth;
            Pivot = .5f - lens.ShiftX / Span;
            Ground = .5f + lens.ShiftY / (2 * lens.HalfHeight);
        }

        internal float NodeX(float metres) => Pivot + (metres - Travel)/Span;
    }

    // Flow: 插值后的最远距离负责小地图，SnowReading.Remaining 则始终对应地面停点。
    // HUD、实机采样和测试共用同一个整数边界。倒数不会先显示 0 或提前写成 100%。
    public readonly struct ChaseReading
    {
        public readonly bool Visible, HasGoal, Hot, Tied, Passed, Boosting;
        public readonly float Ratio, Approach, Clock, BurstAge, Glow, PassedFor;
        public readonly int Tenths, Metres;
        public readonly float Target;
        // 只对 HUD 生效。等于 1 表示完整地图，绝不能把这个比例传回镜头或速度。
        public readonly float MapSize, Expansion;

        // 即使动物把企鹅带回去，也不能撤销已经完成的救援。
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
            // Jump: 右上角固定。接近时随实距展开，越过后不依赖抛飞速度、推进或动物控制权。
            float openAt = Mathf.Clamp(tuning.MapExpandPercent, 0, 99.99999f)*.01f;
            float growth = !HasGoal ? 0f : Passed ? 1f - PassedFor/Mathf.Max(.1f,tuning.MapReturnSeconds) :
                Mathf.InverseLerp(openAt, 1f, Ratio);
            Expansion = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(growth));
            MapSize = Mathf.Lerp(1f/Mathf.Clamp(tuning.MapRestDivisor, 1f, 4f), 1f, Expansion);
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
            // 跨线的插值帧可比固定步略早。接力时计时和冲刺提示一起停下，释放后只显示剩余一段。
            BurstAge = chase.Started ? chase.Elapsed(Clock) : -1;
            Boosting = chase.Started && !chase.Contacted && BurstAge < chase.Duration;
            // 完整保留惯性，只让画面效果自行消散。加入接力时加快退场，保持动物可辨。
            float tail = chase.Tail(Clock);
            Glow = chase.Started ? Mathf.Exp(-1.75f * tail) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.85f, 2, tail))) : 0;
            Glow *= chase.ContactFade(Clock);
        }
    }
}
