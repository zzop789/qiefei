using System;
using static Qiefei.PenguinMotion;

namespace Qiefei
{
    // Flow: PenguinRun.Advance -> 已接受路径的最远点 -> 越线一次 -> 下一子步继续普通碰撞。
    // 只判读分数和当前运动的所有者，不查 UI、镜头、音量或随机种子。
    internal static class SnowChase
    {
        // 接力中越线先登记，释放后第一段自由飞行立即领到这一次推进。
        internal static bool Commit(ref RunFrame frame, ChaseGoal goal)
        {
            if (goal.Metres <= 0) return false;
            ref ChaseState state = ref frame.Chase;
            if (!state.Crossed)
            {
                // 同一落点只算追平，哪怕停在旗杆下也不能凭空重新起飞。
                if (frame.Distance <= goal.Metres) return false;
                state.Crossed = true;
                state.CrossedAt = frame.Time;
                state.Target = goal.Metres;
            }

            if (state.Started || goal.Seconds <= 0 ||
                (frame.Phase != RunPhase.Flight && frame.Phase != RunPhase.Slide)) return false;
            if (frame.Phase == RunPhase.Slide)
            {
                // 地面也能赢下一次起飞。保护角度、积分、接力资格和原有控制锁。
                frame.Phase = RunPhase.Flight;
                frame.PhaseTime = 0;
                frame.Vy = goal.Lift;
            }
            state.Started = true;
            state.StartedAt = frame.Time;
            state.Speed = goal.Speed;
            state.Duration = goal.Seconds;
            Sustain(ref frame);
            return true;
        }

        // 顺飞行方向补足合速度，竖直分量仍由原本的重力、扑翼和限高负责。
        // 例如刚被大象抛出时已经快于目标，不能因为得奖反而被限速。
        internal static void Sustain(ref RunFrame frame)
        {
            float speed = frame.Chase.Speed;
            float forward = (float)Math.Sqrt(Math.Max(0, speed * speed - frame.Vy * frame.Vy));
            frame.Vx = Math.Max(forward, frame.Vx);
        }

        // 触地或被接住后，推进结束，余辉从真实交接时刻起算，越线资格不再重置。
        internal static void Interrupt(ref RunFrame frame, float contactAt)
        {
            ref ChaseState state = ref frame.Chase;
            if (!state.Started || state.Contacted) return;
            state.Contacted = true;
            state.ContactAt = contactAt;
            state.Duration = Clamp(contactAt - state.StartedAt, 0, state.Duration);
        }
    }
}
