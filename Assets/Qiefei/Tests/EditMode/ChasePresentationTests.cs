using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    // Flow: 同一展示快照检查小地图、模板、实录风层与数值导入，不读取用户存档。
    public class ChasePresentationTests
    {
        static RunFrame Midair(float distance = 0f) => new RunFrame
        {
            Phase = RunPhase.Flight, PhaseTime = 2, Time = 5,
            LaunchSpeed = 80, Vx = 76, Distance = distance, X = distance, Y = 8
        };

        static ChaseReading Map(RunFrame f, float target = 2000, float countdown = 95)
        {
            var lens = new FlightCameraMotion(new FlightSettings()).Sample(f, 16f / 9, new FlightCameraSettings()).Lens;
            var snow = new SnowReading(target, target-f.Distance, -1, new SnowTuning(), lens, f);
            return new ChaseReading(f, snow, new ChaseTuning { CountdownPercent = countdown }, true);
        }

        [TestCase(0, 0, 2000, false, false)]
        [TestCase(1899.99f, 949, 101, false, false)]
        [TestCase(1900, 950, 100, true, false)]
        [TestCase(1999.99f, 999, 1, true, false)]
        [TestCase(2000, 1000, 0, false, false)]
        [TestCase(2001.2f, 1000, 1, false, true)]
        public void CounterDoesNotRoundUpToAThreshold(float d, int tenths, int metres, bool hot, bool passed)
        {
            var reading = Map(Midair(d));
            Assert.True(reading.Visible && reading.HasGoal);
            Assert.AreEqual(tenths, reading.Tenths);
            Assert.AreEqual(metres, reading.Metres);
            Assert.AreEqual(hot, reading.Hot);
            Assert.AreEqual(passed, reading.Passed);
            Assert.AreEqual(d == 2000, reading.Tied);
            var route = new ChaseRoute(reading);
            if (d < 2000) Assert.Less(route.Bird, route.Flag);
            if (d == 2000) Assert.AreEqual(route.Bird, route.Flag);
            if (d > 2000) Assert.Greater(route.Bird, route.Flag);
        }

        [Test]
        public void ProgressWakesGraduallyWithoutInventingAFirstTarget()
        {
            Assert.False(Map(default).Visible);
            var first = Map(Midair(80), 0);
            Assert.False(first.HasGoal || first.Hot || first.Passed || first.Boosting);
            Assert.AreEqual(80, first.Metres);
            Assert.Zero(Map(Midair(400)).Approach);
            Assert.That(Map(Midair(1450)).Approach, Is.InRange(.1f, .9f));
            Assert.True(Map(Midair(1800), 2000, 90).Hot);
            Assert.False(Map(Midair(1800), 2000, 92).Hot);
            var f = Midair(40000);
            Assert.True(SnowChase.Commit(ref f, new ChaseGoal(1f, new ChaseTuning())));
            f.Time += 10;
            var route = new ChaseRoute(Map(f, 1));
            Assert.That(route.Bird, Is.InRange(30f, 380f));
            Assert.Greater(route.Flag, -1200f);
            // 2000 米被超越后，里程牌改报领先值；不能在地上凭空再喷一次。
            f.Phase = RunPhase.Finished;
            Assert.IsFalse(Map(f, 1).Visible);
            Assert.Zero(Map(f, 1).Glow);
        }

        [Test]
        public void ProjectedLineAndSpeedAgreeAndAnInterruptedJetStaysGone()
        {
            var from = Midair(1999);
            var to = Midair(2001);
            to.Time += .02f;
            Assert.True(SnowChase.Commit(ref to, new ChaseGoal(2000, new ChaseTuning())));
            var sampler = new RunFrameInterpolation();
            var halfway = sampler.Sample(from, to, false, .5f);
            Assert.True(Map(halfway).Tied);
            Assert.False(Map(halfway).Boosting);
            Assert.AreEqual(from.Vx, halfway.Vx);
            var after = sampler.Sample(from, to, false, .8f);
            Assert.True(Map(after).Boosting);
            Assert.AreEqual(132f, after.Vx);
            Assert.AreEqual(after, sampler.Sample(from, to, true, .95f));
            SnowChase.Interrupt(ref to, to.Time + .08f);
            to.Phase = RunPhase.Stacked;
            to.Time += .2f;
            Assert.Less(Map(to).Glow, .5f);
            to.Phase = RunPhase.Flight;
            to.Time += .21f;
            Assert.Zero(Map(to).Glow);
            Assert.False(Map(to).Boosting);
        }

        // 展开取最远距离，不用速度。缩回取显示时钟，动物代运和等待奖励也不会卡在大地图。
        [Test]
        public void MapIsQuietUntilEightyPercentThenReturnsFromTheCrossingRegardlessOfSpeed()
        {
            Assert.AreEqual(1f/3f, Map(Midair(),0).MapSize);
            Assert.AreEqual(1f/3f, Map(Midair(1600)).MapSize);
            Assert.That(Map(Midair(1800)).MapSize, Is.EqualTo(2f/3f).Within(.0001f));
            Assert.That(Map(Midair(1900)).MapSize, Is.EqualTo(.8958333f).Within(.0001f));
            Assert.AreEqual(1, Map(Midair(2000)).MapSize);
            float prev=0;
            for(int m=1600;m<=2000;m++) {float size=Map(Midair(m)).MapSize; Assert.GreaterOrEqual(size,prev);prev=size;}
            var f=Midair(2001);
            f.Phase=RunPhase.Held;
            Assert.False(SnowChase.Commit(ref f, new ChaseGoal(2000,new ChaseTuning())));
            Assert.AreEqual(1,Map(f).MapSize);
            f.Time += 1.2f;
            f.Vx=0;
            Assert.That(Map(f).MapSize, Is.EqualTo(2f/3f).Within(.0001f));
            float half=Map(f).MapSize;
            f.Vx=160;
            f.Distance=6000;
            Assert.AreEqual(half,Map(f).MapSize);
            f.Time+=1.2f;
            Assert.That(Map(f).MapSize,Is.EqualTo(1f/3f).Within(.0001f));
            f.Time+=400;
            Assert.That(Map(f).MapSize,Is.EqualTo(1f/3f).Within(.0001f));
        }

        [Test]
        public void SwayMovesOnlyTheGlidingModelAndUsesTheSamePausedClock()
        {
            var f = Midair(58);
            var tuning = new ChaseTuning();
            f.Time = 1;
            var pose = new GlideSway(f, tuning);
            // 对照上一版满摆幅，新的默认位移为四成。起伏归零只消去上下分量。
            var full = new GlideSway(f, new ChaseTuning { SwayAmount = 1 });
            Assert.That(tuning.SwayAmount, Is.EqualTo(.4f));
            Assert.That(pose.Offset.x, Is.EqualTo(.4f * full.Offset.x).Within(.00001f));
            Assert.That(pose.Offset.x, Is.InRange(.04f, .065f));
            Assert.Greater(Quaternion.Angle(pose.Rotation, Quaternion.identity), 2f);
            var level = new GlideSway(f, new ChaseTuning { SwayHeight = 0 });
            Assert.AreEqual(pose.Offset.x, level.Offset.x);
            Assert.AreEqual(pose.Rotation, level.Rotation);
            Assert.Zero(level.Offset.y);
            Assert.AreEqual(pose, new GlideSway(f, tuning));
            Assert.AreEqual(58f, f.X);
            f.Time = 3;
            Assert.Less(new GlideSway(f, tuning).Offset.x, -.04f);
            void Neutral(RunFrame frame)
            {
                var p = new GlideSway(frame, tuning);
                Assert.AreEqual(Vector3.zero, p.Offset);
                Assert.Less(Quaternion.Angle(p.Rotation, Quaternion.identity), .001f);
            }
            f.Phase = RunPhase.Held;
            Neutral(f);
            f = Midair();
            f.LockRemaining = .2f;
            Neutral(f);
            f = Midair();
            f.Omega = 4;
            Neutral(f);
            f = Midair();
            f.Y = .55f;
            Neutral(f);
            tuning.SwayAmount = 0;
            Neutral(Midair());
        }

        [Test]
        public void HighSilhouetteIsIndependentOfZoomSpeedAndReturnsToAuthoredContactSize()
        {
            var f = Midair(2000);
            var tuning = new ChaseTuning();
            f.Y = 12;
            // 速度和高度都在下落时，默认外观也必须保持同一比例。
            for (int i=0;i<=120;i++)
            {
                f.Y = 12f - i*.1f;
                f.Vx = 128f - i;
                Assert.AreEqual(1f, new GlideSway(f, tuning).AirSize);
            }
            tuning.AirSize = 1.5f;
            f.Y = 12;
            Assert.AreEqual(1.5f, new GlideSway(f, tuning).AirSize, .0001f);
            f.Vx = 30;
            f.Vy = -12;
            Assert.AreEqual(tuning.AirSize, new GlideSway(f, tuning).AirSize);
            f.Phase = RunPhase.Held;
            Assert.AreEqual(1f, new GlideSway(f, tuning).AirSize);
            f.Phase = RunPhase.Flight;
            f.Y = 4.5f;
            Assert.AreEqual(1f, new GlideSway(f, tuning).AirSize);
            f.Y = 10;
            tuning.AirSize = 1;
            Assert.AreEqual(1f, new GlideSway(f, tuning).AirSize);
        }

        [Test]
        public void ExtraRecordedWindHasItsOwnGainAndDoesNotReappearAfterContact()
        {
            var clip = new WindClipLibrary().GetAction(EventKind.SnowBurst);
            Assert.AreEqual(1, clip.channels);
            Assert.That(clip.length, Is.EqualTo(.6f).Within(.02f));
            var f = Midair(300);
            var curve = AnimationCurve.Linear(0, 0, 132, 1);
            Assert.True(SnowChase.Commit(ref f, new ChaseGoal(299, new ChaseTuning())));
            float Read(float level)
            {
                var mix = new WindSignalMap();
                mix.Sample(f, false, curve, .12f, 1, null, level);
                mix.GetTarget(WindLayer.Rise, 1, out float gain, out _);
                return gain;
            }
            Assert.Zero(Read(0));
            Assert.AreEqual(.76f, Read(1), .0001f);
            Assert.AreEqual(Read(1) / 2, Read(.5f), .0001f);
            SnowChase.Interrupt(ref f, f.Time);
            f.Time += .18f;
            Assert.Zero(Read(1));
        }

        [Test]
        public void TrialCanBeRepeatedButNeverTurnsIntoANormalRecord()
        {
            const string arg = "-qiefei-trial-stop";
            foreach (string x in new[] { "", "0", "NaN", "Infinity", "-7", "1000001", "1,000" })
                Assert.Zero(LastStopStore.ReadMetres(new[] { arg, x }, arg));
            Assert.Zero(LastStopStore.ReadMetres(new[] { arg }, arg));
            Assert.Zero(LastStopStore.ReadMetres(new[] { "-qiefei-previous-stop", "320" }, arg));
            var t = new LastStopStore(false, LastStopStore.ReadMetres(new[] { arg, "320.5" }, arg));
            t.Begin(-.02f, 0);
            Assert.AreEqual(320.5f, t.Target);
            t.Observe(new RunFrame { Phase = RunPhase.Slide }, new RunFrame { Phase = RunPhase.Finished, X = 417 }, true);
            Assert.Zero(t.SettledMetres);
            t.Begin(-.02f, 0);
            Assert.AreEqual(320.5f, t.Target);
        }

        // 旧版单时长表可以无损读入其余字段。不要把新表的缺失行误当成一个旧分组。
        [Test]
        public void OldDurationMigratesOnlyAsAWholeAndProtectsCustomValues()
        {
            var draft = new RoundTuning();
            draft.Course.GapMin = 50;
            draft.Course.GapMax = 198;
            string now = TuningSheet.Format(draft);
            string old = string.Join("\n",now.Split('\n').Where(x => !x.StartsWith("1,Chase,Default,Map")))
                .Replace("1,Chase,Default,NodeSpacing,500\n","")
                .Replace("AirSize,1\n","AirSize,1.65\n")
                .Replace("SwayAmount,0.4\n","SwayAmount,1\n")
                .Replace("1,Chase,Default,SwayHeight,1\n","")
                .Replace("BoostMaxSeconds,5\n1,Chase,Default,BoostMinSeconds,3","BoostSeconds,0.85");
            Assert.AreEqual(now, TuningSheet.Format(TuningSheet.Parse(old)));
            var quoted = old.TrimEnd().Split('\n').Select(r => "\"" + r.Replace(",", "\",\"") + "\"").ToArray();
            Assert.AreEqual(now, TuningSheet.Format(TuningSheet.Parse(string.Join("\n", SnowWorkbench.Extend(quoted)))));
            var c = TuningSheet.Parse(old.Replace("0.85\n","1.6\n").Replace("SwayAmount,1\n","SwayAmount,0.25\n")
                .Replace("AirSize,1.65\n","AirSize,1.15\n")).Chase;
            Assert.AreEqual(1.6f, c.BoostMinSeconds);
            Assert.AreEqual(c.BoostMinSeconds, c.BoostMaxSeconds);
            Assert.AreEqual(.25f, c.SwayAmount);
            Assert.AreEqual(1.15f, c.AirSize);
            Assert.Throws<FormatException>(() => TuningSheet.Parse(old+"1,Chase,Default,SwayHeight,1\n"));
            Assert.Throws<FormatException>(() => TuningSheet.Parse(old+"1,Chase,Default,BoostSeconds,0.85\n"));
            Assert.Throws<FormatException>(() => TuningSheet.Parse(old.Replace("BoostSeconds,0.85", "BoostSeconds,NaN")));
        }

        [Test]
        public void ChaseSheetOnlyExtendsAWholeMissingGroupAndRejectsInconsistentNumbers()
        {
            var draft = new RoundTuning();
            draft.Course.GapMin = 58;
            draft.Course.GapMax = 199;
            string csv = TuningSheet.Format(draft);
            string[] rows = csv.TrimEnd().Split('\n');
            string[] prior = rows.Where(r => !r.StartsWith("1,Chase,")).ToArray();
            Assert.AreEqual(18, rows.Length - prior.Length);
            CollectionAssert.AreEqual(rows, SnowWorkbench.Extend(prior));
            Assert.AreEqual(csv, TuningSheet.Format(TuningSheet.Parse(string.Join("\n", prior))));
            string[] lostOne = rows.Where(r => !r.Contains(",DigitBounce,")).ToArray();
            Assert.Throws<FormatException>(() => TuningSheet.Parse(string.Join("\n", SnowWorkbench.Extend(lostOne))));
            void Reject(Action<ChaseTuning> edit)
            {
                var bad = new RoundTuning();
                edit(bad.Chase);
                Assert.Throws<FormatException>(() => TuningSheet.Parse(TuningSheet.Format(bad)));
            }
            Reject(c => c.BoostSpeed = 6);
            Reject(c => c.LiftSpeed = 0);
            Reject(c => c.CountdownPercent = 100);
            Reject(c => c.BoostEnabled = .5f);
            Reject(c => c.BoostMinSeconds = 0);
            Reject(c => c.BoostMinSeconds = 6);
            Reject(c => c.BoostMaxSeconds = 2);
            Reject(c => c.BoostMaxSeconds = 11);
            Reject(c => c.SwayHeight = 2.1f);
            Reject(c => c.NodeSpacing = 0);
            Reject(c => c.NodeSpacing = 100001);
            draft.Chase.NodeSpacing = 2500;
            Assert.AreEqual(2500, TuningSheet.Parse(TuningSheet.Format(draft)).Chase.NodeSpacing);
            Reject(c => c.MapRestDivisor = 0);
            Reject(c => c.MapExpandPercent = 100);
            Reject(c => c.MapReturnSeconds = 0);
            Reject(c => c.SoftFlash = 2);
            Reject(c => c.SwayAmount = -1);
            Reject(c => c.AirSize = 3);
            Reject(c => c.SwayRate = 0);
            Reject(c => c.RushGain = 1.01f);
            draft.Chase.CountdownPercent = 97;
            draft.Chase.BoostSpeed = 150;
            draft.Chase.SoftFlash = 1;
            Assert.AreEqual(TuningSheet.Hash(draft), TuningSheet.Hash(TuningSheet.Parse(TuningSheet.Format(draft))));
        }
    }
}
