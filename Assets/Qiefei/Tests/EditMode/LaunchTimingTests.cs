using System;
using System.Linq;
using NUnit.Framework;

namespace Qiefei.Tests
{
    // Flow: ordinary input edges -> a real PenguinRun. No animation or test setter can create a hit.
    public sealed class LaunchTimingTests
    {
        sealed class EmptyCourse : ICourse
        {
            public int FirstNear(float x) => 0;
            public ActorSpec ActorAt(int index, float time) => default;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
        }

        static PenguinRun Charge(FlightSettings settings, int steps, float dt = .02f)
        {
            var run = new PenguinRun(new EmptyCourse(), settings);
            for (int i = 0; i < steps; i++)
                run.Step(dt, new RunInput { Pressed = i == 0 });
            return run;
        }

        // Sample the exact exit values, independent of the free-flight tail in the same fixed step.
        static RunFrame Launch(FlightSettings settings, int steps, float dt = .02f)
        {
            var run = Charge(settings, steps, dt);
            for (int i = 0; i < 3 / dt; i++)
            {
                run.Step(dt, new RunInput { Released = i == 0 });
                if (run.Events.Any(e => e.Kind == EventKind.Hit || e.Kind == EventKind.Miss))
                    return run.Frame;
            }
            throw new InvalidOperationException("Launch never resolved.");
        }

        [Test]
        public void LaterCrestsUseExactlyTheSamePowerAndTheAlignedSwingIsOnTime()
        {
            const float unityStep = .0199999921f;
            var settings = new FlightSettings();
            foreach (int ticks in new[] { 52, 148, 244, 1012 })
            {
                var run = Charge(settings, ticks, unityStep);
                Assert.That(run.Frame.Charge, Is.EqualTo(1f));
                Assert.That(run.Frame.ChargeReturning, Is.False);
                for (int tick = 1; tick <= 52; tick++)
                {
                    run.Step(unityStep, new RunInput { Released = tick == 1 });
                    Assert.That(run.Events.Any(e => e.Kind == EventKind.Swing), Is.EqualTo(tick == 52));
                }
            }
        }

        [Test]
        public void HoldingCyclesWithoutMovingOrStartingTheSwing()
        {
            var settings = new FlightSettings { ChargeRiseSeconds = 1, ChargeReturnSeconds = .5f };
            var run = Charge(settings, 25);
            float height = run.Frame.Y;
            Assert.That(run.Frame.Charge, Is.EqualTo(.5f).Within(.0001));
            Assert.That(run.Frame.ChargeReturning, Is.False);
            for (int tick = 26; tick <= 200; tick++)
            {
                run.Step(.02f, default);
                Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Charging));
                Assert.That(run.Frame.Y, Is.EqualTo(height));
                Assert.That(run.Frame.Vy, Is.Zero);
                Assert.That(run.Frame.Swing, Is.Zero);
                Assert.That(run.Events, Is.Empty);
                if (tick == 60)
                {
                    Assert.That(run.Frame.ChargeReturning, Is.True);
                    Assert.That(run.Frame.Charge, Is.EqualTo(.6f).Within(.0001f));
                }
            }
            Assert.That(run.Frame.Charge, Is.EqualTo(1f).Within(.0002f));
        }

        [TestCase(.935f)]
        [TestCase(1.040f)]
        public void ReleaseDropsFirstThenOneSwingAtConfiguredDelay(float delay)
        {
            var settings = new FlightSettings { DropToSwingSeconds = delay, RiseAdvanceSeconds = 0, ReboundDelaySeconds = 0 };
            var run = Charge(settings, 48);
            var start = run.Frame;
            int swings = 0, hits = 0;
            for (int i = 0; i < 75; i++)
            {
                // Malicious extra edges during the fall must not take the shot again.
                run.Step(.02f, new RunInput { Released = i == 0 || i == 4, Pressed = i == 3 });
                var frame = run.Frame;
                Assert.That(frame.Charge, Is.EqualTo(start.Charge));
                Assert.That(frame.SwingDelay, Is.EqualTo(delay).Within(.0001));
                if (i == 0)
                {
                    Assert.That(frame.Phase, Is.EqualTo(RunPhase.Drop));
                    Assert.That(frame.Y, Is.LessThan(start.Y));
                    Assert.That(frame.Vy, Is.LessThan(0));
                    Assert.That(frame.Swing, Is.Zero);
                }
                foreach (var fact in run.Events)
                {
                    if (fact.Kind == EventKind.Swing)
                    {
                        swings++;
                        Assert.That(frame.Time - start.Time, Is.InRange(delay - .0001f, delay + .0201f));
                    }
                    if (fact.Kind == EventKind.Hit) { hits++; Assert.That(swings, Is.EqualTo(1)); }
                }
            }
            Assert.That(swings, Is.EqualTo(1));
            Assert.That(hits, Is.EqualTo(1));
        }

        [Test]
        public void EqualPowerOnOppositeSidesOfCrestTradesAngleAtSameSpeed()
        {
            var settings = new FlightSettings { ChargeRiseSeconds = 1, ChargeReturnSeconds = 1 };
            var up = Launch(settings, 48);
            var down = Launch(settings, 52);
            Assert.That(up.Phase, Is.EqualTo(RunPhase.Flight));
            Assert.That(down.Phase, Is.EqualTo(RunPhase.Flight));
            Assert.That(up.ChargeReturning, Is.False);
            Assert.That(down.ChargeReturning, Is.True);
            Assert.That(up.LaunchSpeed, Is.EqualTo(down.LaunchSpeed).Within(.001f));
            Assert.That(up.LaunchDegrees, Is.GreaterThan(down.LaunchDegrees + 8));
            Assert.That(up.SwingDelay, Is.LessThan(settings.DropToSwingSeconds));
            Assert.That(down.SwingDelay, Is.GreaterThan(settings.DropToSwingSeconds));
        }

        [Test]
        public void BothPassesThroughTheDefaultPowerBandCanConnectButLateShotsMiss()
        {
            var settings = new FlightSettings();
            for (int step = 47; step <= 56; step++)
            {
                var shot = Launch(settings, step);
                Assert.That(shot.Phase, Is.EqualTo(RunPhase.Flight), $"hold={step * .02f}");
                Assert.That(shot.Charge, Is.GreaterThanOrEqualTo(.9f));
            }
            Assert.That(Launch(settings, 18).Phase, Is.EqualTo(RunPhase.Miss));
            Assert.That(Launch(settings, 66).Phase, Is.EqualTo(RunPhase.Miss));
        }

        [Test]
        public void RisingAndReturningOffsetsAreIndependentAndCanBothBeDisabled()
        {
            var settings = new FlightSettings { RiseAdvanceSeconds = 0, ReboundDelaySeconds = .2f };
            LaunchTiming.ChargeAt(settings, settings.ChargeRiseSeconds * .5f, out _, out _, out float up);
            float falling = settings.ChargeRiseSeconds + settings.ChargeReturnSeconds * .5f;
            LaunchTiming.ChargeAt(settings, falling, out _, out _, out float late);
            Assert.That(up, Is.EqualTo(settings.DropToSwingSeconds));
            Assert.That(late, Is.EqualTo(up + .1f).Within(1e-5));
            settings.ReboundDelaySeconds = 0;
            LaunchTiming.ChargeAt(settings, falling, out _, out _, out float neutral);
            Assert.That(neutral, Is.EqualTo(up));
        }

        [Test]
        public void FixedStepSizeDoesNotQuantizeTheAngleAndPeakWinsOnSpeed()
        {
            var settings = new FlightSettings();
            var coarse = Launch(settings, 52);
            var fine = Launch(settings, 1040, .001f);
            var earlier = Launch(settings, 49);
            Assert.That(coarse.LaunchSpeed, Is.EqualTo(132f).Within(.001f));
            Assert.That(coarse.LaunchDegrees, Is.InRange(30f, 32f));
            Assert.That(fine.LaunchDegrees, Is.EqualTo(coarse.LaunchDegrees).Within(.03f));
            Assert.That(earlier.LaunchSpeed, Is.LessThan(coarse.LaunchSpeed));
            Assert.That(earlier.LaunchDegrees, Is.GreaterThan(coarse.LaunchDegrees + 6));
        }

        [Test]
        public void EditorPreviewUsesPublishedMotionAndRespondsToDraftDelays()
        {
            var draft = new RoundTuning();
            var expected = Launch(draft.Flight, 56);
            var preview = LaunchPreview.TryShot(draft, 56, .02f);
            Assert.That(preview.LaunchDegrees, Is.EqualTo(expected.LaunchDegrees));
            Assert.That(preview.LaunchSpeed, Is.EqualTo(expected.LaunchSpeed));
            Assert.That(LaunchPreview.Describe(draft), Does.Not.Contain("挥空"));
            draft.Flight.DropToSwingSeconds = 2;
            Assert.That(LaunchPreview.Describe(draft), Does.Contain("挥空"));
        }

        [Test]
        public void RestartDuringPendingDelayCannotTriggerOldSwing()
        {
            var run = Charge(new FlightSettings(), 52);
            run.Step(.61f, new RunInput { Released = true });
            run.Reset();
            run.Step(2f, default);
            Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Ready));
            Assert.That(run.Frame.SwingDelay, Is.Zero);
            Assert.That(run.Frame.LaunchSpeed, Is.Zero);
            Assert.That(run.Events, Is.Empty);
        }

        [Test]
        public void AtNewLaunchSpeedBroadsideStillBrakesNoticeably()
        {
            var settings = new FlightSettings { Gravity = 0, AirAngularDamping = 0, AlignmentTorque = 0 };
            var motion = new PenguinMotion(settings);
            var nose = new RunFrame { Vx = settings.MaximumLaunchSpeed, Y = 4 };
            var side = nose;
            side.Angle = (float)Math.PI / 2;
            for (int i = 0; i < 200; i++)
            {
                nose = motion.Fly(nose, .005f, 0);
                side = motion.Fly(side, .005f, 0);
            }
            Assert.That(nose.Vx - side.Vx, Is.GreaterThan(8));
            Assert.That(nose.X - side.X, Is.GreaterThan(5));
        }
    }
}
