using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    public sealed class FlightCameraTests
    {
        const float FullSpeed = 132f, Aspect = 16f / 9f;
        readonly FlightSettings flight = new FlightSettings();
        readonly FlightCameraSettings settings = new FlightCameraSettings();

        static RunFrame Frame(float t, float speed, RunPhase phase = RunPhase.Flight)
        {
            return new RunFrame { Time = t, X = 32f, Vx = speed, Phase = phase };
        }

        // Verify the actual asymmetric projection, including the horizon at multiple physical depths.
        [TestCase(0f, 0f)]
        [TestCase(35f, .12f)]
        [TestCase(70f, .44f)]
        [TestCase(100f, .74f)]
        [TestCase(132f, .86f)]
        public void SpeedChangesProjectedSizeWithoutHorizonOrHorizontalDrift(float speed, float response)
        {
            var motion = new FlightCameraMotion(flight);
            motion.Sample(Frame(0, speed), Aspect, settings);
            var f = Frame(5f, speed);
            var pose = motion.Sample(f, Aspect, settings);
            var lens = pose.Lens;
            Assert.That(pose.ZoomFraction, Is.EqualTo(settings.ZoomFraction * response).Within(.00001f));
            Assert.That(flight.ViewHeight / (2f * pose.HalfHeight),
                Is.EqualTo(1f + settings.ZoomFraction * (1f - response)).Within(.00001f));
            Assert.That(lens.Distance * Mathf.Tan(lens.FieldOfView * Mathf.Deg2Rad * .5f),
                Is.EqualTo(pose.HalfHeight).Within(.00001f));
            Matrix4x4 projection = lens.Projection(.1f, 120f);
            Vector3 Project(float y, float depth) => .5f * (Vector3.one +
                projection.MultiplyPoint(new Vector3(0, y, lens.CameraZ - depth)));
            foreach (float z in new[] {-6.5f, DollyLens.FlightPlaneZ, 0f, 11f, 21f, 40f})
                Assert.That(Project(0, z).y, Is.EqualTo(-flight.ViewBottom / flight.ViewHeight).Within(.00001f));
            var basePoint = Project(0, DollyLens.FlightPlaneZ);
            Assert.That(basePoint.x, Is.EqualTo(.2675f - settings.LeadFraction).Within(.00001f));
            Assert.That((Project(1, DollyLens.FlightPlaneZ).y - basePoint.y) * flight.ViewHeight,
                Is.EqualTo(lens.Magnification).Within(.00001f));
            Assert.That(pose.ImpactOffset, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void FastFlightPullsBackAndShowsMoreCourseWithRealParallax()
        {
            var motion = new FlightCameraMotion(flight);
            var slow = motion.Sample(Frame(0f, FullSpeed), Aspect, settings).Lens;
            var fast = motion.Sample(Frame(2f, FullSpeed), Aspect, settings).Lens;
            Assert.That(fast.Distance, Is.GreaterThan(slow.Distance * 1.2f));
            Assert.That(fast.FieldOfView, Is.LessThan(slow.FieldOfView - 3f));
            Assert.That(fast.HalfWidth, Is.GreaterThan(slow.HalfWidth * 1.4f));
            Assert.That(fast.ScaleAt(21), Is.LessThan(slow.ScaleAt(21)));
            Assert.That(fast.ScaleAt(-6.5f), Is.GreaterThan(slow.ScaleAt(-6.5f)));
            Assert.That(fast.ScaleAt(DollyLens.FlightPlaneZ), Is.EqualTo(1));
        }

        [Test]
        public void CruiseAtTheCeilingStillShowsPerspectiveChangeWithoutVerticalDrift()
        {
            DollyLens Level(float speed)
            {
                var camera = new FlightCameraMotion(flight);
                var f = Frame(0f, speed);
                f.Y = flight.HeightLimit;
                camera.Observe(f);
                f.Time = 4f;
                var lens = camera.Sample(f, Aspect, settings).Lens;
                Assert.That(.5f + (f.Y - lens.ShiftY) / (2f * lens.HalfHeight),
                    Is.EqualTo(.7f).Within(.00001f));
                return lens;
            }
            var quick = Level(100f);
            var braking = Level(70f);
            Assert.That(quick.Distance, Is.GreaterThan(braking.Distance * 1.25f));
            Assert.That(braking.ScaleAt(21) / quick.ScaleAt(21), Is.GreaterThan(1.10f));
            Assert.That(braking.ScaleAt(-6.5f) / quick.ScaleAt(-6.5f), Is.LessThan(.94f));
        }

        [TestCase(16f / 9f)]
        [TestCase(9f / 16f)]
        [TestCase(1f)]
        [TestCase(21f / 9f)]
        public void ActualPivotFitsBelowSeventyPercentAndReachesItAtTheCeiling(float aspect)
        {
            var motion = new FlightCameraMotion(flight);
            var frame = Frame(0f, 0f, RunPhase.Drop);
            float anchor = motion.Sample(frame, aspect, settings).Lens.ShiftX;
            anchor /= motion.Sample(frame, aspect, settings).Lens.HalfWidth;
            frame.Swing = .45f;
            float lastY = 0;
            for (int i = 0; i <= 240; i++)
            {
                frame.Y = flight.HeightLimit * i / 240;
                var lens = motion.Sample(frame, aspect, settings).Lens;
                var projected = .5f * (Vector3.one + lens.Projection(.1f, 120f)
                    .MultiplyPoint(new Vector3(0, frame.Y, -lens.Distance)));
                Assert.That(projected.x, Is.EqualTo(.5f - .5f * anchor).Within(.00001f));
                Assert.That(lens.HalfWidth - lens.ShiftX, Is.GreaterThanOrEqualTo(3.5499f));
                Assert.That(projected.y, Is.InRange(lastY - .00001f, .70001f));
                lastY = projected.y;
            }
            Assert.That(lastY, Is.EqualTo(.7f).Within(.00001f));
        }

        [Test]
        public void CloseUpFollowsOnlyTheVisibleSwingAndReleasesOnce()
        {
            var motion = new FlightCameraMotion(flight);
            var f = Frame(0, 0, RunPhase.Ready);
            f.Y = 7.62f;
            DollyLens Sample() => motion.Sample(f, Aspect, settings).Lens;
            var idle = Sample();
            f.Phase = RunPhase.Charging;
            for (int i = 0; i <= 80; i++)
            {
                f.Time = i * .04f;
                f.Charge = Mathf.PingPong(f.Time, 1f);
                Assert.AreEqual(idle.Distance, Sample().Distance);
            }
            f.Phase = RunPhase.Drop;
            f.Time = 4f;
            f.Y = 2f;
            f.Vy = -10;
            Assert.AreEqual(idle.Magnification, Sample().Magnification);
            f.Swing = .2f;
            var halfway = Sample();
            f.Swing = .47f;
            var close = Sample();
            Assert.That(halfway.Distance, Is.InRange(close.Distance, idle.Distance));
            Assert.That(close.Magnification, Is.GreaterThan(idle.Magnification * 1.7f));
            f.Phase = RunPhase.Flight;
            f.LaunchSpeed = f.Vx = FullSpeed;
            f.ShotTime = f.Time;
            Assert.AreEqual(close.Magnification, Sample().Magnification);
            float last = close.Magnification;
            for (int i = 1; i < 20; i++)
            {
                f.Time = f.ShotTime + i * .02f;
                var lens = Sample();
                Assert.That(lens.Magnification, Is.LessThanOrEqualTo(last + .00001f));
                Assert.AreEqual(lens.Distance, Sample().Distance);
                last = lens.Magnification;
            }
            Assert.That(last, Is.LessThan(1.15f));
            f.Phase = RunPhase.Held;
            f.PhaseTime = .001f;
            Assert.That(Sample().SwingWeight, Is.Zero);
            f.Phase = RunPhase.Flight;
            Assert.That(Sample().SwingWeight, Is.Zero);
            f = Frame(0f, 0, RunPhase.Ready);
            Assert.AreEqual(idle.Distance, Sample().Distance);
        }

        [Test]
        public void MissDoesNotSnapOrSignalAndSwingCanBeTunedWithoutChangingFlight()
        {
            var motion = new FlightCameraMotion(flight);
            var f = Frame(2, 0, RunPhase.Drop);
            var options = new FlightCameraSettings { SwingCloseUp = 0 };
            f.Swing = .42f;
            var swing = motion.Sample(f, Aspect, settings).Lens;
            f.Phase = RunPhase.Miss;
            var miss = motion.Sample(f, Aspect, settings).Lens;
            var muted = motion.Sample(f, Aspect, options).Lens;
            Assert.AreEqual(swing.Magnification, miss.Magnification);
            Assert.AreEqual(muted.RestDistance, muted.Distance);
            f.Swing = 1f;
            Assert.AreEqual(muted.Distance, motion.Sample(f, Aspect, settings).Lens.Distance);
            f = Frame(5, FullSpeed);
            Assert.AreEqual(motion.Sample(f, Aspect, settings).Lens.Distance,
                motion.Sample(f, Aspect, options).Lens.Distance);
        }

        // Reproduce a steep real swing and a flatter one. A distant ridge must not pulse back
        // when the height guard takes over from the swing, even with repeated display samples.
        [TestCase(49)]
        [TestCase(52)]
        public void LaunchOpensWithoutASkylineBounce(int ticks)
        {
            var draft = new RoundTuning();
            var run = new PenguinRun(new ArcticCourse(51, draft), draft.Flight);
            var camera = new FlightCameraMotion(draft.Flight, draft.Camera);
            const float step = .0199999921f;
            float smallest = float.PositiveInfinity, previousFov = 0;
            bool reached = false;
            camera.Observe(run.Frame);
            for (int i = 0; i < ticks + 85; i++)
            {
                run.Step(step, new RunInput { Pressed = i == 0, Released = i == ticks });
                var f = run.Frame;
                camera.Observe(f);
                var lens = camera.Sample(f, Aspect, settings).Lens;
                Assert.AreEqual(lens.Distance, camera.Sample(f, Aspect, settings).Lens.Distance);
                if (f.LaunchSpeed <= 0 || f.Time - f.ShotTime > .36f) continue;
                float ridge = lens.Magnification / lens.ScaleAt(21f);
                smallest = Mathf.Min(smallest, ridge);
                Assert.That(ridge, Is.LessThan(smallest * 1.04f));
                if (previousFov > 0) Assert.That(Mathf.Abs(previousFov - lens.FieldOfView), Is.LessThan(3f));
                previousFov = lens.FieldOfView;
                reached |= f.Y >= draft.Flight.HeightLimit - .01f;
            }
            Assert.IsTrue(reached);
        }

        [Test]
        public void DisablingBothCameraGainsKeepsTheOriginalFrustum()
        {
            var flat = new FlightCameraSettings { SwingCloseUp = 0, ZoomFraction = 0 };
            var camera = new FlightCameraMotion(flight);
            var f = Frame(0, 0, RunPhase.Drop);
            f.Swing = .43f;
            var start = camera.Sample(f, Aspect, flat).Lens;
            f = Frame(.02f, FullSpeed);
            f.LaunchSpeed = FullSpeed;
            f.Swing = .49f;
            f.Y = flight.HeightLimit;
            foreach (float time in new[] { .02f, .1f, .22f, 1f })
            {
                f.Time = time;
                var view = camera.Sample(f, Aspect, flat).Lens;
                Assert.AreEqual(view.Distance, start.Distance);
                Assert.AreEqual(view.HalfWidth, start.HalfWidth);
                Assert.That(view.Magnification, Is.EqualTo(1));
            }
        }

        [Test]
        public void HalfTravelAndPauseDependOnlyOnSimulationTime()
        {
            var once = new FlightCameraMotion(flight);
            var stepped = new FlightCameraMotion(flight);
            var start = Frame(0, FullSpeed);
            once.Sample(start, Aspect, settings);
            stepped.Sample(start, Aspect, settings);
            var end = Frame(.15f, FullSpeed);
            var direct = once.Sample(end, Aspect, settings);
            for (int i = 1; i < 15; i++) stepped.Sample(Frame(i * .01f, FullSpeed), Aspect, settings);
            var many = stepped.Sample(end, Aspect, settings);
            Assert.That(direct.ZoomFraction, Is.EqualTo(.55f * .86f * .5f).Within(.00001f));
            Assert.That(many.Lens.Distance, Is.EqualTo(direct.Lens.Distance).Within(.0001f));
            for (int i = 0; i < 75; i++)
                Assert.AreEqual(many.Lens.FieldOfView, stepped.Sample(end, Aspect, settings).Lens.FieldOfView);
        }

        [Test]
        public void MalformedSettingsStayFiniteAndCanBeRetunedWhilePaused()
        {
            var motion = new FlightCameraMotion(flight);
            var tuning = new FlightCameraSettings {
                LeadFraction = float.PositiveInfinity, ZoomFraction = float.NaN,
                RestFieldOfView = float.PositiveInfinity, ImpactScale = float.NaN,
                SwingCloseUp = float.NaN, SwingReleaseSeconds = float.NegativeInfinity
            };
            motion.Sample(Frame(0f, 0f, RunPhase.Ready), Aspect, tuning);
            var f = Frame(1f, FullSpeed);
            motion.OnFact(f, new RunEvent(EventKind.Hit));
            var first = motion.Sample(f, Aspect, tuning);
            Assert.AreEqual(55f, tuning.EffectiveFieldOfView);
            Assert.AreEqual(.85f, tuning.EffectiveCloseUp);
            Assert.AreEqual(.08f, tuning.EffectiveRelease);
            Assert.IsTrue(float.IsPositiveInfinity(tuning.RestFieldOfView));
            Assert.Greater(first.Lens.Distance, 6.5f);
            Assert.AreEqual(Vector2.zero, first.ImpactOffset);
            tuning.ZoomFraction = tuning.LeadFraction = 0;
            tuning.RestFieldOfView = float.NaN;
            var paused = motion.Sample(f, Aspect, tuning);
            Assert.AreEqual(38f, tuning.EffectiveFieldOfView);
            Assert.That(paused.Lens.FieldOfView, Is.EqualTo(38f).Within(.0001f));
            Assert.That(paused.CenterX, Is.EqualTo(f.X + .465f * Aspect * flight.ViewHeight / 2f).Within(.0001f));
            Assert.That(paused.Trauma, Is.EqualTo(first.Trauma));
        }

        [Test]
        public void ThreeRestartsReproduceCameraPoseAndClearImpact()
        {
            var motion = new FlightCameraMotion(flight);
            float firstCenter = 0f;
            for (int lap = 0; lap < 3; lap++)
            {
                motion.Reset();
                motion.Sample(Frame(0, 0, RunPhase.Ready), Aspect, settings);
                var pose = motion.Sample(Frame(.2f, FullSpeed), Aspect, settings);
                Assert.That(pose.Trauma, Is.Zero);
                if (lap == 0) firstCenter = pose.CenterX;
                Assert.That(pose.CenterX, Is.EqualTo(firstCenter));
                motion.OnFact(Frame(.2f, FullSpeed), new RunEvent(EventKind.Hit));
                Assert.That(motion.Sample(Frame(.2f, FullSpeed), Aspect, settings).Trauma, Is.EqualTo(.4f));
            }
        }

        [TestCase(EventKind.Hit)]
        [TestCase(EventKind.Land)]
        public void OneImpactDecaysOnceAndNeverMovesCamera(EventKind kind)
        {
            var motion = new FlightCameraMotion(flight);
            // Opt in to the legacy character shake. Even then its transform never reaches the lens.
            var settings = new FlightCameraSettings { ImpactScale = .18f };
            var clean = new FlightCameraMotion(flight);
            var f = Frame(1f, FullSpeed);
            motion.OnFact(f, new RunEvent(kind));
            foreach (float age in new[] { 0f, .06f, .15f, .3f, .6f })
            {
                f.Time = 1f + age;
                var pose = motion.Sample(f, Aspect, settings);
                var basePose = clean.Sample(f, Aspect, settings);
                Assert.That(pose.CenterX, Is.EqualTo(basePose.CenterX));
                Assert.That(pose.CenterY, Is.EqualTo(basePose.CenterY));
                Assert.That(pose.HalfHeight, Is.EqualTo(basePose.HalfHeight));
                Assert.That(pose.Trauma, Is.EqualTo(.4f * Mathf.Max(0f, 1f - age / .3f)).Within(.00001f));
                Assert.That(pose.ImpactOffset.magnitude, Is.LessThanOrEqualTo(settings.ImpactScale * pose.Trauma * pose.Trauma + .000001f));
                if (age == 0f) Assert.That(pose.ImpactOffset.sqrMagnitude, Is.GreaterThan(0f));
                if (age >= .3f) Assert.That(pose.ImpactOffset, Is.EqualTo(Vector2.zero));
                Assert.That(motion.Sample(f, Aspect, settings).ImpactOffset, Is.EqualTo(pose.ImpactOffset));
            }
        }

        [TestCase(EventKind.Swing)]
        [TestCase(EventKind.Miss)]
        [TestCase(EventKind.Catch)]
        [TestCase(EventKind.Release)]
        [TestCase(EventKind.Finish)]
        public void OtherFactsAndFastFlightLeaveImpactIdle(EventKind kind)
        {
            var motion = new FlightCameraMotion(flight);
            var f = Frame(4f, 60f);
            f.Impact = 1f;
            motion.OnFact(f, new RunEvent(kind));
            Assert.That(motion.Sample(f, Aspect, settings).ImpactOffset, Is.EqualTo(Vector2.zero));
        }
    }
}
