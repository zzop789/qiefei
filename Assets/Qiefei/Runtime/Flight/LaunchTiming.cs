using System;
using static Qiefei.PenguinMotion;

namespace Qiefei
{
    // Flow: a held input samples this cycle. Release freezes the same power and phase used by the meter.
    public static class LaunchTiming
    {
        public static void ChargeAt(FlightSettings settings, float elapsed, out float power,
            out bool returning, out float delay)
        {
            float rise = Math.Max(.05f, settings.ChargeRiseSeconds);
            float fall = Math.Max(.05f, settings.ChargeReturnSeconds);
            float cycle = Math.Max(0, elapsed) % (rise + fall);
            if (Math.Abs(cycle - rise) < .00001f) cycle = rise;
            if (rise + fall - cycle < .00001f) cycle = 0;
            returning = cycle > rise;
            power = Clamp(returning ? 1f - (cycle - rise) / fall : cycle / rise, 0, 1);
            // The descending bird has much less time left after the crest than before it. Tune the
            // two sides independently so both passes through the high-power band can hit the bird.
            float missing = 1f - power;
            float offset = returning ? settings.ReboundDelaySeconds * missing
                : -settings.RiseAdvanceSeconds * missing * (.25f + .75f * missing);
            delay = Math.Max(0, settings.DropToSwingSeconds + offset);
        }

        // The torso falls vertically from rest. Scan the moving tip against the ellipse, then refine
        // the first crossing so a 5 ms solver tick cannot quantize the outgoing angle by several degrees.
        internal static float FirstContact(RunFrame drop, FlightSettings settings, PenguinMotion motion)
        {
            float duration = Math.Max(.05f, settings.SwingSeconds);
            float floor = motion.FloorY(drop.Angle);
            motion.BodyCenter(drop.X, drop.Y, drop.Angle, out float centerX, out float centerY);
            bool Touches(float t)
            {
                float descent = .5f * settings.Gravity * t * t;
                if (drop.Y - descent < floor) return false;
                PenguinRun.BatTip((t - drop.SwingDelay) / duration, out float bx, out float by);
                float dx = (bx - centerX) / (BodySideRadius + .14f);
                float dy = (by - centerY + descent) / (BodyLengthRadius + .14f);
                return dx * dx + dy * dy <= 1f;
            }

            float low = drop.SwingDelay;
            // Both the arc and the fall limit sample spacing. No work is done for an already grounded bird.
            int slices = Math.Max(96, (int)Math.Ceiling(duration * 240));
            for (int i = 1; i <= slices; i++)
            {
                if (drop.Y - .5f * settings.Gravity * low * low < floor) break;
                float high = drop.SwingDelay + duration * i / slices;
                if (!Touches(high)) { low = high; continue; }
                for (int j = 0; j < 14; j++)
                {
                    float middle = .5f * (low + high);
                    if (Touches(middle)) high = middle;
                    else low = middle;
                }
                return high;
            }
            return float.PositiveInfinity;
        }
    }
}
