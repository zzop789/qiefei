using System;

namespace Qiefei
{
    // Flow: 数值工作台 -> 回合快照。界面的颜色、音量与摆幅不能反向改变推进力。
    [Serializable]
    public sealed class ChaseTuning
    {
        public float CountdownPercent = 95f, DigitBounce = 1f;
        public float BoostEnabled = 1f, BoostSpeed = 132f, BoostSeconds = .85f, LiftSpeed = 8f;
        public float BurstIntensity = 1f, SoftFlash = 0f, RushGain = 1f;
        public float SwayAmount = 1f, SwayRate = 1f, AirSize = 1.65f;
    }

    // 冻结一局的判线和运动参数，不能在半途中改动目标或从表现层发放冲刺。
    public readonly struct ChaseGoal
    {
        internal readonly float Metres, Speed, Seconds, Lift;

        // Calls: LastStopStore.Begin 之后只传入上局真实停点或本次试跑的虚拟停点。
        public ChaseGoal(float metres, ChaseTuning tuning)
        {
            Metres = metres > 0 && metres < float.PositiveInfinity ? metres : 0f;
            Speed = tuning.BoostSpeed;
            Seconds = tuning.BoostEnabled > 0 && Speed > 0 ? tuning.BoostSeconds : 0f;
            Lift = tuning.LiftSpeed;
        }
    }

    // 只读输出。时间取自游戏时钟，暂停时停在原帧，回合重置时整体清空。
    public struct ChaseState
    {
        public bool Crossed { get; internal set; }
        public bool Started { get; internal set; }
        public bool Contacted { get; internal set; }
        public float ContactAt { get; internal set; }
        public float CrossedAt { get; internal set; }
        public float Target { get; internal set; }
        public float StartedAt { get; internal set; }
        public float Duration { get; internal set; }
        public float Speed { get; internal set; }

        // Jump: 起飞后的第一次触地或接力会提前结束推进，不会重发剩余时间。
        public readonly bool Active(float time) => Started && time >= StartedAt && time - StartedAt < Duration;

        // 接力接住后只允许淡出一次，短接力结束时不能让尾焰和额外风声再亮一次。
        public readonly float ContactFade(float time) =>
            Contacted ? Math.Max(0f, 1f - 6f * Math.Max(0f, time - ContactAt)) : 1f;

        // 推进结束后只剩余辉与风声，持续时长不再影响运动。
        public readonly float Tail(float time) => Math.Max(0, time - StartedAt - Duration);
    }
}
