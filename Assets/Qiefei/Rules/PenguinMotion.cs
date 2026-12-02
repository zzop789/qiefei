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
            float controllable = Math.Max(0, h - f.LockRemaining);
            f.LockRemaining = Math.Max(0, f.LockRemaining - h);
            f.Omega = Clamp(f.Omega + tilt * 13f * controllable, -13f, 13f);
            f.Omega /= 1f + 0.65f * h;
            f.Angle += f.Omega * h;
            float speed = Length(f.Vx, f.Vy);
            float dot = speed < 0.001f ? 0 :
                (f.Vx * (float)Math.Cos(f.Angle) + f.Vy * (float)Math.Sin(f.Angle)) / speed;
            f.Area = (float)Math.Sqrt(Math.Max(0, 1 - dot * dot));
            float threshold = settings.StreamlineSpeed * (f.GravityFree ? 0.92f : 1f);
            f.GravityFree = speed >= threshold && dot >= (f.GravityFree ? 0.88f : 0.95f);
            float drag = 1f / (1f + (0.007f + 0.024f * f.Area) * speed * h);
            f.Vx *= drag;
            f.Vy *= drag;
            if (!f.GravityFree) f.Vy -= settings.Gravity * h;
            f.X += f.Vx * h;
            f.Y += f.Vy * h;
            if (f.Y > settings.HeightLimit)
            {
                f.Y = settings.HeightLimit;
                f.Vy = Math.Min(0, f.Vy);
            }
            return f;
        }

        internal RunFrame Slide(RunFrame f, float h, SurfaceKind surface)
        {
            float next = Brake(f.Vx, SurfaceDeceleration(surface) * h);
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

        internal static float SurfaceDeceleration(SurfaceKind kind) => kind == SurfaceKind.Ice ? 2.15f : kind == SurfaceKind.Powder ? 7.9f : 4.6f;
        internal static float WrapAngle(float a) => (float)Math.Atan2(Math.Sin(a), Math.Cos(a));
        internal static float Brake(float v, float dv) => Math.Sign(v) * Math.Max(0, Math.Abs(v) - Math.Max(0, dv));
        internal static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
        internal static float Clamp(float x, float low, float high) => Math.Max(low, Math.Min(high, x));
    }
}
