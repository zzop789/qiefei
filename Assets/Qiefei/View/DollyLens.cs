using UnityEngine;

namespace Qiefei
{
    // Flow: signed zoom response -> dolly distance + reciprocal field of view -> off-axis projection.
    // The camera looks horizontally along +Z from ground level. Every point on Y=0 shares one horizon.
    public readonly struct DollyLens
    {
        // Jump: HeroPenguinVisual renders its rotation pivot on this same plane.
        public const float FlightPlaneZ = -.38f;
        public readonly float FocusX, RestDistance, Distance, FieldOfView;
        public readonly float HalfWidth, HalfHeight, ShiftX, ShiftY;
        public float CameraZ => FlightPlaneZ - Distance;
        public float Shortening => 1f - Distance / RestDistance;

        // Scale the distance and the focal length together, keeping the height and width seen at the
        // hero exactly constant. A safety margin leaves the foremost ice in front of the near clip.
        internal DollyLens(float focusX, float aspect, FlightSettings flight, FlightCameraSettings settings,
            float response)
        {
            FocusX = focusX;
            HalfHeight = .5f * flight.ViewHeight;
            HalfWidth = HalfHeight * Mathf.Max(.01f, aspect);
            ShiftY = flight.ViewBottom + HalfHeight;
            float desired = (.465f + 2f * settings.EffectiveLead) * HalfWidth;
            ShiftX = Mathf.Min(desired, Mathf.Max(0, HalfWidth - 4f));
            RestDistance = Mathf.Max(10f, HalfHeight / Mathf.Tan(.5f * settings.EffectiveFieldOfView * Mathf.Deg2Rad));
            Distance = Mathf.Max(9f, RestDistance * (1f - Mathf.Clamp01(response) * settings.EffectiveZoom));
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
            camera.farClipPlane = Mathf.Max(120f, RestDistance + 60f);
            camera.projectionMatrix = Projection(camera.nearClipPlane, camera.farClipPlane);
        }
    }
}
