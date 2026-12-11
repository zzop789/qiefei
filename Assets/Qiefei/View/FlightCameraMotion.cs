using UnityEngine;

namespace Qiefei
{
    public readonly struct FlightCameraPose
    {
        public readonly float CenterX, CenterY, HalfHeight;
        public readonly float Trauma;
        public readonly Vector2 ImpactOffset;

        internal FlightCameraPose(float x, float y, float halfHeight, float trauma, Vector2 offset)
        {
            CenterX = x;
            CenterY = y;
            HalfHeight = halfHeight;
            Trauma = trauma;
            ImpactOffset = offset;
        }
    }

    // An absolute camera pose follows the display snapshot; impact is a separate local art-layer offset.
    public sealed class FlightCameraMotion
    {
        const float ImpactSeconds = .3f;
        const float LowSpeedFraction = 9f / 24.44f;
        readonly FlightSettings flight;
        float lastTime = float.NaN, impactTime = float.NegativeInfinity;
        float lead, zoom;

        public FlightCameraMotion(FlightSettings flight)
        {
            this.flight = flight;
        }

        public void Reset()
        {
            lastTime = float.NaN;
            impactTime = float.NegativeInfinity;
            lead = zoom = 0f;
        }

        public void OnFact(RunFrame committed, RunEvent fact)
        {
            // Successful bat contact and first contact with the ground each publish one event.
            // Release also sets RunFrame.Impact for the pose animation, so that level cannot gate shake.
            if (fact.Kind == EventKind.Hit || fact.Kind == EventKind.Land)
                impactTime = committed.Time;
        }

        public FlightCameraPose Sample(RunFrame displayed, float aspect, FlightCameraSettings settings, float fullSpeed)
        {
            float now = displayed.Time;
            bool atRest = displayed.Phase == RunPhase.Ready || displayed.Phase == RunPhase.Miss || displayed.Phase == RunPhase.Finished;
            if (atRest || now < lastTime - .05f) Reset();
            // A brief interpolation rewind when the player resumes must not advance either envelope twice.
            float dt = float.IsNaN(lastTime) ? 0f : Mathf.Max(0f, now - lastTime);
            if (float.IsNaN(lastTime) || now > lastTime) lastTime = now;

            float targetLead = 0f, targetZoom = 0f;
            if (displayed.Phase == RunPhase.Flight)
            {
                float speed = Mathf.Sqrt(displayed.Vx * displayed.Vx + displayed.Vy * displayed.Vy);
                float high = float.IsNaN(fullSpeed) ? 24.44f : Mathf.Clamp(fullSpeed, .1f, 100f);
                targetZoom = Mathf.InverseLerp(high * LowSpeedFraction, high, speed);
                targetLead = 2f * targetZoom - 1f;
            }
            float blend = 1f - Mathf.Exp(-dt / settings.EffectiveResponse);
            lead = Mathf.Lerp(lead, targetLead, blend);
            zoom = Mathf.Lerp(zoom, targetZoom, blend);

            float halfHeight = .5f * flight.ViewHeight * (1f + zoom * settings.EffectiveZoom);
            float halfWidth = halfHeight * Mathf.Max(.01f, aspect);
            // Centre the lead range on the original camera's 0.43..0.50 half-width composition.
            float baseLead = Mathf.Min(11f, .465f * halfWidth);
            float x = displayed.X + baseLead + 2f * halfWidth * settings.EffectiveLead * lead;
            float y = flight.HeightLimit - .4f * halfHeight;

            float age = lastTime - impactTime;
            float trauma = age >= 0f && age < ImpactSeconds - .000001f
                ? .4f * Mathf.Clamp01(1f - age / ImpactSeconds) : 0f;
            Vector2 offset = Vector2.zero;
            if (trauma > 0f)
            {
                var noise = new Vector2(GradientNoise(age * 24f + .29f), GradientNoise(age * 31f + 17.61f));
                offset = Vector2.ClampMagnitude(noise, 1f) * (settings.EffectiveImpact * trauma * trauma);
            }
            return new FlightCameraPose(x, y, halfHeight, trauma, offset);
        }

        // One-dimensional Perlin gradient noise. Hashing lattice gradients keeps the game's RNG untouched.
        static float GradientNoise(float x)
        {
            int cell = Mathf.FloorToInt(x);
            float t = x - cell;
            float fade = t * t * t * (t * (t * 6f - 15f) + 10f);
            return 2f * Mathf.Lerp(Gradient(cell) * t, Gradient(cell + 1) * (t - 1f), fade);
        }

        static float Gradient(int cell)
        {
            uint hash = unchecked((uint)cell * 0x9E3779B9u);
            return ((hash ^ (hash >> 15)) & 1u) == 0u ? 1f : -1f;
        }
    }
}
