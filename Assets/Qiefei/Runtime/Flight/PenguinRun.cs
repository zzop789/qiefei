using System;
using System.Collections.Generic;
using static Qiefei.PenguinMotion;

namespace Qiefei
{
    // Flow: the fixed-step host sends input here; only this object commits P, its velocity and score.
    public sealed class PenguinRun
    {
        public const float BatPivotX = -1.55f, BatPivotY = 1.23f, BatLength = 1.47f;
        const float Pi = (float)Math.PI;
        readonly ICourse course;
        readonly FlightSettings settings;
        readonly List<RunEvent> events = new List<RunEvent>(5);
        readonly PenguinMotion motion;
        readonly AnimalRelay relay;
        readonly RunDistance distance = new RunDistance();
        // 上局目标属于当前回合，只有重开时才能换目标。
        ChaseGoal goal;
        RunFrame f;
        bool swinging;
        double heldSeconds, fallSeconds;
        float restTime, dropStartY;
        float SwingDuration => Math.Max(.05f, settings.SwingSeconds);

        // Snapshots are copies. The host consumes the per-step facts before the next call to Step.
        public RunFrame Frame => f;
        public IReadOnlyList<RunEvent> Events => events;

        public PenguinRun(ICourse course, FlightSettings settings, ChaseGoal goal = default)
        {
            this.course = course ?? throw new ArgumentNullException(nameof(course));
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            motion = new PenguinMotion(settings);
            relay = new AnimalRelay(course, settings, motion);
            this.goal = goal;
            Reset();
        }

        // Flow: RunFlow 完成新一局的存档读取后，与赛道一并重置。
        public void Reset(ChaseGoal next)
        {
            goal = next;
            Reset();
        }

        // A retry also resets capture eligibility, input latches and the previous round's high-water mark.
        public void Reset()
        {
            f = new RunFrame { Phase = RunPhase.Ready, Angle = -Pi / 2, HolderIndex = -1 };
            f.X = settings.PivotUp;
            f.Y = 7.8f - settings.PivotForward;
            f.Surface = course.SurfaceAt(f.X);
            swinging = false;
            heldSeconds = fallSeconds = 0;
            dropStartY = f.Y;
            relay.Reset();
            distance.Reset(f.X);
            restTime = 0;
            events.Clear();
        }

        // Jump: rendered club and launch contact both use this arc, measured from the same world pivot.
        public static void BatTip(float swing, out float x, out float y)
            => BatTip(swing, 0, out x, out y);

        public static void BatTip(float swing, float power, out float x, out float y)
        {
            float blend = Clamp(swing / .28f, 0, 1);
            float windup = power * (1 - blend * blend * (3 - 2 * blend));
            float angle = (-105f + Clamp(swing, 0, 1) * 143f - 107f * windup) * Pi / 180f;
            x = BatPivotX + BatLength * (float)Math.Cos(angle);
            y = BatPivotY + BatLength * (float)Math.Sin(angle);
        }

        // Subdivide fixed steps so a rotating club or a fast target cannot jump across the contact window.
        public void Step(float dt, RunInput input)
        {
            events.Clear();
            if (!(dt > 0) || float.IsInfinity(dt)) return;
            if (f.Phase == RunPhase.Ready && input.Pressed) Enter(RunPhase.Charging);
            if (f.Phase == RunPhase.Charging)
            {
                if (!input.Released)
                {
                    heldSeconds += dt;
                    f.PhaseTime = (float)heldSeconds;
                    new LaunchTiming.Stroke(settings, heldSeconds, 0).Publish(ref f, 0);
                    return;
                }
                // Only the start of the fall is known. Ignore later button edges during this attempt.
                Enter(RunPhase.Drop);
            }
            if (f.Phase == RunPhase.Ready || f.Phase == RunPhase.Finished || f.Phase == RunPhase.Miss) return;
            // The input edge belongs to the already committed pose. Never bank a press for a later
            // substep that might earn a turn, touch down or leave an animal's grip.
            float tilt = Clamp(input.Tilt, -1, 1);
            f.Stunts.ObserveTilt(tilt);
            if (input.Pressed) UseStunt();
            int count = Math.Max(1, (int)Math.Ceiling(dt * 180f));
            float h = dt / count;
            for (int i = 0; i < count; i++)
            {
                if (f.Phase == RunPhase.Finished || f.Phase == RunPhase.Miss) break;
                Advance(h, tilt);
            }
            f.Stunts.Offer(f.Phase, f.LockRemaining, settings.HeightLimit - f.Y, f.Vx, f.Vy);
        }

        // Both moves leave horizontal momentum and orientation intact. Normal air loads, the height
        // guard and swept contacts apply immediately, including the first substep off the snow.
        void UseStunt()
        {
            switch (f.Stunts.Spend(f.Time))
            {
                case StuntAction.WingFlap:
                    f.Vy += settings.FlapDeltaSpeed;
                    Emit(EventKind.WingFlap);
                    break;
                case StuntAction.BellyHop:
                    f.Vy = settings.BellyHopSpeed;
                    restTime = 0;
                    Enter(RunPhase.Flight);
                    Emit(EventKind.BellyHop);
                    break;
            }
        }

        void Advance(float h, float tilt)
        {
            if (f.Phase == RunPhase.Drop)
            {
                AdvanceDrop(h, tilt);
                return;
            }
            // A release between two sample times splits the interval so input reaches the very first
            // unheld fraction of the step. Never run carry physics on time owned by free flight.
            if (f.Phase == RunPhase.Held || f.Phase == RunPhase.Stacked)
            {
                float left = relay.HoldDuration(f.HolderKind) - f.PhaseTime;
                if (left <= 0.000001f) Release(f.HolderKind);
                else if (left < h - 0.000001f)
                {
                    Advance(left, tilt);
                    if (f.HolderIndex >= 0) Release(f.HolderKind);
                    Advance(h - left, tilt);
                    return;
                }
            }
            float t0 = f.Time, x0 = f.X, y0 = f.Y, a0 = f.Angle;
            relay.CheckSeparation(f);
            f.Time += h;
            f.PhaseTime += h;
            f.Impact = Math.Max(0, f.Impact - h * 4.2f);
            if (swinging) f.Swing = Math.Min(1, f.Swing + h / SwingDuration);

            switch (f.Phase)
            {
                case RunPhase.Flight:
                case RunPhase.Slide:
                    bool wasFlying = f.Phase == RunPhase.Flight;
                    // Fly integrates the unlocked fraction of the input. Keep that same boundary for turns.
                    float locked = f.LockRemaining;
                    if (wasFlying) f = motion.Fly(f, h, tilt); else Slide(h);
                    if (f.Phase != RunPhase.Finished)
                        ResolveTravel(t0, h, x0, y0, a0, wasFlying, locked, tilt);
                    break;
                case RunPhase.Held:
                case RunPhase.Stacked:
                    Carry(h);
                    break;
            }

            f.Surface = course.SurfaceAt(f.X);
            if (f.Phase != RunPhase.Charging && f.Phase != RunPhase.Drop && f.Phase != RunPhase.Miss)
            {
                f.Distance = distance.Record(f.X);
                // ResolveTravel 已裁掉碰撞以外的预测路径，只按真正达成的最远点判线。
                if (SnowChase.Commit(ref f, goal))
                {
                    restTime = 0;
                    Emit(EventKind.SnowBurst);
                }
            }
        }

        // The falling penguin stays head down. Find the earliest event within this substep,
        // then give any time after a hit to free flight without advancing the charge again.
        void AdvanceDrop(float h, float tilt)
        {
            float from = (float)fallSeconds;
            fallSeconds += h;
            float floor = motion.FloorY(f.Angle);
            float ground = settings.Gravity > 0
                ? (float)Math.Sqrt(2 * Math.Max(0, dropStartY - floor) / settings.Gravity)
                : float.PositiveInfinity;
            float end = Math.Min((float)fallSeconds, ground);
            var stroke = new LaunchTiming.Stroke(settings, heldSeconds, end);
            float contact = float.PositiveInfinity;
            if (stroke.Swing > 0 && f.Swing < 1)
            {
                motion.BodyCenter(f.X, dropStartY, f.Angle, out float cx, out float cy);
                contact = LaunchTiming.FirstContact(settings, heldSeconds, from, end, cx, cy);
            }
            bool hit = contact <= end;
            if (hit) stroke = new LaunchTiming.Stroke(settings, heldSeconds, contact);
            float elapsed = hit ? contact : end;
            f.PhaseTime = elapsed;
            f.Y = dropStartY - .5f * settings.Gravity * elapsed * elapsed;
            f.Vy = -settings.Gravity * elapsed;
            stroke.Publish(ref f, elapsed);
            if (!swinging && elapsed + .00001f >= f.SwingDelay)
            {
                swinging = true;
                Emit(EventKind.Swing, f.Charge);
            }
            if (hit)
            {
                Launch(stroke.TipX, stroke.TipY);
                float tail = Clamp((float)(fallSeconds - contact), 0, h);
                if (tail > 0) Advance(tail, tilt);
            }
            else if (end >= ground)
            {
                f.Y = floor;
                f.Vy = 0;
                Enter(RunPhase.Miss);
                Emit(EventKind.Miss);
            }
        }

        void Launch(float bx, float by)
        {
            motion.BodyCenter(f.X, f.Y, f.Angle, out _, out float cy);
            float ex = f.X - bx, ey = f.Y - by;
            float len = Length(ex, ey);
            if (len < .001f) { ex = 1; ey = 0; len = 1; f.LineDegrees = 0; }
            f.LaunchSpeed = settings.MinimumLaunchSpeed +
                (settings.MaximumLaunchSpeed - settings.MinimumLaunchSpeed) * f.Charge;
            f.LaunchDegrees = f.LineDegrees;
            f.Vx = f.LaunchSpeed * ex / len;
            f.Vy = f.LaunchSpeed * ey / len;
            f.Omega = 4.6f + 4f * f.Charge + 1.5f * (cy - by);
            f.LockRemaining = Math.Max(0, settings.ControlLock);
            f.Impact = 0.55f + f.Charge * 0.45f;
            distance.Reset(f.X);
            Enter(RunPhase.Flight);
            Emit(EventKind.Hit, f.Impact);
        }

        void Slide(float h)
        {
            f = motion.Slide(f, h, course.SurfaceAt(f.X));
            restTime = Math.Abs(f.Vx) < 0.025f ? restTime + h : 0;
            if (restTime >= 0.32f)
            {
                Enter(RunPhase.Finished);
                Emit(EventKind.Finish);
            }
        }

        // Compare ground and animal hits in the same time interval, including moving actor anchors.
        void ResolveTravel(float t0, float h, float x0, float y0, float a0, bool wasFlying, float locked, float tilt)
        {
            float ground = 2;
            if (wasFlying)
            {
                float low0 = y0 - motion.FloorY(a0), low1 = f.Y - motion.FloorY(f.Angle);
                if (low1 <= 0) ground = Clamp(low0 / Math.Max(0.00001f, low0 - low1), 0, 1);
            }
            motion.BodyCenter(x0, y0, a0, out float cx0, out float cy0);
            motion.BodyCenter(f.X, f.Y, f.Angle, out float cx1, out float cy1);
            float best = relay.FindContact(cx0, cy0, cx1, cy1, t0, f.Time, out var caught);
            // Clip both ends of the measured arc. The candidate pose beyond first contact is discarded,
            // even on landing where the slide pose can already be settling during the same fixed step.
            if (wasFlying && locked < h)
            {
                float end = Math.Min(1, Math.Min(best, ground));
                float free = Math.Max(0, end - locked / h);
                if (f.Stunts.Rotate((f.Angle - a0) * free, f.InputAcceleration, t0 + h * end))
                    Emit(EventKind.StuntReady);
            }
            if (best <= 1 && best <= ground)
            {
                f.X = x0 + (f.X - x0) * best;
                f.Y = y0 + (f.Y - y0) * best;
                f.Angle = a0 + (f.Angle - a0) * best;
                // Commit the contact before the carrier can bring P back inside this very substep.
                f.Distance = distance.Record(f.X);
                // 接力优先于推进，禁止携带期间重新获得水平推力。
                SnowChase.Interrupt(ref f, t0 + h * best);
                f.Stunts.OnCatch(tilt);
                Catch(course.ActorAt(caught.Index, t0 + h * best));
                // The capture origin is the real contact, rather than a forward snap to the anchor.
                float remaining = (1 - best) * h;
                if (remaining > 0) { f.PhaseTime = remaining; Carry(remaining); }
            }
            else if (ground <= 1)
            {
                f.X = x0 + (f.X - x0) * ground;
                f.Distance = distance.Record(f.X);
                // 着地先处理真实冲击和余步摩擦。Jump: SnowChase.Commit 只在尚有推进时间时重新离地。
                SnowChase.Interrupt(ref f, t0 + h * ground);
                f.Y = motion.FloorY(f.Angle);
                f.Omega = f.Vy = f.LockRemaining = 0;
                f.GravityFree = false;
                f.Stunts.ClearArc();
                restTime = 0;
                Enter(RunPhase.Slide);
                Emit(EventKind.Land);
                float remaining = (1 - ground) * h;
                if (remaining > 0) { f.PhaseTime = remaining; Slide(remaining); }
            }
        }

        void Catch(ActorSpec actor)
        {
            f = relay.Attach(f, actor);
            Enter(actor.Kind == AnimalKind.Penguin ? RunPhase.Stacked : RunPhase.Held);
            events.Add(new RunEvent(EventKind.Catch, actor.Kind));
        }

        void Carry(float h)
        {
            f = relay.Carry(f, h);
            if (f.PhaseTime >= relay.HoldDuration(f.HolderKind)) Release(f.HolderKind);
        }

        void Release(AnimalKind kind)
        {
            f = relay.Detach(f, kind);
            restTime = 0;
            Enter(RunPhase.Flight);
            // 即使交接恰在物理子步的起点，第一段自由飞行也能用完同一份奖励。
            SnowChase.Resume(ref f, goal);
            events.Add(new RunEvent(EventKind.Release, kind));
        }

        void Enter(RunPhase phase) { f.Phase = phase; f.PhaseTime = 0; }
        void Emit(EventKind kind, float strength = 1) => events.Add(new RunEvent(kind, AnimalKind.None, strength));
    }
}
