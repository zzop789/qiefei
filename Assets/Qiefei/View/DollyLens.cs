using UnityEngine;

namespace Qiefei
{
    // Flow: displayed swing and signed speed response -> subject framing and dolly distance -> off-axis projection.
    // The camera looks horizontally along +Z from ground level. Every point on Y=0 shares one horizon.
    public readonly struct DollyLens
    {
        // Jump: HeroPenguinVisual renders its rotation pivot on this same plane.
        public const float FlightPlaneZ = -.38f;
        public readonly float FocusX, RestDistance, Distance, FieldOfView;
        public readonly float HalfWidth, HalfHeight, ShiftX, ShiftY;
        public float CameraZ => FlightPlaneZ - Distance;
        public readonly float ReferenceHeight, RestHalfHeight, Magnification, SwingWeight, SpeedZoom;

        // The close-up follows the visible club only. No charge value, estimated contact or release cue
        // enters the lens. ShotTime stops at contact, unlike PhaseTime which resets at every relay.
        static float SwingFraming(RunFrame frame, float duration, out float handoff)
        {
            bool before = frame.Phase == RunPhase.Ready || frame.Phase == RunPhase.Charging ||
                frame.Phase == RunPhase.Drop || frame.Phase == RunPhase.Miss;
            float remaining = 1f - Mathf.Clamp01((frame.Time - frame.ShotTime) / duration);
            handoff = before ? 0f : frame.LaunchSpeed <= 0 ? 1f :
                Mathf.SmoothStep(0f, 1f, 1f - remaining * remaining);
            float rise = Mathf.SmoothStep(0f, 1f, frame.Swing / .38f);
            float followThrough = before ? Mathf.SmoothStep(0f, 1f, (frame.Swing - .62f) / .38f) : 0f;
            return rise * (1f - followThrough);
        }

        // The rule ceiling is fixed in metres. Ease out the extra magnification as the real pivot
        // approaches its 70% line. Both value and slope match where half of the headroom is used.
        static float FitHeight(float wanted, float heightFraction)
        {
            float y = Mathf.Clamp01(heightFraction);
            float extra = y * (wanted - 1f);
            float room = 1f - y;
            if (extra <= .5f * room) return wanted;
            return 1f + room * (1f - .25f * room / extra) / y;
        }

        internal DollyLens(RunFrame frame, float aspect, FlightSettings flight, FlightCameraSettings settings,
            float response, float follower)
        {
            FocusX = frame.X;
            ReferenceHeight = flight.ViewHeight;
            aspect = Mathf.Max(.01f, aspect);
            float gain = settings.EffectiveZoom;
            SpeedZoom = Mathf.Clamp01(response) * gain;
            float idle = 1f + .4f * gain;
            float close = idle * (1f + settings.EffectiveCloseUp);
            float swing = SwingFraming(frame, settings.EffectiveRelease, out float handoff);
            SwingWeight = swing * (1f - handoff);
            // Blend the field width, so the ground begins opening immediately after contact.
            float strikeScale = Mathf.Lerp(idle, close, swing);
            float speedScale = 1f + gain - SpeedZoom;
            float requested = 1f / Mathf.Lerp(1f / strikeScale, 1f / speedScale, handoff);

            // Reserve space for the batter once per aspect, never pan left and right during a swing.
            const float leftMargin = 3.55f;
            float width = ReferenceHeight * aspect;
            float maximum = Mathf.Min(Mathf.Max(close, 1f + gain), Mathf.Max(1f, .44f * width / leftMargin));
            float pivotX = Mathf.Clamp(.2675f - settings.EffectiveLead,
                Mathf.Min(.44f, leftMargin * maximum / width), .44f);
            float wanted = Mathf.Min(requested, maximum);
            Magnification = FitHeight(wanted, frame.Y / Mathf.Max(.01f, flight.HeightLimit));
            HalfHeight = .5f * ReferenceHeight / Magnification;
            HalfWidth = HalfHeight * aspect;
            ShiftY = (.5f * ReferenceHeight + flight.ViewBottom) / Magnification;
            ShiftX = (1f - 2f * pivotX) * HalfWidth;

            float standby = Mathf.Min(idle, maximum);
            RestHalfHeight = .5f * ReferenceHeight / standby;
            RestDistance = Mathf.Max(10f, RestHalfHeight /
                Mathf.Tan(.5f * settings.EffectiveFieldOfView * Mathf.Deg2Rad));

            // Jump: FlightCameraMotion integrates both stages of the same damped response. When the
            // height guard forces the view open faster than the second stage, draw on the first one
            // for depth only. Otherwise a steep launch makes the distant skyline shrink then rebound.
            float constrained = Mathf.Clamp01((wanted - Magnification) / Mathf.Max(.06f, wanted - 1f));
            float advance = .70f * constrained * Mathf.Max(0f, follower - response);
            float travel = 2f * settings.EffectiveDepth * gain * (response + advance - .4f) * handoff;
            // A close-up is mostly physical travel. In flight the speed signal owns that travel,
            // leaving the FOV to accommodate most of the extra space required by altitude.
            float share = Mathf.Lerp(.64f, .20f, handoff);
            float dolly = RestDistance * Mathf.Pow(standby / Magnification, share) * Mathf.Exp(travel);
            Distance = Mathf.Max(9f, dolly);
            FieldOfView = 2f * Mathf.Atan(HalfHeight / Distance) * Mathf.Rad2Deg;
        }

        // Distance ratio gives the width of a slice of the frustum relative to the flight plane.
        public float ScaleAt(float worldZ) => 1f + (worldZ - FlightPlaneZ) / Distance;
        public float RestScaleAt(float worldZ) => 1f + (worldZ - FlightPlaneZ) / RestDistance;

        // Shift the optical axis to the penguin's ground point. Tilting the camera would move the
        // horizon when the lens changes. No shake, character scaling or camera feedback into Rules.
        public Matrix4x4 Projection(float near, float far)
        {
            float factor = near / Distance;
            return Matrix4x4.Frustum((ShiftX - HalfWidth) * factor, (ShiftX + HalfWidth) * factor,
                (ShiftY - HalfHeight) * factor, (ShiftY + HalfHeight) * factor, near, far);
        }

        // Calls: ArcticStage.Present once per displayed pose. The explicit matrix applies only the
        // asymmetric framing. Its focal length is the same as the Camera's standard fieldOfView.
        internal void Apply(Camera camera)
        {
            camera.transform.SetPositionAndRotation(new Vector3(FocusX, 0, CameraZ), Quaternion.identity);
            camera.fieldOfView = FieldOfView;
            camera.farClipPlane = Mathf.Max(120f, Distance + 60f);
            camera.projectionMatrix = Projection(camera.nearClipPlane, camera.farClipPlane);
        }
    }
}
