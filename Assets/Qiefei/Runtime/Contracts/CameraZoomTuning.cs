using System;

namespace Qiefei
{
    // Flow: Balance.csv -> round snapshot -> View. The simulation never reads lens settings.
    [Serializable]
    public sealed class CameraZoomTuning
    {
        public float AccelerationSeconds = .12f, ExpandSeconds = .115f, ContractSeconds = .21f;
        // Input is m/s or signed m/s². Response is a fraction of the art director's widening limit.
        public ZoomPoint[] Speed = {
            new ZoomPoint(0, 0), new ZoomPoint(10, .14f), new ZoomPoint(20, .42f),
            new ZoomPoint(30, .67f), new ZoomPoint(40, .84f)
        };
        public ZoomPoint[] Acceleration = {
            new ZoomPoint(-200, -.45f), new ZoomPoint(-32, -.16f), new ZoomPoint(-5, -.028f),
            new ZoomPoint(0, 0), new ZoomPoint(5, .075f), new ZoomPoint(32, .25f), new ZoomPoint(200, .48f)
        };
    }

    [Serializable]
    public sealed class ZoomPoint
    {
        public float Input, Response;
        public ZoomPoint(float input, float response) { Input = input; Response = response; }
    }
}
