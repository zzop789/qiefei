using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Qiefei
{
    // Flow: a complete, validated draft -> three real fixed-step launches, isolated from the scene
    // and the best-distance store. There is no second, editor-only approximation of the swing arc.
    internal static class LaunchPreview
    {
        // Calls: the editor's three-shot preview and batch study share this sampling origin.
        // Keep the historical sweep reproducible without publishing a target to the player.
        internal static float SampleOriginSeconds(FlightSettings settings)
        {
            float rise = Math.Max(.05f, settings.ChargeRiseSeconds);
            float period = rise + Math.Max(.05f, settings.ChargeReturnSeconds);
            float lead = settings.DropToSwingSeconds + .47f * Math.Max(.05f, settings.SwingSeconds);
            float origin = (rise - lead) % period;
            return origin > 0 ? origin : origin + period;
        }

        internal static RunFrame TryShot(RoundTuning draft, int ticks, float step)
        {
            var run = new PenguinRun(new ArcticCourse(13, draft), draft.Flight);
            for (int i = 0; i < ticks; i++)
                run.Step(step, new RunInput { Pressed = i == 0 });
            run.Step(step, new RunInput { Released = true });
            // The instantaneous offset can still change. Once the arc is over there can be no
            // further hit, even for a draft with extremely weak gravity.
            while (run.Frame.Phase == RunPhase.Drop && run.Frame.Swing < 1)
                run.Step(step, default);
            return run.Frame;
        }

        internal static string Describe(RoundTuning draft)
        {
            float step = Time.fixedDeltaTime;
            float origin = SampleOriginSeconds(draft.Flight);
            var output = new StringBuilder();
            void Row(string label, float held)
            {
                int ticks = Math.Max(1, (int)Math.Round(held / step, MidpointRounding.AwayFromZero));
                LaunchTiming.ChargeAt(draft.Flight, ticks * step, out float start, out _, out _);
                var sample = TryShot(draft, ticks, step);
                string result = sample.LaunchSpeed > 0
                    ? string.Format(CultureInfo.InvariantCulture, "{0:F0}%  ·  {1:F1}°  /  {2:F1} m/s",
                        sample.Charge * 100, sample.LaunchDegrees, sample.LaunchSpeed)
                    : "挥空";
                output.AppendFormat(CultureInfo.InvariantCulture, "{0}  {1:F2}s  ·  {2:F0}% → {3}\n",
                    label, ticks * step, start * 100, result);
            }
            Row("样本 A", origin - 5 * step);
            Row("样本 B", origin);
            Row("样本 C", origin + 4 * step);
            return output.Append("按住时长  ·  松手力度 → 触球力度  ·  离棒角度与初速。只试算当前草稿。").ToString();
        }
    }
}
