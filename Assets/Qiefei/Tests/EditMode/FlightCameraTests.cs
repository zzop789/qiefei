using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    public sealed class FlightCameraTests
    {
        const float FullSpeed = 24.44f, Aspect = 16f / 9f;
        readonly FlightSettings flight = new FlightSettings();
        readonly FlightCameraSettings settings = new FlightCameraSettings();

        static RunFrame Frame(float t, float speed, RunPhase phase = RunPhase.Flight)
        {
            return new RunFrame { Time = t, X = 32f, Vx = speed, Phase = phase };
        }

        [TestCase(9f, -.12f, .126f)]
        [TestCase(16.72f, 0f, .32816f)]
        [TestCase(24.44f, .12f, .531f)]
        public void SpeedControlsHorizontalFramingAndVisibleWidth(float speed, float leadFraction, float zoomFraction)
        {
            var motion = new FlightCameraMotion(flight);
            // A constant scalar speed isolates the five speed points from the acceleration pulse.
            motion.Sample(Frame(0, speed), Aspect, settings, FullSpeed);
            var f = Frame(5f, 0);
            f.Vy = speed; // A vertical climb contributes its full airspeed.
            var pose = motion.Sample(f, Aspect, settings, FullSpeed);
            float halfWidth = pose.HalfHeight * Aspect;
            Assert.That(pose.HalfHeight * 2f, Is.EqualTo(flight.ViewHeight * (1f + zoomFraction * .38f)).Within(.0001f));
            Assert.That(pose.CenterX - f.X, Is.EqualTo((.465f + 2f * leadFraction) * halfWidth).Within(.0001f));
            Assert.That((flight.HeightLimit - pose.CenterY) / (2f * pose.HalfHeight) + .5f, Is.EqualTo(.7f).Within(.00001f));
            Assert.That(pose.CenterY - pose.HalfHeight, Is.LessThan(0));
            Assert.That(Mathf.Abs(pose.CenterX - f.X), Is.LessThan(halfWidth));
        }

        [Test]
        public void TimeConstantAndPauseDependOnlyOnSimulationTime()
        {
            var once = new FlightCameraMotion(flight);
            var stepped = new FlightCameraMotion(flight);
            var start = Frame(0, FullSpeed);
            once.Sample(start, Aspect, settings, FullSpeed);
            stepped.Sample(start, Aspect, settings, FullSpeed);
            var end = Frame(.3f, FullSpeed);
            var direct = once.Sample(end, Aspect, settings, FullSpeed);
            for (int i = 1; i < 30; i++) stepped.Sample(Frame(i * .01f, FullSpeed), Aspect, settings, FullSpeed);
            var many = stepped.Sample(end, Aspect, settings, FullSpeed);
            Assert.That(direct.HalfHeight, Is.EqualTo(flight.ViewHeight * .5f *
                (1f + .38f * .531f * (1f - Mathf.Exp(-.3f / .115f)))).Within(.0001f));
            Assert.That(many.CenterX, Is.EqualTo(direct.CenterX).Within(.0001f));
            Assert.That(many.HalfHeight, Is.EqualTo(direct.HalfHeight).Within(.0001f));
            for (int i = 0; i < 75; i++)
                Assert.That(stepped.Sample(end, Aspect, settings, FullSpeed).CenterX, Is.EqualTo(many.CenterX));
        }

        [Test]
        public void MalformedFeedbackSettingsStayFiniteAndCanBeRetunedWhilePaused()
        {
            var motion = new FlightCameraMotion(flight);
            var tuning = new FlightCameraSettings {
                LeadFraction = float.PositiveInfinity, ZoomFraction = float.NaN,
                ResponseSeconds = float.PositiveInfinity, ImpactScale = float.NaN
            };
            motion.Sample(Frame(0f, 0f, RunPhase.Ready), Aspect, tuning, FullSpeed);
            var f = Frame(1f, FullSpeed);
            motion.OnFact(f, new RunEvent(EventKind.Hit));
            var first = motion.Sample(f, Aspect, tuning, float.NaN);
            Assert.That(tuning.EffectiveResponse, Is.EqualTo(3f));
            Assert.That(float.IsPositiveInfinity(tuning.ResponseSeconds), Is.True);
            Assert.That(first.HalfHeight, Is.InRange(7f, 7f * 1.38f));
            Assert.That(first.ImpactOffset.sqrMagnitude, Is.GreaterThan(0f));
            tuning.ZoomFraction = 0f;
            tuning.LeadFraction = 0f;
            tuning.ImpactScale = 0f;
            tuning.ResponseSeconds = float.NaN;
            var paused = motion.Sample(f, Aspect, tuning, FullSpeed);
            Assert.That(tuning.EffectiveResponse, Is.EqualTo(.3f));
            Assert.That(float.IsNaN(tuning.ResponseSeconds), Is.True);
            Assert.That(paused.HalfHeight, Is.EqualTo(7f));
            Assert.That(paused.CenterX, Is.EqualTo(f.X + .465f * Aspect * 7f).Within(.0001f));
            Assert.That(paused.Trauma, Is.EqualTo(first.Trauma));
            Assert.That(paused.ImpactOffset, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ThreeRestartsReproduceCameraPoseAndClearImpact()
        {
            var motion = new FlightCameraMotion(flight);
            float firstCenter = 0f;
            for (int lap = 0; lap < 3; lap++)
            {
                motion.Reset();
                motion.Sample(Frame(0, 0, RunPhase.Ready), Aspect, settings, FullSpeed);
                var pose = motion.Sample(Frame(.2f, FullSpeed), Aspect, settings, FullSpeed);
                Assert.That(pose.Trauma, Is.Zero);
                if (lap == 0) firstCenter = pose.CenterX;
                Assert.That(pose.CenterX, Is.EqualTo(firstCenter));
                motion.OnFact(Frame(.2f, FullSpeed), new RunEvent(EventKind.Hit));
                Assert.That(motion.Sample(Frame(.2f, FullSpeed), Aspect, settings, FullSpeed).Trauma, Is.EqualTo(.4f));
            }
        }

        [TestCase(EventKind.Hit)]
        [TestCase(EventKind.Land)]
        public void OneImpactDecaysOnceAndNeverMovesCamera(EventKind kind)
        {
            var motion = new FlightCameraMotion(flight);
            var clean = new FlightCameraMotion(flight);
            var f = Frame(1f, FullSpeed);
            motion.OnFact(f, new RunEvent(kind));
            foreach (float age in new[] { 0f, .06f, .15f, .3f, .6f })
            {
                f.Time = 1f + age;
                var pose = motion.Sample(f, Aspect, settings, FullSpeed);
                var basePose = clean.Sample(f, Aspect, settings, FullSpeed);
                Assert.That(pose.CenterX, Is.EqualTo(basePose.CenterX));
                Assert.That(pose.CenterY, Is.EqualTo(basePose.CenterY));
                Assert.That(pose.HalfHeight, Is.EqualTo(basePose.HalfHeight));
                Assert.That(pose.Trauma, Is.EqualTo(.4f * Mathf.Max(0f, 1f - age / .3f)).Within(.00001f));
                Assert.That(pose.ImpactOffset.magnitude, Is.LessThanOrEqualTo(settings.ImpactScale * pose.Trauma * pose.Trauma + .000001f));
                if (age == 0f) Assert.That(pose.ImpactOffset.sqrMagnitude, Is.GreaterThan(0f));
                if (age >= .3f) Assert.That(pose.ImpactOffset, Is.EqualTo(Vector2.zero));
                Assert.That(motion.Sample(f, Aspect, settings, FullSpeed).ImpactOffset, Is.EqualTo(pose.ImpactOffset));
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
            Assert.That(motion.Sample(f, Aspect, settings, FullSpeed).ImpactOffset, Is.EqualTo(Vector2.zero));
        }
    }
}
