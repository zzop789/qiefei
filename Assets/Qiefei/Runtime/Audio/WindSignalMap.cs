using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("Qiefei.Rules.Tests")]

namespace Qiefei
{
    // Numeric channel values are stored by the original scene's Solo field.
    internal enum WindLayer
    {
        [InspectorName("全部")] All = -1,
        [InspectorName("风底")] Air = 0,
        [InspectorName("稳飞")] Steady = 1,
        [InspectorName("翻滚")] Roll = 2,
        [InspectorName("加速")] Rise = 3,
        [InspectorName("减速")] Brake = 4,
        [InspectorName("地表")] Ground = 5,
        [InspectorName("动作")] Actions = 6,
        [InspectorName("搞笑")] Comic = 7,
        // Keep saved Inspector solo indices stable when appending the airborne snow layer.
        [InspectorName("掠雪")] Skim = 8,
        [InspectorName("背景音乐")] Music = 9
    }

    // Flow: committed motion and event impulses -> per-layer gain and pitch. The mapper owns
    // the derivative history. WindSound owns playback, Inspector levels and envelope smoothing.
    internal sealed class WindSignalMap
    {
        bool flying, sliding, tracking;
        float previousSpeed, previousTime, filteredAcceleration, launchSurge;
        float area, strength, spin, aligned, pulse, rise, fall, roughness;
        float skim, horizontal;

        internal bool ClockRestarted(float time) => time < previousTime;

        // Pause, disable and retry start a new acceleration sample pair.
        internal void ResetTracking()
        {
            tracking = false;
            filteredAcceleration = launchSurge = 0f;
        }

        internal void Sample(RunFrame f, bool impulse, AnimationCurve speedToIntensity, float speedFilterSeconds,
            float speedScale = 1f, SnowTuning snow = null, float rushGain = 1f)
        {
            flying = f.Phase == RunPhase.Flight;
            sliding = f.Phase == RunPhase.Slide || f.Phase == RunPhase.Stacked;
            float speed = Mathf.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy);
            // Existing authored curves end at the earlier reference speed. Scale only the signal
            // and its derivative. The physical air vector still determines heading and alignment.
            float signalSpeed = speed * speedScale;
            float elapsed = f.Time - previousTime;
            // A discrete launch is not a continuous derivative. Give real speed gains a decaying
            // gust without retriggering on a phase change, pause, or near-constant stack release.
            if (!flying || elapsed < 0f || elapsed > .25f) launchSurge = 0;
            else if (impulse)
                launchSurge = Mathf.InverseLerp(1f, 22f, signalSpeed - previousSpeed);
            else launchSurge *= 1f - Response(elapsed, speedFilterSeconds);
            if (!flying || !tracking || impulse || elapsed < 0f || elapsed > 0.25f)
                filteredAcceleration = 0f;
            else if (elapsed > 0.0001f)
            {
                float derivative = Mathf.Clamp((signalSpeed - previousSpeed) / elapsed, -45f, 45f);
                filteredAcceleration = Mathf.Lerp(filteredAcceleration, derivative, Response(elapsed, speedFilterSeconds));
            }
            previousSpeed = signalSpeed;
            previousTime = f.Time;
            tracking = flying;

            area = Mathf.Clamp01(f.Area);
            strength = Mathf.Clamp01(speedToIntensity.Evaluate(signalSpeed));
            spin = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 7f, Mathf.Abs(f.Omega)));
            aligned = Mathf.Clamp01((f.Vx * Mathf.Cos(f.Angle) + f.Vy * Mathf.Sin(f.Angle)) / Mathf.Max(speed, 0.1f));
            pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(f.Angle), 4f);
            rise = Mathf.Max(launchSurge, Mathf.InverseLerp(0.65f, 10f, filteredAcceleration));
            // 达到全速后加速度归零，实录风层维持推进感，尾音按实际中断时刻衰减。
            if (flying && f.Chase.Started)
                rise = Mathf.Max(rise, .76f * rushGain * f.Chase.ContactFade(f.Time) * Mathf.Exp(-4f * f.Chase.Tail(f.Time)));
            fall = Mathf.InverseLerp(0.8f, 13f, -filteredAcceleration);
            roughness = f.Surface == SurfaceKind.Ice ? 0.48f : f.Surface == SurfaceKind.Powder ? 1.0f : 0.75f;
            // Flow: altitude changes the nearby air, never the continuous high-altitude wind.
            // A steep launch leaves the snow quickly. A fast low pass is audible even before touchdown.
            horizontal = Mathf.Clamp01(Mathf.Abs(f.Vx) * speedScale / 28f);
            skim = flying && snow != null ? snow.Proximity(f.Y) * Mathf.Sqrt(horizontal) *
                Mathf.Lerp(1f, .18f, Mathf.InverseLerp(0f, 14f, f.Vy)) : 0f;
        }

        // Keep the public Inspector level in the original signal chain before the audio envelope.
        internal void GetTarget(WindLayer layer, float level, out float gain, out float pitch)
        {
            switch (layer)
            {
                case WindLayer.Air:
                    gain = flying ? strength * level : sliding ? strength * level * 0.20f : 0f;
                    pitch = 0.69f + 0.78f * strength + 0.10f * area;
                    return;
                case WindLayer.Steady:
                    gain = flying ? level * strength * (1f - spin) * (0.28f + 0.72f * aligned) : 0f;
                    pitch = 0.83f + strength * 0.37f;
                    return;
                case WindLayer.Roll:
                    gain = flying ? level * spin * (0.2f + 0.8f * strength) * (0.07f + 0.93f * pulse) : 0f;
                    pitch = 0.85f + 0.38f * strength + 0.12f * pulse;
                    return;
                case WindLayer.Rise:
                    gain = flying ? level * rise : 0f;
                    pitch = 0.78f + 0.75f * strength + 0.25f * rise;
                    return;
                case WindLayer.Brake:
                    gain = flying ? level * fall : 0f;
                    pitch = 0.75f + 0.40f * strength - 0.10f * fall;
                    return;
                case WindLayer.Ground:
                    gain = sliding ? level * Mathf.Sqrt(strength) * roughness : 0f;
                    pitch = 0.63f + 0.48f * strength + (1f - roughness) * 0.28f;
                    return;
                case WindLayer.Skim:
                    gain = level * skim;
                    pitch = .76f + .42f * horizontal;
                    return;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(layer), layer, "Expected a looping sound layer.");
            }
        }

        internal static float Response(float dt, float seconds) =>
            seconds <= 0f ? 1f : 1f - Mathf.Exp(-dt / seconds);
    }
}
