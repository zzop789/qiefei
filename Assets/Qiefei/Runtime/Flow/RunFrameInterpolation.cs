using UnityEngine;

namespace Qiefei
{
    // Interpolate continuous motion across hits, catches and landings as well as ordinary flight.
    // Phase and holder IDs remain discrete. Pauses and resets never blend into another attempt.
    internal sealed class RunFrameInterpolation
    {
        bool latched;
        float lastStep = float.NaN;
        RunFrame lastDisplay;

        // Freeze the interpolation fraction seen on entry, even if the Unity clock keeps advancing.
        // Reuse it on resume until a fresh fixed tick arrives. Both camera and actors see this pose.
        internal RunFrame Sample(RunFrame previous, RunFrame frame, bool paused, float fraction)
        {
            // A HUD click can arrive after LateUpdate. Its first paused draw must not rewind
            // a pose that was already displayed at a later fraction of this very same step.
            if ((paused || latched) && frame.Time == lastStep && frame.Phase == lastDisplay.Phase &&
                frame.Phase != RunPhase.Ready)
            {
                latched = true;
                return lastDisplay;
            }
            latched = paused;
            lastStep = frame.Time;
            lastDisplay = Interpolate(previous, frame, fraction);
            return lastDisplay;
        }

        static RunFrame Interpolate(RunFrame previous, RunFrame frame, float fraction)
        {
            if (frame.Time <= previous.Time || frame.Phase == RunPhase.Ready) return frame;
            bool changed = previous.Phase != frame.Phase || previous.HolderIndex != frame.HolderIndex;
            float t = Mathf.Clamp01(fraction);
            frame.X = Mathf.Lerp(previous.X, frame.X, t);
            frame.Y = Mathf.Lerp(previous.Y, frame.Y, t);
            // Interpolate the actual high-water values as well, so the HUD and projected stop share one clock.
            // Neither sample can change the committed score used for saving or settlement.
            frame.Distance = Mathf.Lerp(previous.Distance, frame.Distance, t);
            frame.Time = Mathf.Lerp(previous.Time, frame.Time, t);
            // 跨线的固定帧内，显示位置还没到旗子时不能抢跑。接力后同样按释放时刻显示。
            bool beforeLine = frame.Chase.Crossed && !previous.Chase.Crossed && frame.Distance <= frame.Chase.Target;
            bool beforeRelease = frame.Chase.Started && !previous.Chase.Started && previous.Chase.Crossed &&
                frame.Time < frame.Chase.StartedAt;
            if (beforeLine || beforeRelease)
            {
                frame.Chase = previous.Chase;
                frame.Vx = previous.Vx;
                frame.Vy = previous.Vy;
            }
            frame.PhaseTime = Mathf.Lerp(changed ? 0f : previous.PhaseTime, frame.PhaseTime, t);
            frame.Swing = Mathf.Lerp(previous.Swing, frame.Swing, t);
            // Never average a contact measurement with an earlier point on the wave.
            if (frame.Phase == RunPhase.Charging || frame.Phase == RunPhase.Drop)
            {
                frame.Charge = Mathf.Lerp(previous.Charge, frame.Charge, t);
                frame.ShotTime = frame.Time;
                frame.FallTime = frame.Phase == RunPhase.Drop ? frame.PhaseTime : 0;
                frame.SwingDelay = Mathf.Lerp(previous.SwingDelay, frame.SwingDelay, t);
                if (previous.Phase != RunPhase.Ready)
                    frame.LineDegrees = Mathf.LerpAngle(previous.LineDegrees, frame.LineDegrees, t);
            }
            frame.Angle = Mathf.LerpAngle(previous.Angle * Mathf.Rad2Deg, frame.Angle * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
            return frame;
        }
    }
}
