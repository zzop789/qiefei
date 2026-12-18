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
        internal static RunFrame TryShot(RoundTuning draft, int ticks, float step)
        {
            var run = new PenguinRun(new ArcticCourse(13, draft), draft.Flight);
            for (int i = 0; i < ticks; i++)
                run.Step(step, new RunInput { Pressed = i == 0 });
            run.Step(step, new RunInput { Released = true });
            float end = run.Frame.SwingDelay + draft.Flight.SwingSeconds + step;
            while (run.Frame.Phase == RunPhase.Drop && run.Frame.PhaseTime < end)
                run.Step(step, default);
            return run.Frame;
        }

        internal static string Describe(RoundTuning draft)
        {
            float step = Time.fixedDeltaTime;
            float peak = draft.Flight.ChargeRiseSeconds;
            var output = new StringBuilder();
            void Row(string label, float held)
            {
                int ticks = Math.Max(1, (int)Math.Round(held / step, MidpointRounding.AwayFromZero));
                var sample = TryShot(draft, ticks, step);
                string result = sample.LaunchSpeed > 0
                    ? string.Format(CultureInfo.InvariantCulture, "{0:F1}°  /  {1:F1} m/s", sample.LaunchDegrees, sample.LaunchSpeed)
                    : "挥空";
                output.AppendFormat(CultureInfo.InvariantCulture, "{0}  {1:F2}s  ·  {2:F0}%  ·  延迟 {3:F3}s  ·  {4}\n",
                    label, ticks * step, sample.Charge * 100, sample.SwingDelay, result);
            }
            Row("上行", peak * .9f);
            Row("峰值", peak);
            Row("回弹", peak + draft.Flight.ChargeReturnSeconds * .1f);
            return output.Append("按当前物理步取最近松手时刻。试算只读取草稿。").ToString();
        }
    }
}
