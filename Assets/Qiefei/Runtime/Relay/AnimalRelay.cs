using System;
using System.Collections.Generic;
using static Qiefei.PenguinMotion;

namespace Qiefei
{
    // Owns capture eligibility, attachment history and actor-specific release velocities.
    // Jump: PenguinRun accepts the returned sample, changes phase and publishes the event once.
    internal sealed class AnimalRelay
    {
        const float Pi = (float)Math.PI;
        readonly ICourse course;
        readonly FlightSettings settings;
        readonly PenguinMotion motion;
        readonly RoundTuning defaults = new RoundTuning();
        RelayProfile Profile(AnimalKind kind) => course is IRelayCourse layout ? layout.Profile(kind) : defaults.Animal(kind);
        readonly List<int> awaitingSeparation = new List<int>(4);
        ActorSpec entryAnchor;
        float heldStartX, heldStartY, heldAngle, stackSpeed;

        internal AnimalRelay(ICourse course, FlightSettings settings, PenguinMotion motion)
        {
            this.course = course;
            this.settings = settings;
            this.motion = motion;
        }

        internal void Reset()
        {
            awaitingSeparation.Clear();
            (course as IRelayCourse)?.ResetActors();
        }

        // Return earliest entry in the moving anchors' frame; stable course order breaks exact ties.
        internal float FindContact(float cx0, float cy0, float cx1, float cy1, float t0, float t1, out ActorSpec caught)
        {
            float best = 2;
            caught = default;
            // Rows allow radii up to five metres. Expand the swept interval for contact and patrol offsets.
            int first = Math.Max(0, course.FirstNear(Math.Min(cx0, cx1) - 5f - BodySideRadius));
            int end = course is ICourseBounds bounds ? bounds.EndNear(Math.Max(cx0, cx1) + 5f + BodySideRadius) : first + 24;
            for (int index = first; index < end; index++)
            {
                ActorSpec b = course.ActorAt(index, t1);
                if (b.Kind == AnimalKind.None) break;
                ActorSpec a = course.ActorAt(index, t0);
                float radius = Math.Max(0, b.Radius) + BodySideRadius;
                if (awaitingSeparation.Contains(b.Index)) continue;
                float hit = CircleEntry(cx0 - a.X, cy0 - a.Y, cx1 - b.X, cy1 - b.Y, radius);
                if (hit < best)
                {
                    best = hit;
                    caught = b;
                }
            }
            return best;
        }

        internal RunFrame Attach(RunFrame f, ActorSpec actor)
        {
            entryAnchor = actor;
            heldStartX = f.X;
            heldStartY = f.Y;
            heldAngle = f.Angle;
            stackSpeed = Math.Max(5, Math.Abs(f.Vx) * 0.85f);
            f.HolderIndex = actor.Index;
            f.HolderKind = actor.Kind;
            f.Omega = f.LockRemaining = 0;
            f.GravityFree = false;
            return f;
        }

        internal RunFrame Carry(RunFrame f, float h)
        {
            AnimalKind kind = f.HolderKind;
            float duration = HoldDuration(kind);
            float p = Clamp(f.PhaseTime / duration, 0, 1);
            float previousX = f.X, previousY = f.Y;
            if (kind == AnimalKind.Penguin)
            {
                float next = Brake(stackSpeed, motion.SurfaceDrag(course.SurfaceAt(f.X)) * h);
                f.X += (stackSpeed + next) * h * 0.5f;
                stackSpeed = next;
                f.Y += (0.80f - f.Y) * Math.Min(1, h * 7);
                f.Angle -= WrapAngle(f.Angle) * Math.Min(1, h * 7);
            }
            else
            {
                ActorSpec now = course.ActorAt(f.HolderIndex, f.Time);
                float blend = p * p * (3 - 2 * p);
                float arc = (float)Math.Sin(Pi * p);
                float reach = kind == AnimalKind.Runner ? 0.6f : 1.30f;
                float lift = kind == AnimalKind.Elephant ? 1.25f : 0.34f;
                f.X = heldStartX + now.X - entryAnchor.X + reach * blend;
                f.Y = Math.Min(settings.HeightLimit, heldStartY + now.Y - entryAnchor.Y + lift * blend + 0.30f * arc);
                f.Angle = heldAngle - WrapAngle(heldAngle) * blend + arc * 0.30f;
            }
            f.Vx = (f.X - previousX) / h;
            f.Vy = (f.Y - previousY) / h;
            return f;
        }

        internal RunFrame Detach(RunFrame f, AnimalKind kind)
        {
            awaitingSeparation.Add(f.HolderIndex);
            if (kind == AnimalKind.Penguin) (course as IRelayCourse)?.ParkPenguin(f.HolderIndex, f.X - 0.10f);
            f.HolderIndex = -1;
            f.HolderKind = AnimalKind.None;
            f.LockRemaining = 0;
            if (kind == AnimalKind.Penguin)
            {
                // Stay in the air until the upper body actually descends back onto the terrain.
                f.Vx = stackSpeed;
                f.Vy = 0;
            }
            else
            {
                var profile = Profile(kind);
                float angle = profile.LaunchDegrees, speed = profile.LaunchSpeed;
                f.Vx = speed * (float)Math.Cos(angle * Pi / 180f);
                f.Vy = speed * (float)Math.Sin(angle * Pi / 180f);
            }
            f.Omega = kind == AnimalKind.Elephant ? 3.7f : kind == AnimalKind.Penguin ? 0f : -2.4f;
            f.Impact = 0.52f;
            return f;
        }

        // A second animal taking ownership cannot re-arm the first animal while its zone is still occupied.
        internal void CheckSeparation(RunFrame f)
        {
            if (awaitingSeparation.Count == 0) return;
            motion.BodyCenter(f.X, f.Y, f.Angle, out float x, out float y);
            for (int i = awaitingSeparation.Count - 1; i >= 0; i--)
            {
                ActorSpec actor = course.ActorAt(awaitingSeparation[i], f.Time);
                float releaseRadius = Math.Max(0, actor.Radius) + BodySideRadius + 0.20f;
                if (actor.Kind == AnimalKind.None || Length(actor.X - x, actor.Y - y) > releaseRadius)
                    awaitingSeparation.RemoveAt(i);
            }
        }

        // First crossing of a disk, in relative space. A stationary or already-overlapping pair is valid.
        static float CircleEntry(float x0, float y0, float x1, float y1, float radius)
        {
            float c = x0 * x0 + y0 * y0 - radius * radius;
            if (c <= 0) return 0;
            float dx = x1 - x0, dy = y1 - y0;
            float a = dx * dx + dy * dy, b = x0 * dx + y0 * dy;
            float disc = b * b - a * c;
            if (a < 1e-12f || b >= 0 || disc < 0) return 2;
            float t = (-b - (float)Math.Sqrt(disc)) / a;
            return t >= 0 && t <= 1 ? t : 2;
        }

        internal float HoldDuration(AnimalKind kind) => Profile(kind).HoldSeconds;
    }
}
