using System;

namespace Qiefei
{
    // Editable in the scene entry point. Height limit is the 70% line in world metres.
    [Serializable]
    public class FlightSettings
    {
        public float ViewBottom = -1.8f, ViewHeight = 14f;
        public float PivotForward = 0.18f, PivotUp = 0.02f;
        public float Gravity = 9.81f, MinimumLaunchSpeed = 14f, MaximumLaunchSpeed = 40f;
        // The release locks the needle. A rising/rebounding needle advances/delays the swing.
        public float ChargeRiseSeconds = 1.04f, ChargeReturnSeconds = .88f;
        public float DropToSwingSeconds = 1.04f, SwingSeconds = .34f;
        public float RiseAdvanceSeconds = .8f, ReboundDelaySeconds = .11f;
        public float ControlLock = 0.42f;
        public float TurnAcceleration = 38f, MaxAngularSpeed = 13f;
        // The two angular response gains are specified at ReferenceAirspeed (rad/s² and 1/s).
        public float ReferenceAirspeed = 26f, AlignmentTorque = 24f, AirAngularDamping = 6.5f;
        public float AlignmentSpeedPower = 2f, DampingSpeedPower = 2f, DragAreaPower = 1f;
        public float NoseDrag = 0.008f, SideDrag = 0.022f;
        public float StreamlineSpeed = 17.5f, MaintainGlideSpeed = 15f;
        public float EnterGlideDegrees = 22f, ExitGlideDegrees = 34f;
        public float IceDeceleration = 2.15f, SnowDeceleration = 4.6f, PowderDeceleration = 7.9f;
        public float HeightLimit => ViewBottom + ViewHeight * 0.7f;
    }
}
