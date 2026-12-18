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
        public void ZoomMovesTheLensButLocksTheGroundPivotAndCeiling(float speed, float response)
        {
            var motion = new FlightCameraMotion(flight);
            motion.Sample(Frame(0, speed), Aspect, settings);
            var f = Frame(5f, speed);
            var pose = motion.Sample(f, Aspect, settings);
            var lens = pose.Lens;
            Assert.That(pose.ZoomFraction, Is.EqualTo(settings.ZoomFraction * response).Within(.00001f));
            Assert.That(pose.HalfHeight * 2, Is.EqualTo(flight.ViewHeight));
            Assert.That(lens.Distance * Mathf.Tan(lens.FieldOfView * Mathf.Deg2Rad * .5f),
                Is.EqualTo(pose.HalfHeight).Within(.00001f));
            Matrix4x4 projection = lens.Projection(.1f, 120f);
            Vector3 Project(float y, float depth) => .5f * (Vector3.one +
                projection.MultiplyPoint(new Vector3(0, y, lens.CameraZ - depth)));
            foreach (float z in new[] {-6.5f, DollyLens.FlightPlaneZ, 0f, 11f, 21f, 40f})
                Assert.That(Project(0, z).y, Is.EqualTo(-flight.ViewBottom / flight.ViewHeight).Within(.00001f));
            var top = Project(flight.HeightLimit, DollyLens.FlightPlaneZ);
            Assert.That(top.y, Is.EqualTo(.7f).Within(.00001f));
            Assert.That(top.x, Is.EqualTo(.2675f - settings.LeadFraction).Within(.00001f));
            Assert.That(pose.ImpactOffset, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void DollyPushShrinksMountainsAndEnlargesForegroundWithNoTravelOnTheSubject()
        {
            var motion = new FlightCameraMotion(flight);
            var rest = motion.Sample(Frame(0f, FullSpeed), Aspect, settings);
            var fast = motion.Sample(Frame(2f, FullSpeed), Aspect, settings);
            Assert.That(fast.Lens.Distance, Is.LessThan(rest.Lens.Distance));
            Assert.That(fast.Lens.FieldOfView, Is.GreaterThan(rest.Lens.FieldOfView + 15f));
            Assert.That(rest.Lens.ScaleAt(21) / fast.Lens.ScaleAt(21), Is.LessThan(.8f));
            Assert.That(rest.Lens.ScaleAt(-6.5f) / fast.Lens.ScaleAt(-6.5f), Is.GreaterThan(1.1f));
            Assert.That(fast.Lens.ScaleAt(DollyLens.FlightPlaneZ), Is.EqualTo(1));
            Assert.AreEqual(rest.CenterX, fast.CenterX);
            Assert.AreEqual(rest.CenterY, fast.CenterY);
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
                RestFieldOfView = float.PositiveInfinity, ImpactScale = float.NaN
            };
            motion.Sample(Frame(0f, 0f, RunPhase.Ready), Aspect, tuning);
            var f = Frame(1f, FullSpeed);
            motion.OnFact(f, new RunEvent(EventKind.Hit));
            var first = motion.Sample(f, Aspect, tuning);
            Assert.AreEqual(55f, tuning.EffectiveFieldOfView);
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
