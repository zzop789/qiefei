using UnityEngine;

namespace Qiefei
{
    // Interpolate continuous motion across hits, catches and landings as well as ordinary flight.
    // Phase and holder IDs remain discrete. Pauses and resets never blend into another attempt.
    internal static class RunFrameInterpolation
    {
        internal static RunFrame Sample(RunFrame previous, RunFrame frame, bool paused, float fraction)
        {
            if (paused || frame.Time <= previous.Time || frame.Phase == RunPhase.Ready) return frame;
            bool changed = previous.Phase != frame.Phase || previous.HolderIndex != frame.HolderIndex;
            float t = Mathf.Clamp01(fraction);
            frame.X = Mathf.Lerp(previous.X, frame.X, t);
            frame.Y = Mathf.Lerp(previous.Y, frame.Y, t);
            frame.Time = Mathf.Lerp(previous.Time, frame.Time, t);
            frame.PhaseTime = Mathf.Lerp(changed ? 0f : previous.PhaseTime, frame.PhaseTime, t);
            frame.Swing = Mathf.Lerp(previous.Swing, frame.Swing, t);
            frame.Charge = Mathf.Lerp(previous.Charge, frame.Charge, t);
            frame.Angle = Mathf.LerpAngle(previous.Angle * Mathf.Rad2Deg, frame.Angle * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
            return frame;
        }
    }
}
