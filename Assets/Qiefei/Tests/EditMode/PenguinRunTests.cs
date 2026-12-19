using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Qiefei.Tests
{
    // Flow: button-level input -> production Rules -> public frames and facts. No privileged state setters.
    public sealed class PenguinRunTests
    {
        const float Dt = 0.02f;

        // Actor paths are supplied explicitly so a physics/score regression cannot hide behind a level edit.
        sealed class Course : ICourse
        {
            public SurfaceKind Surface = SurfaceKind.Snow;
            public Func<int, float, ActorSpec> Actor;
            public int FirstNear(float x) => 0;
            public SurfaceKind SurfaceAt(float x) => Surface;
            public ActorSpec ActorAt(int index, float time) => Actor == null ? default : Actor(index, time);
        }

        static RunInput Input(int i, int release) =>
            new RunInput { Pressed = i == 0, Released = i == release };

        static bool Has(PenguinRun run, EventKind kind)
        {
            foreach (RunEvent fact in run.Events)
                if (fact.Kind == kind) return true;
            return false;
        }

        [TestCase(0)]
        [TestCase(18)]
        [TestCase(62)]
        public void SwingOutsideWindowMissesAndCanRestart(int release)
        {
            var run = new PenguinRun(new Course(), new FlightSettings());
            int hits = 0, misses = 0;
            for (int i = 0; i < 150; i++)
            {
                run.Step(Dt, Input(i, release));
                if (Has(run, EventKind.Hit)) hits++;
                if (Has(run, EventKind.Miss)) misses++;
            }
            Assert.That(hits, Is.Zero);
            Assert.That(misses, Is.EqualTo(1));
            Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Miss));
            run.Reset();
            Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Ready));
            Assert.That(run.Frame.HolderIndex, Is.EqualTo(-1));
            Assert.That(run.Frame.Distance, Is.Zero);
            Assert.That(run.Events.Count, Is.Zero);
        }

        [TestCase(0.18f, 0.02f)]
        [TestCase(0.33f, -0.06f)]
        public void LaunchPointsFromClubToConfiguredPivot(float forward, float up)
        {
            var settings = new FlightSettings { PivotForward = forward, PivotUp = up };
            var run = new PenguinRun(new Course(), settings);
            // A released penguin still has its full fall ahead. Undo only the fraction spent in flight.
            for (int i = 0; i < 2600; i++)
            {
                run.Step(0.001f, Input(i, 1020));
                if (!Has(run, EventKind.Hit)) continue;
                RunFrame f = run.Frame;
                PenguinRun.BatTip(f.Swing - f.PhaseTime / settings.SwingSeconds, f.Charge, out float bx, out float by);
                float dx = f.X - f.PhaseTime * f.Vx - bx, dy = f.Y - f.PhaseTime * f.Vy - by;
                // The 1 ms step contains at most one flight tail. Undo gravity first, then the
                // speed lost to drag, to compare the actual exit velocity at the instant of impact.
                float initialY = f.Vy + (f.GravityFree ? 0 : settings.Gravity * f.PhaseTime);
                float speed = (float)Math.Sqrt(f.Vx * f.Vx + initialY * initialY) + f.DragAcceleration * f.PhaseTime;
                Assert.That(Math.Atan2(initialY, f.Vx) * 180 / Math.PI, Is.EqualTo(f.LaunchDegrees).Within(.002));
                Assert.That(f.LaunchDegrees, Is.EqualTo(Math.Atan2(dy, dx) * 180.0 / Math.PI).Within(.002));
                Assert.That(dx * f.Vx + dy * f.Vy, Is.GreaterThan(0));
                Assert.That(speed, Is.EqualTo(f.LaunchSpeed).Within(.001));
                Assert.That(f.LaunchSpeed, Is.EqualTo(settings.MinimumLaunchSpeed +
                    (settings.MaximumLaunchSpeed - settings.MinimumLaunchSpeed) * f.Charge).Within(0.001));
                Assert.That(Math.Abs(f.Omega), Is.GreaterThan(0));
                return;
            }
            Assert.Fail("The club never hit the falling body.");
        }

        [Test]
        public void InitialLockIgnoresTiltAndUnlockAllowsOppositeTurns()
        {
            var left = new PenguinRun(new Course(), new FlightSettings());
            var right = new PenguinRun(new Course(), new FlightSettings());
            bool sawLock = false;
            for (int i = 0; i < 180; i++)
            {
                RunInput a = Input(i, 50), b = a;
                a.Tilt = -1;
                b.Tilt = 1;
                left.Step(Dt, a);
                right.Step(Dt, b);
                if (left.Frame.LockRemaining > 0 && right.Frame.LockRemaining > 0)
                {
                    Assert.That(left.Frame.Angle, Is.EqualTo(right.Frame.Angle));
                    sawLock = true;
                }
                if (sawLock && left.Frame.Phase == RunPhase.Flight && left.Frame.LockRemaining == 0 &&
                    right.Frame.Omega > left.Frame.Omega + 0.05f) return;
            }
            Assert.Fail("Opposite buttons did not diverge after the initial control lock.");
        }

        [Test]
        public void FastPositiveAlignmentKeepsExistingVerticalMotionAndPivotStaysBelowLimit()
        {
            // Preserve the previous slow launch fixture so alignment occurs before the low ceiling.
            var settings = new FlightSettings { StreamlineSpeed = 8f, MaintainGlideSpeed = 7f,
                ViewBottom = -1.8f, ViewHeight = 10f, MaximumLaunchSpeed = 25, MinimumLaunchSpeed = 10,
                ReferenceAirspeed = 20, SideDrag = .045f, RiseAdvanceSeconds = 0,
                ReboundDelaySeconds = 0, DropToSwingSeconds = 1.02f };
            var run = new PenguinRun(new Course(), settings);
            bool ceiling = false, aligned = false;
            for (int i = 0; i < 6000; i++)
            {
                // The redesigned flight model needs an aligned climbing sample before the low ceiling.
                run.Step(0.001f, Input(i, 1020));
                RunFrame f = run.Frame;
                if (f.Phase != RunPhase.Flight) continue;
                Assert.That(f.Y, Is.LessThanOrEqualTo(settings.HeightLimit + 0.00005f));
                if (Math.Abs(f.Y - settings.HeightLimit) < 0.001 && f.Vy <= 0) ceiling = true;
                if (f.GravityFree)
                {
                    float dot = f.Vx * (float)Math.Cos(f.Angle) + f.Vy * (float)Math.Sin(f.Angle);
                    Assert.That(dot, Is.GreaterThan(0));
                    if (Math.Abs(f.Vy) > 0.1f) aligned = true;
                }
            }
            Assert.That(ceiling, Is.True);
            Assert.That(aligned, Is.True);
        }

        [TestCase(AnimalKind.Elephant)]
        [TestCase(AnimalKind.Giraffe)]
        [TestCase(AnimalKind.Runner)]
        [TestCase(AnimalKind.Penguin)]
        public void RelayHasOneOwnerAndNoSecondLaunchLock(AnimalKind kind)
        {
            var course = new Course { Actor = (index, t) => index > 1 ? default : new ActorSpec {
                Index = index, Kind = kind, X = 3f + (kind == AnimalKind.Runner ? (t - 1) * 2 : 0),
                Y = 2f, Radius = 3f
            } };
            var run = new PenguinRun(course, new FlightSettings());
            bool caught = false;
            float entryX = 0;
            for (int i = 0; i < 450; i++)
            {
                run.Step(Dt, Input(i, 51));
                if (Has(run, EventKind.Catch) && !caught)
                {
                    Assert.That(run.Frame.HolderIndex, Is.EqualTo(0), "Equal-time hits use stable course order.");
                    Assert.That(run.Frame.Phase, Is.EqualTo(kind == AnimalKind.Penguin ? RunPhase.Stacked : RunPhase.Held));
                    entryX = run.Frame.X;
                    caught = true;
                }
                if (Has(run, EventKind.Release))
                {
                    Assert.That(caught, Is.True);
                    // Overlapping second actor may legally receive an immediate handoff in the same Step.
                    Assert.That(run.Frame.LockRemaining, Is.Zero);
                    Assert.That(run.Frame.X, Is.GreaterThan(entryX));
                    return;
                }
            }
            Assert.Fail("Expected the actor to catch and release the player.");
        }

        [Test]
        public void OverlappingActorsMustEachSeeSeparationBeforeRecapturing()
        {
            // Two coincident zones remain occupied well past both release times. Each actor gets one turn.
            var course = new Course { Actor = (index,t) => index > 1 ? default : new ActorSpec {
                Index = index, Kind = index == 0 ? AnimalKind.Elephant : AnimalKind.Giraffe,
                X = 3, Y = 2, Radius = 60
            } };
            var run = new PenguinRun(course, new FlightSettings());
            var catches = new List<AnimalKind>();
            for (int i = 0; i < 350; i++)
            {
                run.Step(Dt, Input(i, 51));
                foreach (var fact in run.Events)
                    if (fact.Kind == EventKind.Catch) catches.Add(fact.Animal);
            }
            CollectionAssert.AreEqual(new[] { AnimalKind.Elephant, AnimalKind.Giraffe }, catches);
        }

        [Test]
        public void ScoreKeepsExact115MetrePeakEvenWhenTheSameStepEndsAt110()
        {
            // A nonzero world origin catches accidental use of absolute X as the distance.
            const float origin = 23f;
            var distance = new RunDistance();
            distance.Reset(origin);
            Assert.That(distance.Record(origin + 80), Is.EqualTo(80));
            Assert.That(distance.Record(origin + 100), Is.EqualTo(100));
            // These two accepted subsegments are delivered before the next published frame.
            Assert.That(distance.Record(origin + 115), Is.EqualTo(115));
            Assert.That(distance.Record(origin + 110), Is.EqualTo(115));
            distance.Reset(origin);
            Assert.That(distance.Record(origin), Is.Zero);
        }

        [Test]
        public void DistantPeakSurvivesABackwardsCarry()
        {
            var course = new Course { Actor = (index,t) => index != 0 ? default : new ActorSpec {
                Index = 0, Kind = AnimalKind.Runner, X = 8f - (t - 1) * 3.5f, Y = 2.2f, Radius = 2.4f
            } };
            var run = new PenguinRun(course, new FlightSettings());
            float peak = 0;
            bool backtracked = false;
            for (int i = 0; i < 450; i++)
            {
                run.Step(Dt, Input(i, 52));
                RunFrame f = run.Frame;
                Assert.That(f.Distance, Is.GreaterThanOrEqualTo(peak));
                peak = f.Distance;
                if (f.Phase == RunPhase.Held && f.Distance > 1 && f.X < f.Distance - 0.5f)
                    backtracked = true;
            }
            Assert.That(backtracked, Is.True);
        }

        [Test]
        public void IdenticalFlightsStopFarthestOnIceAndFinishOnce()
        {
            var distances = new List<float>();
            foreach (var surface in new[] { SurfaceKind.Powder, SurfaceKind.Snow, SurfaceKind.Ice })
            {
                var run = new PenguinRun(new Course { Surface = surface }, new FlightSettings());
                int launches = 0, finishes = 0;
                // A full-speed launch on friction-only ice may slide for more than thirty seconds.
                for (int i = 0; i < 4500; i++)
                {
                    run.Step(Dt, Input(i, 52));
                    if (Has(run, EventKind.Hit)) launches++;
                    if (Has(run, EventKind.Finish)) finishes++;
                }
                Assert.That(launches, Is.EqualTo(1));
                Assert.That(finishes, Is.EqualTo(1));
                Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Finished));
                distances.Add(run.Frame.Distance);
            }
            Assert.That(distances[1], Is.GreaterThan(distances[0] + 1));
            Assert.That(distances[2], Is.GreaterThan(distances[1] + 1));
        }
    }
}
