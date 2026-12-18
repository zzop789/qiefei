using UnityEngine;

namespace Qiefei
{
    public readonly struct FlightCameraPose
    {
        public readonly float CenterX, CenterY, HalfHeight;
        public readonly float Trauma, ZoomFraction, SpeedChange;
        public readonly Vector2 ImpactOffset;

        internal FlightCameraPose(float x, float y, float halfHeight, float trauma, Vector2 offset,
            float zoomFraction, float speedChange)
        {
            CenterX = x;
            CenterY = y;
            HalfHeight = halfHeight;
            Trauma = trauma;
            ImpactOffset = offset;
            ZoomFraction = zoomFraction;
            SpeedChange = speedChange;
        }
    }

    // Flow: fixed motion snapshots -> speed and signed acceleration responses -> interpolated framing.
    // The presentation clock is read-only. Camera history never changes the rule height or the aiming point.
    public sealed class FlightCameraMotion
    {
        const float ImpactSeconds = .3f;
        const float LowSpeedFraction = 9f / 24.44f;
        readonly FlightSettings flight;
        CameraZoomTuning tuning;
        float lastTime, previousTime, impactTime;
        float lead, previousLead, zoom, previousZoom, speed, acceleration, previousAcceleration;

        public FlightCameraMotion(FlightSettings flight, CameraZoomTuning tuning = null)
        {
            this.flight = flight;
            BeginRound(tuning);
        }

        // Replaying with a draft and starting a new random course both discard the preceding lens history.
        public void BeginRound(CameraZoomTuning profile)
        {
            tuning = profile ?? new CameraZoomTuning();
            Reset();
        }

        public void Reset()
        {
            lastTime = previousTime = float.NaN;
            impactTime = float.NegativeInfinity;
            lead = previousLead = zoom = previousZoom = speed = acceleration = previousAcceleration = 0;
        }

        public void OnFact(RunFrame committed, RunEvent fact)
        {
            // Local recoil belongs to the actor and HUD. Zoom is driven by velocity for every handoff.
            if (fact.Kind == EventKind.Hit || fact.Kind == EventKind.Land)
                impactTime = committed.Time;
        }

        // Calls: DemoGame.FixedUpdate via ArcticStage. Integrate once per simulation step, even when
        // several steps fall in one rendered frame. Holding or pausing the same sample adds no impulse.
        public void Observe(RunFrame frame, FlightCameraSettings settings, float fullSpeed)
        {
            float now = frame.Time;
            if (now < lastTime - .05f || frame.Phase == RunPhase.Ready || frame.Phase == RunPhase.Miss)
                Reset();
            if (now <= lastTime) return;
            previousTime = lastTime;
            previousLead = lead;
            previousZoom = zoom;
            previousAcceleration = acceleration;
            float dt = float.IsNaN(lastTime) ? 0f : now - lastTime;
            lastTime = now;

            // Ignore the vertical drop before contact. Slide, carry and stack still have a real speed.
            bool travelling = frame.Phase == RunPhase.Flight || frame.Phase == RunPhase.Held ||
                frame.Phase == RunPhase.Stacked || frame.Phase == RunPhase.Slide;
            float nextSpeed = travelling ? Mathf.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy) : 0;
            if (dt <= 0) { speed = nextSpeed; return; }

            // Filter the derivative of scalar speed. Turning at a constant speed should not pump the lens.
            float raw = (nextSpeed - speed) / dt;
            speed = nextSpeed;
            acceleration = Mathf.Lerp(acceleration, raw, Blend(dt, tuning.AccelerationSeconds));
            float target = Mathf.Clamp01(Evaluate(tuning.Speed, speed) + Evaluate(tuning.Acceleration, acceleration));
            float seconds = target > zoom ? tuning.ExpandSeconds : tuning.ContractSeconds;
            zoom = Mathf.Lerp(zoom, target, Blend(dt, seconds));

            float high = float.IsNaN(fullSpeed) ? 34f : Mathf.Clamp(fullSpeed, .1f, 100f);
            // Ease back to a neutral composition at rest. A slow hop from a stacked slide must
            // not drag the horizon backwards faster than the actors travel.
            float low = high * LowSpeedFraction;
            float targetLead = frame.Phase == RunPhase.Flight
                ? (2f * Mathf.InverseLerp(low, high, speed) - 1f) * Mathf.Clamp01(speed / low) : 0;
            lead = Mathf.Lerp(lead, targetLead, Blend(dt, settings.EffectiveResponse));
        }

        // Between authored points use linear interpolation, beyond either end keep that endpoint.
        internal static float Evaluate(ZoomPoint[] points, float signal)
        {
            if (points == null || points.Length == 0) return 0;
            for (int i = 1; i < points.Length; i++)
                if (signal <= points[i].Input)
                    return Mathf.Lerp(points[i-1].Response, points[i].Response,
                        Mathf.InverseLerp(points[i-1].Input, points[i].Input, signal));
            return points[points.Length - 1].Response;
        }

        static float Blend(float dt, float seconds) =>
            1f - Mathf.Exp(-dt / (float.IsNaN(seconds) ? .15f : Mathf.Clamp(seconds, .01f, 3f)));

        // Offline stage previews can supply snapshots directly. Normal play only interpolates here.
        public FlightCameraPose Sample(RunFrame displayed, float aspect, FlightCameraSettings settings, float fullSpeed)
        {
            float now = displayed.Time;
            if (float.IsNaN(lastTime) || now > lastTime || now < lastTime - .05f)
                Observe(displayed, settings, fullSpeed);
            float mix = float.IsNaN(previousTime) ? 1f : Mathf.InverseLerp(previousTime, lastTime, now);
            float widening = Mathf.Lerp(previousZoom, zoom, mix) * settings.EffectiveZoom;
            float advance = Mathf.Lerp(previousLead, lead, mix);
            float halfHeight = .5f * flight.ViewHeight * (1f + widening);
            float halfWidth = halfHeight * Mathf.Max(.01f, aspect);
            // Reserve four metres behind the launch point for the batter on narrow displays.
            float baseLead = Mathf.Min(Mathf.Min(11f, .465f * halfWidth), Mathf.Max(0, halfWidth - 4f));
            float x = displayed.X + baseLead + 2f * halfWidth * settings.EffectiveLead * advance;
            // Solve the centre from the rule ceiling at exactly 70% of the new viewport height.
            float y = flight.HeightLimit - .4f * halfHeight;

            float age = now - impactTime;
            float trauma = age >= 0f && age < ImpactSeconds - .000001f
                ? .4f * Mathf.Clamp01(1f - age / ImpactSeconds) : 0f;
            Vector2 offset = Vector2.zero;
            if (trauma > 0f)
            {
                var noise = new Vector2(GradientNoise(age * 24f + .29f), GradientNoise(age * 31f + 17.61f));
                offset = Vector2.ClampMagnitude(noise, 1f) * (settings.EffectiveImpact * trauma * trauma);
            }
            return new FlightCameraPose(x, y, halfHeight, trauma, offset, widening,
                Mathf.Lerp(previousAcceleration, acceleration, mix));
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
