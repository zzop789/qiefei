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
        public void LaterCyclesRepeatAtTheSameInputPhase()
        {
            const float unityStep = .0199999921f;
            var settings = new FlightSettings();
            var first = Launch(settings, 52, unityStep);
            for (int i = 0; i < 7; i++)
            {
                int ticks = 52 + i * 156;
                var run = Charge(settings, ticks, unityStep);
                Assert.That(run.Frame.Charge, Is.InRange(.46f, .47f));
                Assert.IsFalse(run.Frame.ChargeReturning);
                var shot = Launch(settings, ticks, unityStep);
                Assert.That(shot.LaunchSpeed, Is.EqualTo(first.LaunchSpeed).Within(.003f));
                Assert.That(shot.LaunchDegrees, Is.EqualTo(first.LaunchDegrees).Within(.01f));
            }
            Assert.IsTrue(Charge(settings, 136).Frame.ChargeReturning);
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
                Assert.That(frame.Charge, Is.GreaterThan(start.Charge));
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
        public void PowerAndLineKeepMovingUntilContactEvenWhenTheWaveReverses()
        {
            var settings = new FlightSettings();
            var run = Charge(settings, 56);
            RunFrame release = run.Frame;
            Assert.That(release.Charge, Is.EqualTo(.5f).Within(.0001));
            float peak = 0;
            bool reversed = false;
            int swingSamples = 0;
            var prior = release;
            for (int i = 0; i < 70; i++)
            {
                run.Step(.02f, new RunInput { Released = i == 0 });
                var f = run.Frame;
                Assert.That(f.ShotTime, Is.EqualTo(release.Time + f.FallTime).Within(.00001f));
                LaunchTiming.ChargeAt(settings, f.ShotTime, out float power, out bool down, out float delay);
                Assert.That(f.Charge, Is.EqualTo(power).Within(.00001f));
                Assert.That(f.ChargeReturning, Is.EqualTo(down));
                Assert.That(f.SwingDelay, Is.EqualTo(delay).Within(.00001f));
                if (f.Phase != RunPhase.Drop) break;
                Assert.Zero(f.LaunchDegrees);
                Assert.Zero(f.LaunchSpeed);
                Assert.That(f.Angle, Is.EqualTo(release.Angle));
                Assert.That(f.Y, Is.LessThan(prior.Y));
                peak = Math.Max(peak, f.Charge);
                reversed |= down && f.Charge < prior.Charge;
                if (f.Swing > 0)
                {
                    Assert.That(f.Swing, Is.GreaterThan(prior.Swing));
                    Assert.That(f.LineDegrees, Is.Not.EqualTo(prior.LineDegrees));
                    Assert.That(f.Charge, Is.Not.EqualTo(prior.Charge));
                    swingSamples++;
                }
                prior = f;
            }
            Assert.IsTrue(reversed);
            Assert.Greater(swingSamples, 4);
            Assert.That(peak, Is.EqualTo(1f).Within(.00001));
            var shot = run.Frame;
            Assert.That(shot.Phase, Is.EqualTo(RunPhase.Flight));
            Assert.That(shot.Charge, Is.InRange(.9f, .91f));
            Assert.That(shot.LineDegrees, Is.EqualTo(shot.LaunchDegrees));
            Assert.That(shot.LaunchDegrees, Is.LessThan(release.LineDegrees - 20));
            Assert.That(shot.LaunchSpeed, Is.EqualTo(40 + 92 * shot.Charge).Within(.0001f));
            run.Step(.36f, default);
            Assert.AreEqual(shot.ShotTime, run.Frame.ShotTime);
            Assert.AreEqual(shot.Charge, run.Frame.Charge);
            Assert.AreEqual(shot.LaunchDegrees, run.Frame.LaunchDegrees);
        }

        [Test]
        public void SameKeyUpDifferentFallChangesBothExitMeasurements()
        {
            var normal = Launch(new FlightSettings(), 52);
            var slower = Launch(new FlightSettings { Gravity = 9.55f }, 52);
            Assert.That(normal.Phase, Is.EqualTo(RunPhase.Flight));
            Assert.That(slower.Phase, Is.EqualTo(RunPhase.Flight));
            Assert.That(slower.FallTime, Is.GreaterThan(normal.FallTime));
            Assert.That(slower.LaunchSpeed, Is.LessThan(normal.LaunchSpeed - .3f));
            Assert.That(slower.LaunchDegrees, Is.GreaterThan(normal.LaunchDegrees + 6));
            Assert.IsTrue(slower.ChargeReturning);
            Assert.IsFalse(normal.ChargeReturning);
        }

        [Test]
        public void SamePowerAtContactStillAllowsTwoDifferentLaunchDirections()
        {
            var settings = new FlightSettings();
            var rising = Launch(settings, 49);
            float low = 1.04f, high = 1.12f;
            RunFrame falling = default;
            // Match actual contact power on opposite branches, using only the player's hold time.
            for (int i = 0; i < 16; i++)
            {
                float hold = .5f * (low + high);
                var run = Charge(settings, 1, hold);
                run.Step(1.21f, new RunInput { Released = true });
                falling = run.Frame;
                if (falling.Charge > rising.Charge) low = hold;
                else high = hold;
            }
            Assert.IsFalse(rising.ChargeReturning);
            Assert.IsTrue(falling.ChargeReturning);
            Assert.That(rising.LaunchSpeed, Is.GreaterThan(125));
            Assert.That(falling.LaunchSpeed, Is.EqualTo(rising.LaunchSpeed).Within(.001));
            Assert.That(rising.LaunchDegrees, Is.GreaterThan(falling.LaunchDegrees + 10));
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
            Assert.That(late, Is.EqualTo(up + .2f).Within(1e-5));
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
            Assert.That(coarse.LaunchSpeed, Is.InRange(131.9f, 132f));
            Assert.That(coarse.LaunchDegrees, Is.InRange(30f, 32f));
            Assert.That(fine.LaunchDegrees, Is.EqualTo(coarse.LaunchDegrees).Within(.03f));
            Assert.That(earlier.LaunchSpeed, Is.LessThan(coarse.LaunchSpeed));
            Assert.That(earlier.LaunchDegrees, Is.GreaterThan(coarse.LaunchDegrees + 6));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(1000)]
        public void SplittingTheSameFallDoesNotChangeTheFirstContact(int hz)
        {
            var expected = Launch(new FlightSettings(), 56);
            var run = Charge(new FlightSettings(), 1, 1.12f);
            for (int i = 0; i < 2 * hz && run.Frame.LaunchSpeed == 0; i++)
                run.Step(1f / hz, new RunInput { Released = i == 0 });
            var actual = run.Frame;
            Assert.That(actual.FallTime, Is.EqualTo(expected.FallTime).Within(.000002));
            Assert.That(actual.LaunchSpeed, Is.EqualTo(expected.LaunchSpeed).Within(.001));
            Assert.That(actual.LaunchDegrees, Is.EqualTo(expected.LaunchDegrees).Within(.005));
        }

        [Test]
        public void AShortCycleCanWrapMidSwingWithoutRewindingTheBatOrRepeatingTheSound()
        {
            var settings = new FlightSettings {
                ChargeRiseSeconds = .1f, ChargeReturnSeconds = .1f,
                RiseAdvanceSeconds = .03f, ReboundDelaySeconds = .03f, DropToSwingSeconds = 1.02f
            };
            var run = Charge(settings, 5, .01f);
            int swings = 0, wraps = 0;
            for (int i = 0; i < 1500; i++)
            {
                var last = run.Frame;
                run.Step(.001f, new RunInput { Released = i == 0 });
                swings += run.Events.Count(e => e.Kind == EventKind.Swing);
                var f = run.Frame;
                Assert.That(f.Swing, Is.GreaterThanOrEqualTo(last.Swing));
                if (f.Swing > 0 && !f.ChargeReturning && last.ChargeReturning) wraps++;
                if (f.Phase != RunPhase.Drop) break;
            }
            Assert.That(swings, Is.EqualTo(1));
            Assert.That(wraps, Is.GreaterThanOrEqualTo(1));
            Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Flight));
        }

        [Test]
        public void OnlyTheEditorSelectsTestSamplesAndItLabelsThemEqually()
        {
            // The simulation owns contact. Sampling for the engineering report belongs in Editor.
            var draft = new RoundTuning();
            Assert.That(LaunchPreview.SampleOriginSeconds(draft.Flight), Is.EqualTo(1.04f).Within(.002));
            string preview = LaunchPreview.Describe(draft);
            foreach (string label in new[] { "样本 A", "样本 B", "样本 C" })
                Assert.That(preview, Does.Contain(label));
            Assert.That(typeof(LaunchPreview).Assembly, Is.Not.EqualTo(typeof(LaunchTiming).Assembly));
            Assert.That(typeof(LaunchTiming).GetMethod("SuggestedRelease"), Is.Null);
            Assert.That(typeof(LaunchTiming).GetNestedType("ReleaseGuide"), Is.Null);
            Assert.That(typeof(FlightHud).GetProperty("ReleaseGuide"), Is.Null);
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
            Assert.That(run.Frame.ShotTime, Is.Zero);
            Assert.That(run.Frame.FallTime, Is.Zero);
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
