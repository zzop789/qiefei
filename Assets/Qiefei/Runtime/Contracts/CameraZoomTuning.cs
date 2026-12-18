using System;

namespace Qiefei
{
    // Flow: Balance.csv -> round snapshot -> View. The simulation never reads lens settings.
    [Serializable]
    public sealed class CameraZoomTuning
    {
        // Expand and contract times describe 50% travel for the damped lens, in seconds.
        public float AccelerationSeconds = .13f, ExpandSeconds = .15f, ContractSeconds = .22f;
        // Inputs are m/s or signed m/s². Responses share the maximum focal length reduction.
        public ZoomPoint[] Speed = {
            new ZoomPoint(0, 0), new ZoomPoint(35, .12f), new ZoomPoint(70, .44f),
            new ZoomPoint(100, .74f), new ZoomPoint(132, .86f)
        };
        public ZoomPoint[] Acceleration = {
            new ZoomPoint(-450, -.42f), new ZoomPoint(-65, -.115f), new ZoomPoint(-9, -.018f),
            new ZoomPoint(0, 0), new ZoomPoint(9, .04f), new ZoomPoint(65, .215f), new ZoomPoint(450, .5f)
        };
    }

    [Serializable]
    public sealed class ZoomPoint
    {
        public float Input, Response;
        public ZoomPoint(float input, float response) { Input = input; Response = response; }
    }
}
