using System;

namespace Qiefei
{
    // Flow: 数值工作台 -> 回合快照。外观、音量与摆幅不能反向改变推进力。
    [Serializable]
    public sealed class ChaseTuning
    {
        // 正常大小以完整地图的分母表示。距离控制放大，过线后的游戏时钟控制收回。
        public float MapRestDivisor = 3f, MapExpandPercent = 80f, MapReturnSeconds = 2.4f;
        // 旗距只用于展示和节点计数，绝不改变赛道抽样或伙伴停点。
        public float NodeSpacing = 500f;
        public float CountdownPercent = 95f, DigitBounce = 1f;
        public float BoostEnabled = 1f, BoostSpeed = 132f, LiftSpeed = 8f;
        // 两端相等可以固定时长，方便同输入对照。正常局按自己的种子随机抽一次。
        public float BoostMinSeconds = 3f, BoostMaxSeconds = 5f;
        public float BurstIntensity = 1f, SoftFlash = 0f, RushGain = 1f;
        // 模板原寸贯穿高低空。摆幅为总量，起伏可在同一节奏上独立减弱。
        public float SwayAmount = .4f, SwayHeight = 1f, SwayRate = 1f, AirSize = 1f;
    }

    // 只冻结本局目标和奖励。独立的抽样不消耗赛道、动物、声音或 Unity 的随机状态。
    public readonly struct ChaseGoal
    {
        internal readonly float Metres, Speed, Seconds, Lift;

        // Calls: DemoGame.BeginLayout 和首局构造传同一个赛道种子，锁种重开不会重抽。
        public ChaseGoal(float metres, ChaseTuning tuning, int seed = 0)
        {
            Metres = metres > 0 && metres < float.PositiveInfinity ? metres : 0f;
            Speed = tuning.BoostSpeed;
            Lift = tuning.LiftSpeed;
            Seconds = tuning.BoostEnabled > 0 && Speed > 0
                ? tuning.BoostMinSeconds + Fraction(seed) * (tuning.BoostMaxSeconds - tuning.BoostMinSeconds) : 0f;
        }

        // 将相邻局号打散，再取均匀的 24 位小数。没有全局状态，不受首次越线在第几帧影响。
        static float Fraction(int seed)
        {
            unchecked
            {
                uint n = (uint)seed + 0x9e3779b9u;
                n = (n ^ (n >> 16)) * 0x7feb352du;
                n = (n ^ (n >> 15)) * 0x846ca68bu;
                return ((n ^ (n >> 16)) >> 8) / 16777215f;
            }
        }
    }

    // Flow: 只读运动快照。抽中的总时长保持不变，动物控制和暂停不消耗有效冲刺秒数。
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
        public float HeldSeconds { get; internal set; }

        // Jump: SnowChase 在接住的真实子步时刻停表，交还自由飞行时续用剩余额度。
        public readonly float Elapsed(float time) => !Started ? 0f :
            Math.Max(0f, (Contacted ? Math.Min(time, ContactAt) : time) - StartedAt - HeldSeconds);
        public readonly float Remaining(float time) => Started ? Math.Max(0f, Duration - Elapsed(time)) : 0f;
        public readonly bool Active(float time) => Started && !Contacted && time >= StartedAt && Elapsed(time) < Duration;

        // 消耗完后的下一次接触也会淡出余辉。接力过程中不能向动物或地面施加水平推力。
        public readonly float ContactFade(float time) =>
            Contacted ? Math.Max(0f, 1f - 6f * Math.Max(0f, time - ContactAt)) : 1f;
        public readonly float Tail(float time) => Math.Max(0f, Elapsed(time) - Duration);
    }
}
