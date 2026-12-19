using System;
using System.Linq;
using NUnit.Framework;

namespace Qiefei.Tests
{
    // Flow: controllable turn -> bank -> a fresh primary edge -> a single vertical impulse.
    // The gate lets tests choose the instant of contact without editing a RunFrame inside the run.
    public class StuntTests
    {
        const float Step = .02f;
        const float Quarter = (float)Math.PI / 2;
        sealed class Snow : ICourse
        {
            internal ActorSpec Gate;
            public ActorSpec ActorAt(int index, float time) => index == 0 ? Gate : default;
            public int FirstNear(float x) => 0;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
        }

        Snow course;
        FlightSettings settings;
        PenguinRun run;

        [SetUp]
        public void Prepare()
        {
            course = new Snow();
            settings = new FlightSettings();
            run = new PenguinRun(course, settings);
        }

        static void Until(PenguinRun game, Func<RunFrame, bool> done, float tilt = 0, int max = 300)
        {
            while (max-- > 0 && !done(game.Frame)) game.Step(Step, new RunInput { Tilt = tilt });
            Assert.IsTrue(done(game.Frame), $"phase={game.Frame.Phase}, time={game.Frame.Time}");
        }

        void Launch(float tilt = 0)
        {
            for (int i = 0; i < 52; i++)
                run.Step(Step, new RunInput { Pressed = i == 0, Tilt = tilt });
            run.Step(Step, new RunInput { Released = true, Tilt = tilt });
            Until(run, f => f.Phase == RunPhase.Flight, tilt);
            Assert.Greater(run.Frame.LockRemaining, 0);
            Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
        }

        void Earn(float direction = 1)
        {
            Launch();
            Until(run, f => f.LockRemaining == 0);
            Until(run, f => f.Stunts.Points == 100, direction);
            Assert.AreEqual(StuntAction.WingFlap, run.Frame.Stunts.Available);
            CollectionAssert.AreEqual(new[] { EventKind.StuntReady }, run.Events.Select(e => e.Kind));
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void ARealTurnCostsMomentumAndDoesNotAddMetres(int direction)
        {
            Earn(direction);
            var s = run.Frame;
            Assert.AreEqual(1, s.Stunts.Turns);
            Assert.Less(s.Stunts.TurnFraction, .05f);
            Assert.IsTrue(s.InputAcceleration * direction > 0);
            var reference = new PenguinRun(new Snow(), settings);
            for (int i = 0; i < 52; i++) reference.Step(Step, new RunInput { Pressed = i == 0 });
            reference.Step(Step, new RunInput { Released = true });
            Until(reference, f => f.Time >= s.Time);
            Assert.Less(s.Vx, reference.Frame.Vx);
            Assert.Less(s.Distance, reference.Frame.Distance);
            Assert.AreEqual(s.X - settings.PivotUp, s.Distance, .001f);
        }

        [Test]
        public void InitialSpinAndLockDoNotContribute()
        {
            Launch(1);
            while (run.Frame.LockRemaining >= Step)
            {
                run.Step(Step, new RunInput { Tilt = 1, Pressed = true });
                Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
            }
            Until(run, f => f.Phase == RunPhase.Slide);
            Assert.AreEqual(0, run.Frame.Stunts.Turns);
            Assert.AreEqual(0, run.Frame.Stunts.Flaps);
            Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
        }

        [Test]
        public void ActiveStartAllowsCoastingAndBrakingButActualReversalBreaksTheArc()
        {
            StuntState s = default;
            for (int i = 0; i < 8; i++) Assert.IsFalse(s.Rotate(Quarter, 0, 1));
            Assert.IsFalse(s.Rotate(Quarter, -1, 2));
            Assert.AreEqual(0, s.TurnFraction);
            Assert.IsFalse(s.Rotate(Quarter, 1, 3));
            Assert.IsFalse(s.Rotate(Quarter, 0, 4));
            Assert.IsFalse(s.Rotate(Quarter, -1, 5));
            Assert.AreEqual(.75f, s.TurnFraction, .00001f);
            Assert.IsFalse(s.Rotate(-Quarter, -1, 6));
            Assert.AreEqual(.25f, s.TurnFraction, .00001f);
            for (int i = 0; i < 20; i++)
            {
                Assert.IsFalse(s.Rotate(Quarter, 1, 7));
                Assert.IsFalse(s.Rotate(-Quarter, -1, 7));
            }
            Assert.IsFalse(s.Rotate(-Quarter, -1, 8));
            Assert.IsFalse(s.Rotate(-Quarter, 1, 9));
            Assert.IsTrue(s.Rotate(-Quarter, 0, 10));
            Assert.AreEqual(10, s.FilledAt);
            Assert.AreEqual(1, s.Turns);
            Assert.AreEqual(100, s.Points);
        }

        [Test]
        public void FullBankCountsExtraTurnsButCannotLoopAfterSpending()
        {
            StuntState s = default;
            for (int i = 0; i < 13; i++) Assert.AreEqual(i == 3, s.Rotate(Quarter, 1, i));
            Assert.AreEqual(100, s.Points);
            Assert.AreEqual(3, s.Turns);
            Assert.AreEqual(3, s.FilledAt);
            s.Offer(RunPhase.Flight, 0, 2, 50, -1);
            Assert.AreEqual(StuntAction.WingFlap, s.Spend(14));
            Assert.AreEqual(StuntAction.None, s.Spend(14));
            for (int i = 0; i < 8; i++) Assert.IsFalse(s.Rotate(Quarter, 1, 15));
            Assert.AreEqual(0, s.TurnFraction);
            Assert.AreEqual(3, s.Turns);
            Assert.AreEqual(0, s.Points);
            Assert.AreEqual(1, s.Flaps);
            s.OnCatch(1);
            for (int i = 0; i < 8; i++) Assert.IsFalse(s.Rotate(Quarter, 1, 16));
            s.ObserveTilt(-1);
            Assert.IsFalse(s.NeedsNewTilt);
            for (int i = 0; i < 4; i++) Assert.AreEqual(i == 3, s.Rotate(-Quarter, -1, 17));
            Assert.AreEqual(100, s.Points);
            Assert.AreEqual(4, s.Turns);
        }

        [Test]
        public void InvalidOffersNeverConsumeTheBank()
        {
            StuntState s = default;
            for (int i = 0; i < 4; i++) s.Rotate(Quarter, 1, i);
            foreach (RunPhase phase in Enum.GetValues(typeof(RunPhase)))
            {
                s.Offer(phase, .01f, 1, .01f, 0);
                Assert.AreEqual(StuntAction.None, s.Spend(4), phase.ToString());
            }
            s.Offer(RunPhase.Flight, 0, 0, 50, 0);
            Assert.AreEqual(StuntAction.None, s.Spend(5));
            Assert.AreEqual(100, s.Points);
            s.Offer(RunPhase.Flight, 0, .02f, 50, -10);
            Assert.AreEqual(StuntAction.WingFlap, s.Available);
            s.Offer(RunPhase.Slide, 0, 8, .025f, 0);
            Assert.AreEqual(StuntAction.BellyHop, s.Spend(6));
            Assert.AreEqual(1, s.Hops);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FirstStepOnlyAddsTheConfiguredVerticalImpulseThenRunsNormalAirPhysics(bool ground)
        {
            settings.FlapDeltaSpeed = 15.5f;
            settings.BellyHopSpeed = 8.25f;
            Earn();
            if (ground) Until(run, f => f.Phase == RunPhase.Slide, 1);
            var before = run.Frame;
            var expected = before;
            expected.Phase = RunPhase.Flight;
            expected.Vy = ground ? settings.BellyHopSpeed : before.Vy + settings.FlapDeltaSpeed;
            var motion = new PenguinMotion(settings);
            for (int i = 0; i < 4; i++) expected = motion.Fly(expected, Step / 4, -1);
            run.Step(Step, new RunInput { Pressed = true, Tilt = -1 });
            var after = run.Frame;
            CollectionAssert.AreEqual(new[] { ground ? EventKind.BellyHop : EventKind.WingFlap },
                run.Events.Select(e => e.Kind));
            Assert.AreEqual(RunPhase.Flight, after.Phase);
            Assert.AreEqual(expected.Vx, after.Vx);
            Assert.AreEqual(expected.Vy, after.Vy);
            Assert.AreEqual(expected.Angle, after.Angle);
            Assert.AreEqual(expected.Omega, after.Omega);
            Assert.AreEqual(expected.Y, after.Y);
            Assert.AreEqual(0, after.LockRemaining);
            Assert.AreEqual(before.Time, after.Stunts.UsedAt);
            Assert.AreEqual(0, after.Stunts.Points);
            Assert.IsTrue(after.Stunts.SpentThisFlight);
            Assert.AreEqual(ground ? 1 : 0, after.Stunts.Hops);
            Assert.AreEqual(ground ? 0 : 1, after.Stunts.Flaps);
            for (int i = 0; i < 1500 && run.Frame.Phase != RunPhase.Finished; i++)
            {
                float last = run.Frame.Distance;
                run.Step(Step, new RunInput { Pressed = true, Tilt = 1 });
                Assert.GreaterOrEqual(run.Frame.Distance, last);
                Assert.LessOrEqual(run.Frame.Y, settings.HeightLimit);
                Assert.AreEqual(StuntAction.None, run.Frame.Stunts.Available);
                Assert.AreEqual(1, run.Frame.Stunts.Turns);
            }
            Assert.AreEqual(RunPhase.Finished, run.Frame.Phase);
            Assert.AreEqual(run.Frame.X - settings.PivotUp, run.Frame.Distance, .001f);
            run.Reset();
            Assert.AreEqual(default(StuntState), run.Frame.Stunts);
            Assert.AreEqual(0, run.Frame.Distance);
        }

        [TestCase(AnimalKind.Elephant)]
        [TestCase(AnimalKind.Runner)]
        [TestCase(AnimalKind.Giraffe)]
        [TestCase(AnimalKind.Penguin)]
        public void BankSurvivesAllCarriersAndDoesNotAutoTriggerOnRelease(AnimalKind kind)
        {
            Earn();
            var before = run.Frame;
            var motion = new PenguinMotion(settings);
            motion.BodyCenter(before.X, before.Y, before.Angle, out float x, out float y);
            course.Gate = new ActorSpec { Kind = kind, X = x, Y = y, Radius = .12f };
            run.Step(Step, new RunInput { Tilt = 1 });
            Assert.AreEqual(kind, run.Frame.HolderKind);
            Assert.IsTrue(run.Frame.Stunts.NeedsNewTilt);
            Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
            for (int i = 0; i < 120 && run.Frame.HolderIndex == 0; i++)
            {
                Assert.AreEqual(StuntAction.None, run.Frame.Stunts.Available);
                run.Step(Step, new RunInput { Pressed = true, Tilt = 1 });
            }
            Assert.AreEqual(-1, run.Frame.HolderIndex);
            Assert.AreEqual(100, run.Frame.Stunts.Points);
            Assert.AreEqual(1, run.Frame.Stunts.Turns);
            Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
            Assert.AreEqual(0, run.Frame.Stunts.Flaps);
            Assert.AreEqual(StuntAction.WingFlap, run.Frame.Stunts.Available);
            run.Step(Step, default);
            Assert.IsFalse(run.Frame.Stunts.NeedsNewTilt);
            run.Step(Step, new RunInput { Pressed = true });
            Assert.AreEqual(1, run.Frame.Stunts.Flaps);
        }

        // Place the contact independently on either side of the 360° crossing inside one substep.
        [TestCase(false)]
        [TestCase(true)]
        public void OnlyRotationBeforeSweptAnimalContactIsCommitted(bool afterTurn)
        {
            Launch();
            Until(run, f => f.LockRemaining == 0);
            var motion = new PenguinMotion(settings);
            const float h = .005f;
            for (int i = 0; i < 600; i++)
            {
                var a = run.Frame;
                var b = motion.Fly(a, h, 1);
                double fraction = (1 - (double)a.Stunts.TurnFraction) * 2 * Math.PI / (b.Angle - a.Angle);
                if (fraction > .001 && fraction < .999)
                {
                    motion.BodyCenter(a.X, a.Y, a.Angle, out float x0, out float y0);
                    motion.BodyCenter(b.X, b.Y, b.Angle, out float x1, out float y1);
                    float dx = x1 - x0, dy = y1 - y0, radius = .15f;
                    float entry = (float)((fraction + (afterTurn ? 1 : 0)) * .5);
                    float centre = entry + (radius + PenguinMotion.BodySideRadius) / PenguinMotion.Length(dx, dy);
                    course.Gate = new ActorSpec { Kind = AnimalKind.Giraffe, Radius = radius,
                        X = x0 + centre * dx, Y = y0 + centre * dy };
                    run.Step(h, new RunInput { Tilt = 1, Pressed = true });
                    Assert.AreEqual(0, run.Frame.HolderIndex);
                    Assert.AreEqual(afterTurn ? 100 : 0, run.Frame.Stunts.Points);
                    Assert.AreEqual(0, run.Frame.Stunts.Flaps);
                    Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
                    CollectionAssert.AreEqual(afterTurn ? new[] { EventKind.StuntReady, EventKind.Catch }
                        : new[] { EventKind.Catch }, run.Events.Select(e => e.Kind));
                    return;
                }
                run.Step(h, new RunInput { Tilt = 1 });
            }
            Assert.Fail("The test flight never crossed an interior 360° boundary.");
        }

        [Test]
        public void EarlyPressPauseAndRetryCannotScheduleFutureStunts()
        {
            var flow = new RunFlow(course, settings);
            flow.Press();
            for (int i = 0; i < 52; i++) flow.Step(Step, 0, out _);
            flow.Release();
            flow.Step(Step, 0, out _);
            for (int i = 0; i < 220 && flow.Frame.Stunts.Points == 0; i++)
            {
                flow.Press();
                flow.Release();
                flow.Step(Step, flow.Frame.Phase == RunPhase.Flight && flow.Frame.LockRemaining == 0 ? 1 : 0, out _);
            }
            Assert.AreEqual(100, flow.Frame.Stunts.Points);
            flow.Step(Step, 0, out _);
            Assert.AreEqual(0, flow.Frame.Stunts.Flaps);
            flow.Press();
            flow.TogglePause();
            var paused = flow.Frame;
            flow.Press();
            Assert.IsFalse(flow.Step(Step, 1, out _));
            Assert.AreEqual(paused, flow.Frame);
            flow.TogglePause();
            flow.Step(Step, 0, out var resumed);
            Assert.IsFalse(resumed.Pressed);
            Assert.AreEqual(100, flow.Frame.Stunts.Points);
            flow.Press();
            flow.Press();
            flow.Step(Step, 0, out var used);
            Assert.IsTrue(used.Pressed);
            flow.Step(Step, 0, out var held);
            Assert.IsFalse(held.Pressed);
            Assert.AreEqual(1, flow.Frame.Stunts.Flaps);
            flow.Restart();
            flow.Step(Step, 0, out _);
            Assert.AreEqual(RunPhase.Ready, flow.Frame.Phase);
            Assert.AreEqual(default(StuntState), flow.Frame.Stunts);
        }

        [TestCase(27.81f, false)]
        [TestCase(27.87f, true)]
        public void LandingAndCompletingATurnInOneSubstepRespectTheirOrder(float torque, bool earned)
        {
            // Both trajectories cross 360° in the same substep as the floor. A small difference
            // in angular acceleration moves the crossing from just after touchdown to just before.
            settings.TurnAcceleration = torque;
            Launch();
            Until(run, f => f.LockRemaining == 0);
            var motion = new PenguinMotion(settings);
            const float h = .005f;
            for (int i = 0; i < 800; i++)
            {
                var a = run.Frame;
                var b = motion.Fly(a, h, 1);
                run.Step(h, new RunInput { Tilt = 1, Pressed = true });
                if (run.Frame.Phase != RunPhase.Slide) continue;
                double crossing = (1 - (double)a.Stunts.TurnFraction) * 2 * Math.PI / (b.Angle - a.Angle);
                float high = a.Y - motion.FloorY(a.Angle), low = b.Y - motion.FloorY(b.Angle);
                Assert.That(crossing, Is.InRange(0d, 1d));
                Assert.AreEqual(earned, crossing < high / (high - low));
                Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
                Assert.AreEqual(earned ? 100 : 0, run.Frame.Stunts.Points);
                Assert.AreEqual(earned ? StuntAction.BellyHop : StuntAction.None, run.Frame.Stunts.Available);
                Assert.AreEqual(0, run.Frame.Stunts.Hops);
                CollectionAssert.AreEqual(earned ? new[] { EventKind.StuntReady, EventKind.Land }
                    : new[] { EventKind.Land }, run.Events.Select(e => e.Kind));
                return;
            }
            Assert.Fail("No ground contact.");
        }

        [Test]
        public void AKeyHeldThroughReleaseStillSteersButCannotFarmTheNextTurn()
        {
            Earn();
            run.Step(Step, new RunInput { Pressed = true, Tilt = 1 });
            var f = run.Frame;
            var motion = new PenguinMotion(settings);
            motion.BodyCenter(f.X, f.Y, f.Angle, out float x, out float y);
            course.Gate = new ActorSpec { Kind = AnimalKind.Elephant, X = x, Y = y, Radius = .2f };
            run.Step(Step, new RunInput { Tilt = 1 });
            Assert.AreEqual(RunPhase.Held, run.Frame.Phase);
            Until(run, p => p.HolderIndex == -1, 1);
            float releaseAngle = run.Frame.Angle;
            Until(run, p => p.Angle > releaseAngle + 2 * Math.PI, 1);
            Assert.Greater(run.Frame.InputAcceleration, 0);
            Assert.IsTrue(run.Frame.Stunts.NeedsNewTilt);
            Assert.AreEqual(0, run.Frame.Stunts.Points);
            Assert.AreEqual(1, run.Frame.Stunts.Turns);
            run.Step(Step, default);
            Assert.IsFalse(run.Frame.Stunts.NeedsNewTilt);
            Assert.AreEqual(0, run.Frame.Stunts.TurnFraction);
            run.Step(Step, new RunInput { Tilt = 1 });
            Assert.Greater(run.Frame.Stunts.TurnFraction, 0);
        }

        [TestCase("FlapDeltaSpeed", 0f)]
        [TestCase("BellyHopSpeed", 41f)]
        public void BothGainsSurviveTableRoundTripAndRejectUnusableValues(string field, float invalid)
        {
            var draft = new RoundTuning();
            draft.Flight.BellyHopSpeed = 10.5f;
            draft.Flight.FlapDeltaSpeed = 16.5f;
            var copy = TuningSheet.Parse(TuningSheet.Format(draft));
            Assert.AreEqual(10.5f, copy.Flight.BellyHopSpeed);
            Assert.AreEqual(16.5f, copy.Flight.FlapDeltaSpeed);
            typeof(FlightSettings).GetField(field).SetValue(copy.Flight, invalid);
            var error = Assert.Throws<FormatException>(() => TuningSheet.Parse(TuningSheet.Format(copy)));
            StringAssert.Contains(field, error.Message);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void WorkbenchKeepsMatchedInputsWhenThereIsNoChanceToSpend(int direction)
        {
            var draft = new RoundTuning();
            draft.Course.FirstMin = draft.Course.FirstMax = 255;
            draft.Course.GapMin = draft.Course.GapMax = 500;
            string revision = TuningSheet.Hash(draft);
            StuntStudy.Result Run(StuntStudy.Route route) => StuntStudy.Play(draft, Step, 51, direction, route, 3, 20);
            var settle = Run(StuntStudy.Route.Settle);
            var flap = Run(StuntStudy.Route.Flap);
            var keep = Run(StuntStudy.Route.Keep);
            var hop = Run(StuntStudy.Route.Hop);
            Assert.AreEqual(-1, flap.Spent);
            Assert.AreEqual(-1, hop.Spent);
            Assert.AreEqual(settle, flap);
            Assert.AreEqual(keep, hop);
            Assert.Greater(keep.Filled, 0);
            Assert.AreEqual(revision, TuningSheet.Hash(draft));
        }

        [Test]
        public void WorkbenchMatchesTheReferenceCourseAndRespectsDraftGains()
        {
            // Fixed test input, independent of whichever publication the designer is editing.
            var draft = new RoundTuning();
            draft.Course = new CourseSettings { FirstMin = 20, FirstMax = 53, GapMin = 53, GapMax = 153 };
            draft.Animal(AnimalKind.Runner).Weight = 10;
            draft.Animal(AnimalKind.Giraffe).Weight = 15;
            draft.Animal(AnimalKind.Penguin).Weight = 45;
            StuntStudy.Result Run(StuntStudy.Route route) => StuntStudy.Play(draft, Step, 51, 1, route);
            var settle = Run(StuntStudy.Route.Settle);
            var flap = Run(StuntStudy.Route.Flap);
            var keep = Run(StuntStudy.Route.Keep);
            var hop = Run(StuntStudy.Route.Hop);
            Assert.AreEqual(AnimalKind.Penguin, settle.First);
            Assert.AreEqual(AnimalKind.Elephant, flap.First);
            Assert.AreEqual(AnimalKind.Penguin, keep.First);
            Assert.AreEqual(AnimalKind.Giraffe, hop.First);
            Assert.Greater(flap.Spent, flap.Filled);
            Assert.Greater(hop.Spent, flap.Spent);
            Assert.AreEqual(0, hop.VyBefore);
            Assert.Less(flap.VxAfter, flap.VxBefore);
            Assert.Less(hop.VxAfter, hop.VxBefore);
            Assert.AreEqual(RunPhase.Finished, hop.Phase);
            draft.Flight.BellyHopSpeed += 1;
            Assert.Greater(Run(StuntStudy.Route.Hop).VyAfter, hop.VyAfter);
            StringAssert.Contains("空中扑翼", StuntStudy.Describe(draft, 51, 1, .2f, .44f));
        }
    }
}
