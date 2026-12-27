using UnityEngine;

namespace Qiefei
{
    // Flow: the instant of the real crossing fixes the arc. Use display time, never the wall clock.
    internal readonly struct FlagToss
    {
        internal readonly int Rank;
        internal readonly float Start, Duration, Width, Extension;
        readonly float lead, lift;

        internal FlagToss(int rank, float start, float height, float width, float extension,
            WorldFlagSettings style, DollyLens lens)
        {
            Rank = rank;
            Start = start;
            Width = width;
            Extension = extension;
            Duration = Mathf.Clamp(style.Duration, .4f, 2f);
            // A high pass pulls the cloth up towards the penguin's slipstream. A low pass clears its head.
            lift = Mathf.Min(Mathf.Max(style.Lift, height - .86f),
                Mathf.Max(1.5f, lens.HalfHeight + lens.ShiftY - width * 2.2f));
            lead = Mathf.Min(Mathf.Max(2f, style.Lead), .72f * lens.HalfWidth);
        }

        internal float Progress(float time) => Duration > 0 ? (time - Start) / Duration : -1;
        internal static float Smooth(float from, float to, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));

        // Centre of rotation, in metres forward of the moving pivot and above the snow.
        internal Vector2 At(float u, DollyLens lens)
        {
            // A relay can bring the lens in while the flag is aloft. Leave headroom for a turning pole.
            float top = lens.HalfHeight + lens.ShiftY;
            float rise = Mathf.Min(lift, Mathf.Max(1, top - Width * 2.42f - .42f));
            float reach = Mathf.Min(lead, .76f * lens.HalfWidth);
            return new Vector2(reach * u * (2 - u),
                Width * WorldFlagModel.Pivot + 4 * rise * u * (1 - u) + .42f * u);
        }

        // Tip first, one loose turn in the updraft, then trail off as the flag falls.
        internal static float Roll(float u) =>
            -34 * Smooth(0, .20f, u) - 306 * Smooth(.12f, .73f, u) - 80 * Smooth(.56f, 1, u);
        internal static float Opacity(float u) => 1 - Smooth(.67f, 1, u);
    }
}
