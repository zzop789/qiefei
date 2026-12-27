using UnityEngine;

namespace Qiefei
{
    // One voice per continuously looping field take. A fading voice keeps its last audible pitch.
    // This prevents the carried speed of a runner being applied to the tail of a high-speed gust.
    internal struct WindVoice
    {
        internal float Gain { get; private set; }
        internal float Pitch { get; private set; }

        internal void Step(float gain, float pitch, float dt, float gainSeconds, float pitchSeconds)
        {
            if (gain > 0)
                Pitch = Gain < .0001f ? pitch : Mathf.Lerp(Pitch, pitch, WindSignalMap.Response(dt, pitchSeconds));
            Gain = Mathf.Lerp(Gain, gain, WindSignalMap.Response(dt, gainSeconds));
            if (gain == 0 && Gain < .0001f) Gain = 0;
        }
    }

    // Keep a short peak for a real contact, ramp into the duck and let go progressively.
    // Sampling the last airborne vertical speed avoids using the already-zeroed landing velocity.
    internal struct WindContact
    {
        float envelope, approach;
        internal float Duck { get; private set; }
        internal float TouchLevel => Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(1.5f, 15f, approach));

        internal void Trigger(EventKind kind, float strength, float depth)
        {
            if (kind != EventKind.Hit && kind != EventKind.Catch && kind != EventKind.Land) return;
            float weight = kind == EventKind.Land ? .28f * TouchLevel : kind == EventKind.Catch ? .76f : 1;
            envelope = Mathf.Max(envelope, weight * Mathf.Clamp01(strength) * Mathf.Clamp01(depth));
        }

        internal void Step(RunFrame frame, float dt, float attack, float recovery)
        {
            approach = frame.Phase == RunPhase.Flight ? Mathf.Max(0, -frame.Vy) : 0;
            Duck = Mathf.Lerp(Duck, envelope, WindSignalMap.Response(dt, attack));
            envelope *= 1 - WindSignalMap.Response(dt, recovery);
            if (Duck < .0001f && envelope < .0001f) Duck = envelope = 0;
        }
    }

    // This envelope alone runs on unscaled time. Pause never advances the flight or acceleration filters.
    internal struct WindFader
    {
        float closed;
        internal bool Silent => closed >= 1;
        internal float Output => 1 - Mathf.SmoothStep(0, 1, closed);

        internal bool Step(bool paused, float dt, float fadeSeconds)
        {
            float target = paused ? 1 : 0;
            if (closed == target) return false;
            closed = Mathf.MoveTowards(closed, target, dt / Mathf.Max(.01f, fadeSeconds));
            return true;
        }
    }
}
