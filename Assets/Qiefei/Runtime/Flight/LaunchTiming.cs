using System;
using static Qiefei.PenguinMotion;

namespace Qiefei
{
    // Flow: press starts the wave. Release starts a second clock for the vertical drop only.
    // Both clocks advance until the first physical contact with the club or the ground.
    public static class LaunchTiming
    {
        // |offset'| < 1 keeps the club moving forward even at the join between two cycles.
        public static float MaxOffset(float branchSeconds) => .95f * branchSeconds / (float)Math.PI;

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
            // The offset is zero at both ends of each branch. A wrap during the fall cannot
            // teleport the bat from an almost finished swing to the start of the next one.
            float amplitude = returning ? Clamp(settings.ReboundDelaySeconds, 0, MaxOffset(fall))
                : -Clamp(settings.RiseAdvanceSeconds, 0, MaxOffset(rise));
            float phase = (float)Math.Sin(Math.PI * power);
            // Make very early swings miss, while leaving room for fine corrections near the crest.
            if (!returning) phase *= .4f + .6f * phase;
            delay = Math.Max(0, settings.DropToSwingSeconds + amplitude * phase);
        }

        // An approximate cue for the HUD and the tuning workbench. It cannot trigger a hit.
        // Near the crest the club normally reaches the bird about 47% into its arc.
        public static float SuggestedRelease(FlightSettings settings)
        {
            float rise = Math.Max(.05f, settings.ChargeRiseSeconds);
            float period = rise + Math.Max(.05f, settings.ChargeReturnSeconds);
            float lead = settings.DropToSwingSeconds + .47f * Math.Max(.05f, settings.SwingSeconds);
            float cue = (rise - lead) % period;
            return cue > 0 ? cue : cue + period;
        }

        // The green span means "release here" only on its marked branch. It never limits input.
        public readonly struct ReleaseGuide
        {
            public readonly float Low, High;
            public readonly bool Returning;

            public ReleaseGuide(FlightSettings settings)
            {
                ChargeAt(settings, SuggestedRelease(settings), out float power, out Returning, out _);
                float branch = Returning ? settings.ChargeReturnSeconds : settings.ChargeRiseSeconds;
                float width = 1f / Math.Max(.05f, branch);
                Low = Clamp(power - (Returning ? .09f : .11f) * width, 0, 1);
                High = Clamp(power + (Returning ? .11f : .09f) * width, 0, 1);
            }

            public bool Contains(RunFrame frame) => frame.Phase == RunPhase.Charging &&
                Returning == frame.ChargeReturning && frame.Charge >= Low && frame.Charge <= High;
        }

        // One sample supplies both the displayed bat pose and the geometry used to launch.
        internal readonly struct Stroke
        {
            internal readonly float Time, Power, Delay, Swing, TipX, TipY;
            internal readonly bool Returning;

            internal Stroke(FlightSettings settings, double held, float fall)
            {
                Time = (float)(held + fall);
                ChargeAt(settings, Time, out Power, out Returning, out Delay);
                Swing = Clamp((fall - Delay) / Math.Max(.05f, settings.SwingSeconds), 0, 1);
                PenguinRun.BatTip(Swing, Power, out TipX, out TipY);
            }

            internal void Publish(ref RunFrame frame, float fall)
            {
                frame.Time = frame.ShotTime = Time;
                frame.FallTime = fall;
                frame.Charge = Power;
                frame.ChargeReturning = Returning;
                frame.SwingDelay = Delay;
                frame.Swing = Swing;
                frame.LineDegrees = (float)(Math.Atan2(frame.Y - TipY, frame.X - TipX) * 180 / Math.PI);
            }
        }

        // Search only the interval being simulated. Every refinement re-samples the live wave,
        // including a crest, a reversal or a full wrap inside the current physics step.
        internal static float FirstContact(FlightSettings settings, double held, float from, float to,
            float centerX, float initialCenterY)
        {
            float duration = Math.Max(.05f, settings.SwingSeconds);
            bool Touches(float t)
            {
                var sample = new Stroke(settings, held, t);
                if (sample.Swing <= 0 || sample.Swing >= 1) return false;
                float descent = .5f * settings.Gravity * t * t;
                float dx = (sample.TipX - centerX) / (BodySideRadius + .14f);
                float dy = (sample.TipY - (initialCenterY - descent)) / (BodyLengthRadius + .14f);
                return dx * dx + dy * dy <= 1f;
            }

            float low = from;
            int slices = Math.Max(1, (int)Math.Ceiling((to - from) * Math.Max(240, 192 / duration)));
            for (int i = 1; i <= slices; i++)
            {
                float high = from + (to - from) * i / slices;
                if (!Touches(high)) { low = high; continue; }
                for (int j = 0; j < 16; j++)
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
