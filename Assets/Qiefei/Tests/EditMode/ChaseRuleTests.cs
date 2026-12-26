using System;
using System.Linq;
using NUnit.Framework;

namespace Qiefei.Tests
{
    // Flow: 正常输入 -> 确认轨迹 -> 越线、交接和暂停。测试不改写 PenguinRun 内部的运动。
    public class ChaseRuleTests
    {
        sealed class Lane : ICourse
        {
            public AnimalKind Kind;
            public int FirstNear(float x) => 0;
            public ActorSpec ActorAt(int index, float time) => index != 0 ? default : new ActorSpec
            {
                Index = 0, Kind = Kind, Y = .68f, Radius = 1.25f,
                X = 455 + (Kind == AnimalKind.Runner ? 3 * time : 0)
            };
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
        }

        static RunInput Input(int i) => new RunInput { Pressed = i == 0, Released = i == 52 };
        static float Speed(RunFrame f) => (float)Math.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy);

        [Test]
        public void ExactTieDoesNotGrantAnExtraFlightEvenAtRest()
        {
            var first = new PenguinRun(new Lane(), new FlightSettings());
            int i = 0;
            for (; i < 4000 && first.Frame.Phase != RunPhase.Finished; i++)
                first.Step(.02f, Input(i));
            Assert.AreEqual(RunPhase.Finished, first.Frame.Phase);
            Assert.Greater(first.Frame.Distance, 0);
            var second = new PenguinRun(new Lane(), new FlightSettings(),
                new ChaseGoal(first.Frame.Distance, new ChaseTuning()));
            for (int j = 0; j < i; j++) second.Step(.02f, Input(j));
            Assert.AreEqual(first.Frame, second.Frame);
            Assert.False(second.Frame.Chase.Started);
        }

        [Test]
        public void RealCrossingIsOnceAtFullSpeedWithoutTouchingTimeOrEarlierTravel()
        {
            var tuning = new ChaseTuning();
            var run = new PenguinRun(new Lane(), new FlightSettings(), new ChaseGoal(320, tuning));
            tuning.BoostSpeed = 1;
            // 越线前调整工作台也不影响已经抽好的这一棒。
            float expected = new ChaseGoal(320, new ChaseTuning()).Seconds;
            tuning.BoostMinSeconds = tuning.BoostMaxSeconds = .08f;
            var control = new PenguinRun(new Lane(), new FlightSettings());
            int bursts = 0, active = 0;
            for (int i = 0; i < 780; i++)
            {
                var previous = run.Frame;
                run.Step(.02f, Input(i));
                control.Step(.02f, Input(i));
                RunFrame f = run.Frame;
                bursts += run.Events.Count(e => e.Kind == EventKind.SnowBurst);
                if (!f.Chase.Crossed)
                {
                    Assert.LessOrEqual(f.Distance, 320);
                    Assert.AreEqual(control.Frame, f);
                    continue;
                }
                if (!previous.Chase.Crossed)
                {
                    Assert.LessOrEqual(previous.Distance, 320);
                    Assert.Greater(f.Distance, 320);
                    Assert.That(f.Chase.StartedAt, Is.EqualTo(f.Chase.CrossedAt));
                    Assert.That(f.Chase.Duration, Is.EqualTo(expected));
                }
                Assert.That(f.Time - previous.Time, Is.EqualTo(.02f).Within(.0001f));
                Assert.That(f.LaunchSpeed, Is.EqualTo(control.Frame.LaunchSpeed));
                if (!f.Chase.Active(f.Time)) continue;
                Assert.That(Speed(f), Is.EqualTo(132f).Within(.002f));
                active++;
            }
            Assert.That(active*.02f, Is.EqualTo(expected).Within(.025f));
            Assert.AreEqual(1, bursts);
            Assert.False(run.Frame.Chase.Active(run.Frame.Time));
            Assert.Greater(run.Frame.Distance, control.Frame.Distance + 40);
        }

        [TestCase(AnimalKind.Giraffe)]
        [TestCase(AnimalKind.Elephant)]
        [TestCase(AnimalKind.Penguin)]
        [TestCase(AnimalKind.Runner)]
        public void HeldCrossingWaitsForTheRealReleaseAndNeverStealsTheActor(AnimalKind animal)
        {
            // 第一次记录一段真实接力的中点，再把旗摆在这段路上，比较每个接触姿态。
            var lane = new Lane { Kind = animal };
            var baseline = new PenguinRun(lane, new FlightSettings());
            float first = 0, last = 0;
            for (int i = 0; i < 1500; i++)
            {
                baseline.Step(.02f, Input(i));
                var f = baseline.Frame;
                if (f.HolderIndex >= 0)
                {
                    if (first == 0) first = f.Distance;
                    last = f.Distance;
                }
                else if (first > 0) break;
            }
            Assert.Greater(last, first);
            float target = (first + last) / 2;
            var run = new PenguinRun(lane, new FlightSettings(), new ChaseGoal(target, new ChaseTuning()));
            baseline.Reset();
            bool pending = false;
            int bursts = 0;
            for (int i = 0; i < 1400; i++)
            {
                run.Step(.02f, Input(i));
                baseline.Step(.02f, Input(i));
                var f = run.Frame;
                if (f.Chase.Crossed && f.HolderIndex >= 0)
                {
                    Assert.AreEqual(animal, f.HolderKind);
                    Assert.AreEqual(baseline.Frame.X, f.X);
                    Assert.AreEqual(baseline.Frame.Y, f.Y);
                    Assert.IsFalse(f.Chase.Started);
                    pending = true;
                }
                if (!run.Events.Any(e => e.Kind == EventKind.SnowBurst)) continue;
                Assert.IsTrue(pending);
                Assert.IsTrue(run.Events.Any(e => e.Kind == EventKind.Release));
                Assert.AreEqual(RunPhase.Flight, f.Phase);
                Assert.Greater(f.Chase.StartedAt, f.Chase.CrossedAt);
                Assert.GreaterOrEqual(Speed(f), 131.99f);
                Assert.Zero(f.LockRemaining);
                bursts++;
            }
            Assert.AreEqual(1, bursts);
        }

        [Test]
        public void SlideReentersFlightAndRealContactsDoNotConsumeOrRenewTheRemainingReward()
        {
            var goal = new ChaseGoal(35, new ChaseTuning());
            var f = new RunFrame { Phase = RunPhase.Slide, Distance = 35, Time = 4, Vx = 3, Angle = .32f };
            Assert.False(SnowChase.Commit(ref f, goal));
            f.Distance += .01f;
            Assert.True(SnowChase.Commit(ref f, goal));
            Assert.AreEqual(8, f.Vy);
            Assert.AreEqual(.32f, f.Angle);
            Assert.AreEqual(RunPhase.Flight, f.Phase);
            Assert.That(Speed(f), Is.EqualTo(132).Within(.001f));
            // 同一笔推进遇到真实接住、放手和着陆时可分段用完，绝不重置已用额度。
            SnowChase.Interrupt(ref f, 4.12f);
            f.Phase = RunPhase.Stacked;
            f.Time = 5.12f;
            f.Vx = 11;
            Assert.False(f.Chase.Active(f.Time));
            SnowChase.Interrupt(ref f, 5f);
            Assert.AreEqual(goal.Seconds, f.Chase.Duration);
            Assert.That(f.Chase.Elapsed(f.Time), Is.EqualTo(.12f).Within(.00001f));
            Assert.Zero(f.Chase.ContactFade(4.3f));
            Assert.False(SnowChase.Commit(ref f, goal));
            Assert.AreEqual(11, f.Vx);
            f.Phase = RunPhase.Flight;
            Assert.False(SnowChase.Commit(ref f, goal));
            Assert.That(Speed(f), Is.EqualTo(132).Within(.001f));
            Assert.That(f.Chase.Remaining(f.Time), Is.EqualTo(goal.Seconds - .12f).Within(.00001f));
            SnowChase.Interrupt(ref f, 5.2f);
            f.Phase = RunPhase.Slide;
            f.Time = 5.203f;
            f.Vy = 0;
            Assert.False(SnowChase.Commit(ref f, goal));
            Assert.AreEqual(RunPhase.Flight, f.Phase);
            Assert.AreEqual(8, f.Vy);
            Assert.That(f.Chase.Elapsed(f.Time), Is.EqualTo(.2f).Within(.00001f));
            f.Time += goal.Seconds;
            SnowChase.Interrupt(ref f, f.Time);
            f.Phase = RunPhase.Slide;
            Assert.False(SnowChase.Commit(ref f, goal));
            Assert.AreEqual(RunPhase.Slide, f.Phase);
            f.Distance = 26;
            Assert.False(SnowChase.Commit(ref f, goal));
            f.Distance = 50;
            Assert.False(SnowChase.Commit(ref f, goal));
        }

        // 同种子只取一次，足够多种子覆盖整段。时长不能被进度、重试次数或目标距离调制。
        [Test]
        public void IndependentRewardDurationCoversBothEndsAndReplaysAcrossRestarts()
        {
            var c = new ChaseTuning();
            double sum = 0;
            var bins = new int[10];
            for (int i = -5000; i < 5000; i++)
            {
                float t = new ChaseGoal(320, c, i).Seconds;
                Assert.AreEqual(t, new ChaseGoal(5500, c, i).Seconds);
                Assert.That(t, Is.InRange(3f, 5f));
                bins[Math.Min(9, (int)((t - 3f)*5))]++;
                sum += t;
            }
            Assert.That(sum / 10000, Is.EqualTo(4).Within(.03));
            foreach (int count in bins) Assert.That(count, Is.InRange(850, 1150));
            c.BoostMaxSeconds = c.BoostMinSeconds = 4.1f;
            Assert.AreEqual(4.1f, new ChaseGoal(1, c, int.MinValue).Seconds);
            Assert.AreEqual(4.1f, new ChaseGoal(1, c, int.MaxValue).Seconds);
        }

        [Test]
        public void FasterLaunchVerticalMomentumLockAndTurnsSurvivePayment()
        {
            var f = new RunFrame { Phase = RunPhase.Flight, Distance = 3, Vx = 156, Vy = -17,
                Angle = -.15f, Omega = 2, LockRemaining = .13f, LaunchSpeed = 87, Time = .1f };
            var before = f;
            Assert.True(SnowChase.Commit(ref f, new ChaseGoal(2, new ChaseTuning())));
            Assert.True(f.Chase.Active(f.Time));
            f.Chase = default;
            Assert.AreEqual(before, f);
        }

        [Test]
        public void DisabledBoostStillMarksProgressAndInvalidGoalsStayQuiet()
        {
            var f = new RunFrame { Phase = RunPhase.Flight, Distance = 500, Vx = 79, Vy = -3 };
            foreach (var invalid in new[] { float.NaN, -5, 0, float.PositiveInfinity })
                Assert.False(SnowChase.Commit(ref f, new ChaseGoal(invalid, new ChaseTuning())));
            Assert.False(f.Chase.Crossed);
            Assert.False(SnowChase.Commit(ref f, new ChaseGoal(200, new ChaseTuning { BoostEnabled = 0 })));
            Assert.True(f.Chase.Crossed);
            Assert.False(f.Chase.Started);
            Assert.AreEqual(79, f.Vx);
            Assert.AreEqual(-3, f.Vy);
        }

        [Test]
        public void PauseFreezesTheRealBoostAndRestartClearsTheGoal()
        {
            var flow = new RunFlow(new Lane(), new FlightSettings(), new ChaseGoal(320, new ChaseTuning()));
            flow.Press();
            for (int i = 0; i < 550 && !flow.Frame.Chase.Started; i++)
            {
                if (i == 52) flow.Release();
                flow.Step(.02f, 0, out _);
            }
            var frozen = flow.Frame;
            Assert.True(frozen.Chase.Active(frozen.Time));
            flow.TogglePause();
            for (int i = 0; i < 60; i++) Assert.False(flow.Step(.02f, 1f, out _));
            Assert.AreEqual(frozen, flow.Frame);
            flow.TogglePause();
            Assert.True(flow.Step(.02f, -1f, out var control));
            Assert.AreEqual(-1, control.Tilt);
            Assert.IsTrue(flow.Frame.Chase.Active(flow.Frame.Time));
            Assert.False(flow.Events.Any(e => e.Kind == EventKind.SnowBurst));
            flow.NextGoal = default;
            flow.Restart();
            flow.Press();
            for (int i = 0; i < 400; i++)
            {
                if (i == 52) flow.Release();
                flow.Step(.02f, 0, out _);
            }
            Assert.Greater(flow.Frame.Distance, 320);
            Assert.False(flow.Frame.Chase.Crossed);
        }
    }
}
