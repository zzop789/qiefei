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

            if (goal.Seconds <= 0 || (frame.Phase != RunPhase.Flight && frame.Phase != RunPhase.Slide))
                return false;
            // 已经领过的只允许续推，不能让事件、镜头和起音重新触发。
            if (state.Started)
            {
                Resume(ref frame, goal);
                return false;
            }
            if (frame.Phase == RunPhase.Slide) Lift(ref frame, goal);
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

        // 运动先确认地面或动物接触。停表使用真正的相交时刻，不能把接力时间算进奖励。
        internal static void Interrupt(ref RunFrame frame, float contactAt)
        {
            ref ChaseState state = ref frame.Chase;
            if (!state.Started || state.Contacted) return;
            state.Contacted = true;
            state.ContactAt = contactAt;
        }

        // Calls: 接力释放或落地处理完毕。未用尽时只补回剩余的自由飞行时间，接住期间不推着动物跑。
        internal static void Resume(ref RunFrame frame, ChaseGoal goal)
        {
            ref ChaseState state = ref frame.Chase;
            if (!state.Contacted || state.Remaining(frame.Time) <= 0 ||
                (frame.Phase != RunPhase.Flight && frame.Phase != RunPhase.Slide)) return;
            state.HeldSeconds += Math.Max(0f, frame.Time - state.ContactAt);
            state.Contacted = false;
            if (frame.Phase == RunPhase.Slide) Lift(ref frame, goal);
            Sustain(ref frame);
        }

        // 独滑和冲刺期间的真实触地均先结算地面，再以数值表中的离地速度继续飞行。
        static void Lift(ref RunFrame frame, ChaseGoal goal)
        {
            frame.Phase = RunPhase.Flight;
            frame.PhaseTime = 0;
            frame.Vy = goal.Lift;
        }
    }
}
