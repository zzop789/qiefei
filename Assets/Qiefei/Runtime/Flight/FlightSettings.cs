using System;

namespace Qiefei
{
    // Editable in the scene entry point. Height limit is the 70% line in world metres.
    [Serializable]
    public class FlightSettings
    {
        public float ViewBottom = -1.8f, ViewHeight = 14f;
        public float PivotForward = 0.18f, PivotUp = 0.02f;
        public float Gravity = 9.81f, MinimumLaunchSpeed = 10f, MaximumLaunchSpeed = 25f;
        public float ControlLock = 0.48f, StreamlineSpeed = 12f;
        public float HeightLimit => ViewBottom + ViewHeight * 0.7f;
    }
}
