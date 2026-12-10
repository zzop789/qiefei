using UnityEngine;

namespace Qiefei
{
    // The stage receives a display-only copy; discontinuities such as capture and restart use the committed pose.
    internal static class RunFrameInterpolation
    {
        internal static RunFrame Sample(RunFrame previous, RunFrame frame, bool paused, float fraction)
        {
            if (paused || previous.Phase != frame.Phase || previous.HolderIndex != frame.HolderIndex) return frame;
            float t = Mathf.Clamp01(fraction);
            frame.X = Mathf.Lerp(previous.X, frame.X, t);
            frame.Y = Mathf.Lerp(previous.Y, frame.Y, t);
            frame.Time = Mathf.Lerp(previous.Time, frame.Time, t);
            frame.Angle = Mathf.LerpAngle(previous.Angle * Mathf.Rad2Deg, frame.Angle * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
            return frame;
        }
    }
}
