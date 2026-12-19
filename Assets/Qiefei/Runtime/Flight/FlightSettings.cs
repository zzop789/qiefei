using System;

namespace Qiefei
{
    // Editable in the scene entry point. Height limit is the 70% line in world metres.
    [Serializable]
    public class FlightSettings
    {
        public float ViewBottom = -2.7f, ViewHeight = 21f;
        public float PivotForward = 0.18f, PivotUp = 0.02f;
        public float Gravity = 9.81f, MinimumLaunchSpeed = 40f, MaximumLaunchSpeed = 132f;
        // The wave continues through the fall. The two offsets shape the live stroke on each half-cycle.
        public float ChargeRiseSeconds = 2.24f, ChargeReturnSeconds = .88f;
        public float DropToSwingSeconds = 1.04f, SwingSeconds = .34f;
        public float RiseAdvanceSeconds = .4f, ReboundDelaySeconds = .038f;
        public float ControlLock = 0.42f;
        public float TurnAcceleration = 38f, MaxAngularSpeed = 13f;
        // The two angular response gains are specified at ReferenceAirspeed (rad/s² and 1/s).
        public float ReferenceAirspeed = 92f, AlignmentTorque = 24f, AirAngularDamping = 6.5f;
        public float AlignmentSpeedPower = 2f, DampingSpeedPower = 2f, DragAreaPower = 1f;
        // Long-range tuning is expressed in true metres. Speed still decays with projected area.
        public float NoseDrag = 0.00114f, SideDrag = 0.0039f;
        public float StreamlineSpeed = 82f, MaintainGlideSpeed = 73f;
        public float EnterGlideDegrees = 22f, ExitGlideDegrees = 34f;
        public float IceDeceleration = 2.15f, SnowDeceleration = 4.6f, PowderDeceleration = 7.9f;
        // Upward change of speed in flight and initial upward speed on snow, both in m/s.
        public float FlapDeltaSpeed = 17f, BellyHopSpeed = 9f;
        public float HeightLimit => ViewBottom + ViewHeight * 0.7f;
    }
}
