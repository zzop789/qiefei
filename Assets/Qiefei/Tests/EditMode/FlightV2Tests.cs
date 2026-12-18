using System;
using NUnit.Framework;

namespace Qiefei.Tests
{
    public sealed class FlightV2Tests
    {
        const float Dt = 0.005f;
        const float Degrees = (float)(Math.PI / 180);

        static RunFrame Start(float vx, float vy, float angle) =>
            new RunFrame { Phase = RunPhase.Flight, Vx = vx, Vy = vy, Angle = angle, Y = 4f };

        [Test]
        public void ReleasePreservesInertiaAndOppositeKeysHaveOppositeTorque()
        {
            var settings = new FlightSettings { AlignmentTorque = 0, AirAngularDamping = 0 };
            var motion = new PenguinMotion(settings);
            var f = Start(16, 0, 0.3f);
            f.Omega = 2.1f;
            var neutral = motion.Fly(f, Dt, 0);
            var left = motion.Fly(f, Dt, -1);
            var right = motion.Fly(f, Dt, 1);
            Assert.That(neutral.InputAcceleration, Is.Zero);
            Assert.That(neutral.Omega, Is.EqualTo(f.Omega));
            Assert.That(neutral.Angle, Is.EqualTo(f.Angle + f.Omega * Dt).Within(0.00001));
            Assert.That(right.Omega - neutral.Omega, Is.EqualTo(settings.TurnAcceleration * Dt).Within(0.00001));
            Assert.That(neutral.Omega - left.Omega, Is.EqualTo(right.Omega - neutral.Omega).Within(0.00001));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void FasterAirTurnsBothSidesBackAndExplainsAngularChange(int side)
        {
            // Exercise the production gains at their reference velocity rather than the former slow cruise.
            var settings = new FlightSettings { Gravity = 0 };
            var motion = new PenguinMotion(settings);
            var fast = motion.Fly(Start(settings.ReferenceAirspeed, 0, side * 45 * Degrees), Dt, 0);
            var slow = motion.Fly(Start(5, 0, side * 45 * Degrees), Dt, 0);
            Assert.That(side * fast.AlignmentAcceleration, Is.LessThan(side * slow.AlignmentAcceleration));
            Assert.That(side * slow.AlignmentAcceleration, Is.LessThan(0));
            Assert.That(fast.Omega, Is.EqualTo(Dt * (fast.AlignmentAcceleration + fast.DampingAcceleration)).Within(0.00001));
            for (int i = 0; i < 149; i++)
            {
                fast = motion.Fly(fast, Dt, 0);
                slow = motion.Fly(slow, Dt, 0);
            }
            Assert.That(Math.Abs(fast.AttackAngle), Is.LessThan(12 * Degrees));
            Assert.That(Math.Abs(slow.AttackAngle), Is.GreaterThan(20 * Degrees));
        }

        [Test]
        public void BroadsideLosesAtLeastThreeMetresInOneSecond()
        {
            // Keep the historical coefficient as an independent integrator regression.
            var settings = new FlightSettings { Gravity = 0, AlignmentTorque = 0, AirAngularDamping = 0, NoseDrag = .008f, SideDrag = .045f };
            var motion = new PenguinMotion(settings);
            var nose = Start(20, 0, 0);
            var side = Start(20, 0, 90 * Degrees);
            for (int i = 0; i < 200; i++)
            {
                nose = motion.Fly(nose, Dt, 0);
                side = motion.Fly(side, Dt, 0);
            }
            Assert.That(nose.Vx, Is.EqualTo(17.24f).Within(0.02f));
            Assert.That(side.Vx, Is.EqualTo(10.53f).Within(0.02f));
            Assert.That(nose.X - side.X, Is.GreaterThan(3f));
        }

        [TestCase(-20)]
        [TestCase(0)]
        [TestCase(20)]
        public void GlideFollowsExistingVelocityAndStallRestoresGravity(int pathDegrees)
        {
            var motion = new PenguinMotion(new FlightSettings());
            float angle = pathDegrees * Degrees;
            var f = Start(100 * (float)Math.Cos(angle), 100 * (float)Math.Sin(angle), angle);
            var next = motion.Fly(f, Dt, 0);
            Assert.IsTrue(next.GravityFree);
            Assert.That(next.Vy, Is.EqualTo(f.Vy * next.Vx / f.Vx).Within(0.00001));
            f = Start(8, 0, 0);
            f.GravityFree = true;
            var stalled = motion.Fly(f, Dt, 0);
            Assert.IsFalse(stalled.GravityFree);
            Assert.That(stalled.Vy, Is.EqualTo(-9.81f * Dt).Within(0.00001));
        }

        [Test]
        public void EntryAndExitThresholdsRemainSeparate()
        {
            var motion = new PenguinMotion(new FlightSettings());
            var f = Start(77, 0, 27 * Degrees);
            Assert.IsFalse(motion.Fly(f, Dt, 0).GravityFree);
            f.GravityFree = true;
            Assert.IsTrue(motion.Fly(f, Dt, 0).GravityFree);
            f.Angle = 40 * Degrees;
            Assert.IsFalse(motion.Fly(f, Dt, 0).GravityFree);
        }

        [Test]
        public void TwoControlsFromTheSameSeedAndLaunchReachDifferentFirstAnimals()
        {
            RunFrame earlyRelease = FirstCatch(4);
            RunFrame sustained = FirstCatch(int.MaxValue);
            // Same seed and inputs as before. The long-range profile reaches different spawn indices.
            Assert.That(earlyRelease.HolderKind, Is.EqualTo(AnimalKind.Elephant));
            Assert.That(earlyRelease.HolderIndex, Is.EqualTo(7));
            Assert.That(sustained.HolderKind, Is.EqualTo(AnimalKind.Runner));
            Assert.That(sustained.HolderIndex, Is.EqualTo(3));
            Assert.That(earlyRelease.X, Is.GreaterThan(sustained.X + 150f));
        }

        // Identical release step and layout. Only D key duration changes after the initial lock.
        static RunFrame FirstCatch(int steerTicks)
        {
            var run = new PenguinRun(new ArcticCourse(13), new FlightSettings());
            int applied = 0;
            for (int i = 0; i < 700; i++)
            {
                bool steer = run.Frame.Phase == RunPhase.Flight && run.Frame.LockRemaining <= 0 && applied < steerTicks;
                if (steer) applied++;
                run.Step(0.02f, new RunInput { Pressed = i == 0, Released = i == 52, Tilt = steer ? 1f : 0f });
                foreach (var fact in run.Events)
                    if (fact.Kind == EventKind.Catch) return run.Frame;
            }
            Assert.Fail("No catch within fourteen simulation seconds.");
            return default;
        }
    }
}
