using System;

namespace Qiefei
{
    // Integrates a candidate pose. PenguinRun commits it only up to the first accepted contact.
    internal sealed class PenguinMotion
    {
        internal const float BodyLengthRadius = 0.61f, BodySideRadius = 0.34f;
        readonly FlightSettings settings;

        internal PenguinMotion(FlightSettings settings) => this.settings = settings;

        internal RunFrame Fly(RunFrame f, float h, float tilt)
        {
            // Air loads use the orientation and relative wind at the beginning of the substep.
            // Gravity can rotate the flight path; drag parallel to that path cannot.
            float speed = Length(f.Vx, f.Vy);
            float pathAngle = speed > 0.001f ? (float)Math.Atan2(f.Vy, f.Vx) : f.Angle;
            f.AttackAngle = WrapAngle(f.Angle - pathAngle);
            float sinAttack = (float)Math.Sin(f.AttackAngle);
            f.Area = Math.Abs(sinAttack);
            float thresholdSpeed = f.GravityFree ? settings.MaintainGlideSpeed : settings.StreamlineSpeed;
            float thresholdDegrees = f.GravityFree ? settings.ExitGlideDegrees : settings.EnterGlideDegrees;
            f.GravityFree = speed > 0.001f && speed >= thresholdSpeed &&
                            Math.Abs(f.AttackAngle) <= thresholdDegrees * (Math.PI / 180.0);
            float gravity = f.GravityFree ? 0 : settings.Gravity;
            float pathRate = speed > 1f ? -gravity * f.Vx / (speed * speed) : 0;

            float controllable = Math.Max(0, h - f.LockRemaining);
            f.LockRemaining = Math.Max(0, f.LockRemaining - h);
            f.InputAcceleration = tilt * settings.TurnAcceleration * (controllable / h);
            float speedRatio = speed / Math.Max(0.01f, settings.ReferenceAirspeed);
            f.AlignmentAcceleration = -settings.AlignmentTorque * Response(speedRatio, settings.AlignmentSpeedPower) * sinAttack;
            float damping = settings.AirAngularDamping * Response(speedRatio, settings.DampingSpeedPower);
            // Implicit damping stays stable across substep sizes; release contributes zero input torque.
            float freeOmega = (f.Omega + h * (f.InputAcceleration + f.AlignmentAcceleration + damping * pathRate))
                / (1f + h * damping);
            f.DampingAcceleration = -damping * (freeOmega - pathRate);
            f.Omega = Clamp(freeOmega, -settings.MaxAngularSpeed, settings.MaxAngularSpeed);
            f.Angle += f.Omega * h;

            float dragCoefficient = settings.NoseDrag + (settings.SideDrag - settings.NoseDrag) * Response(f.Area, settings.DragAreaPower);
            float drag = 1f / (1f + dragCoefficient * speed * h);
            f.DragAcceleration = speed * speed * dragCoefficient * drag;
            f.Vx *= drag;
            f.Vy = f.Vy * drag - gravity * h;
            f.Y += f.Vy * h;
            f.CeilingContact = f.Y > settings.HeightLimit;
            if (f.CeilingContact)
            {
                f.Y = settings.HeightLimit;
                f.Vy = Math.Min(0, f.Vy);
            }
            // Calls: 在限高之后只抵消使合速度低于目标的损失，仍要真实扫过所有接力点。
            if (f.Chase.Active(f.Time - .5f * h)) SnowChase.Sustain(ref f);
            f.X += f.Vx * h;
            return f;
        }

        internal RunFrame Slide(RunFrame f, float h, SurfaceKind surface)
        {
            float next = Brake(f.Vx, SurfaceDrag(surface) * h);
            f.X += (f.Vx + next) * 0.5f * h;
            f.Vx = next;
            f.Vy = 0;
            f.Angle -= WrapAngle(f.Angle) * Math.Min(1, h * 8f);
            f.Y = FloorY(f.Angle);
            return f;
        }

        // Convert the pivot back to the torso centre for the collision proxy and rotated ground support.
        internal void BodyCenter(float x, float y, float angle, out float cx, out float cy)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            cx = x - settings.PivotForward * c + settings.PivotUp * s;
            cy = y - settings.PivotForward * s - settings.PivotUp * c;
        }

        internal float FloorY(float angle)
        {
            float s = (float)Math.Sin(angle), c = (float)Math.Cos(angle);
            return settings.PivotForward * s + settings.PivotUp * c +
                Length(BodyLengthRadius * s, BodySideRadius * c);
        }

        internal float SurfaceDrag(SurfaceKind kind) => kind == SurfaceKind.Ice ? settings.IceDeceleration :
            kind == SurfaceKind.Powder ? settings.PowderDeceleration : settings.SnowDeceleration;
        // Power curves meet at the reference airspeed and have zero output in still air.
        static float Response(float ratio, float power) => power == 2f ? ratio * ratio :
            power == 1f ? ratio : (float)Math.Pow(ratio, Math.Max(0.1f, power));
        internal static float WrapAngle(float a) => (float)Math.Atan2(Math.Sin(a), Math.Cos(a));
        internal static float Brake(float v, float dv) => Math.Sign(v) * Math.Max(0, Math.Abs(v) - Math.Max(0, dv));
        internal static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
        internal static float Clamp(float x, float low, float high) => Math.Max(low, Math.Min(high, x));
    }
}
