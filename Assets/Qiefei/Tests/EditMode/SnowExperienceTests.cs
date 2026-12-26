using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    // Flow: workbench, session records and mix controls are exercised without touching live saves.
    public class SnowExperienceTests
    {
        [Test]
        public void CompleteLegacySheetExtendsWithoutTouchingExistingRowsAndPartialGroupsFail()
        {
            var draft = new RoundTuning();
            draft.Course.GapMax = 155;
            draft.Animals[0].Weight = 3;
            string csv = TuningSheet.Format(draft);
            // 两次迭代之前的原表既没有雪痕也没有追逐组。
            var old = csv.TrimEnd().Split('\n').Where(s => !s.StartsWith("1,Snow,") && !s.StartsWith("1,Chase,")).ToArray();
            var upgraded = SnowWorkbench.Extend(old);
            CollectionAssert.AreEqual(old, upgraded.Take(old.Length));
            Assert.AreEqual(csv, string.Join("\n", upgraded) + "\n");
            Assert.AreEqual(csv, TuningSheet.Format(TuningSheet.Parse(string.Join("\n", old))));
            Assert.AreSame(upgraded, SnowWorkbench.Extend(upgraded));
            var partial = upgraded.Take(upgraded.Length - 1).ToArray();
            Assert.AreSame(partial, SnowWorkbench.Extend(partial));
            Assert.Throws<FormatException>(() => TuningSheet.Parse(string.Join("\n", partial)));
            Assert.AreEqual(10, TuningSheet.Cells(draft).Count(c => c.Key.StartsWith("Snow,")));
        }

        [Test]
        public void QuotedSnowRowsBindToThePanelWithoutOverwritingTheSpreadsheet()
        {
            string lines = TuningSheet.Format(new RoundTuning());
            string[] original = lines.TrimEnd().Split('\n');
            string[] excel = original.Select(row => "\"" + row.Replace(",", "\", \"") + "\"").ToArray();
            var editable = SnowWorkbench.Extend(excel);
            Assert.AreNotSame(excel, editable);
            Assert.AreEqual(original.Length, editable.Length);
            for (int i = 0; i < original.Length; i++)
            {
                Assert.IsTrue(excel[i].StartsWith("\""));
                // 同一个工作台面板只对自己负责的两组处理 Excel 引号。
                Assert.AreEqual(original[i].StartsWith("1,Snow,") || original[i].StartsWith("1,Chase,") ? original[i] : excel[i], editable[i]);
            }
            Assert.AreEqual(lines, TuningSheet.Format(TuningSheet.Parse(string.Join("\n", editable))));
        }

        [TestCase("TrackEnabled", "0.3")]
        [TestCase("SkimEnabled", "2")]
        [TestCase("TrackLength", "0")]
        [TestCase("MarkerOpacity", "1.1")]
        [TestCase("SkimGain", "1.01")]
        [TestCase("SkimResponseSeconds", "0")]
        [TestCase("SkimFullHeight", "8")]
        [TestCase("SkimStartHeight", "0")]
        [TestCase("PassSeconds", "7")]
        [TestCase("ApproachMetres", "0")]
        public void BadRowsNeverReachPublication(string name, string value)
        {
            string[] lines = TuningSheet.Format(new RoundTuning()).Split('\n');
            string start = "1,Snow,Default," + name + ",";
            int i = Array.FindIndex(lines, s => s.StartsWith(start, StringComparison.Ordinal));
            Assert.Greater(i, 0);
            lines[i] = start + value;
            var ex = Assert.Throws<FormatException>(() => TuningSheet.Parse(string.Join("\n", lines)));
            StringAssert.Contains(name, ex.Message);
            StringAssert.Contains((i + 1).ToString(), ex.Message);
        }

        // An actual stop and the best score can differ. The landmark is fixed for the whole next attempt.
        [Test]
        public void OnlyARealStopReplacesTheTargetOnTheFollowingRound()
        {
            var stops = new LastStopStore(false);
            var slide = new RunFrame { Phase = RunPhase.Slide };
            var end = new RunFrame { Phase = RunPhase.Finished, X = 122, Distance = 155 };
            stops.Begin(2, 0);
            Assert.Zero(stops.Target);
            stops.Observe(slide, end, true);
            Assert.Zero(stops.Target);
            stops.Begin(-1, 0);
            Assert.AreEqual(120, stops.Target);
            end.X = 444;
            stops.Observe(slide, new RunFrame { Phase = RunPhase.Miss }, true);
            stops.Begin(0, 0);
            Assert.AreEqual(120, stops.Target);
            stops.Observe(slide, slide, true); // cancelled before settling
            stops.Begin(0, 0);
            Assert.AreEqual(120, stops.Target);
            stops.ExcludeAttempt();
            stops.Observe(slide, end, true);
            stops.Begin(0, 0);
            stops.Observe(slide, end, false);
            stops.Begin(0, 320);
            Assert.AreEqual(320, stops.Target);
            stops.Observe(slide, end, true);
            stops.Begin(0, 0);
            Assert.AreEqual(120, stops.Target);
            stops.Observe(slide, end, true);
            stops.Begin(0, 0);
            Assert.AreEqual(444, stops.Target);
        }

        [Test]
        public void ARealRunAfterUnlockingReadyEstablishesTheFollowingGoal()
        {
            var tuning = new RoundTuning();
            var flow = new RunFlow(new ArcticCourse(51, tuning), tuning.Flight);
            var stops = new LastStopStore(false);
            void Begin() => stops.Begin(tuning.Flight.PivotUp, 0);
            void Advance(bool regular)
            {
                flow.Step(.02f, 0, out _);
                stops.Observe(flow.Previous, flow.Frame, regular);
            }
            Begin();
            flow.StartingRound += Begin;
            Advance(false); // locked while ready, then unlocked before the charge
            flow.Press();
            for (int i = 0; i < 52; i++) Advance(true);
            flow.Release();
            for (int i = 0; i < 30000 && flow.Frame.Phase != RunPhase.Finished; i++) Advance(true);
            Assert.AreEqual(RunPhase.Finished, flow.Frame.Phase);
            float stop = flow.Frame.X - tuning.Flight.PivotUp;
            Assert.Positive(stop);
            Assert.Zero(stops.Target);
            Assert.AreEqual(stop, stops.SettledMetres);
            flow.Restart();
            Assert.AreEqual(stop, stops.Target);
            Assert.Zero(stops.SettledMetres);
            stops.Begin(tuning.Flight.PivotUp, 200);
            Advance(true);
            stops.Observe(new RunFrame { Phase = RunPhase.Slide },
                new RunFrame { Phase = RunPhase.Finished, X = 1f }, true);
            flow.Restart();
            Assert.AreEqual(stop, stops.Target);
        }

        [Test]
        public void AltitudeCanBeHeardIndependentlyOfAirspeedAndGroundFriction()
        {
            var snow = new SnowTuning { SkimFullHeight = 1f, SkimStartHeight = 9f };
            var mix = new WindSignalMap();
            var curve = AnimationCurve.Linear(0, 0, 28, 1);
            float time = 0;
            float Read(WindLayer layer, float height, RunPhase phase = RunPhase.Flight, float vx = 100, float vy = 0)
            {
                mix.Sample(new RunFrame { Phase = phase, Time = time += .02f, Vx = vx, Vy = vy, Y = height },
                    false, curve, .12f, 28f / 100, snow);
                mix.GetTarget(layer, snow.SkimGain, out float gain, out _);
                return gain;
            }
            float Skim(float height) => Read(WindLayer.Skim, height);
            Assert.Zero(Skim(12));
            Assert.Zero(Skim(9));
            Assert.That(Skim(5), Is.EqualTo(.5f * snow.SkimGain).Within(.00001f));
            Assert.That(Skim(1), Is.EqualTo(snow.SkimGain).Within(.00001f));
            Assert.Less(Read(WindLayer.Skim, 1, vy: 20), Read(WindLayer.Skim, 1, vy: -20));
            Assert.Zero(Read(WindLayer.Skim, 1, vx: 0, vy: -60));
            Assert.AreEqual(Read(WindLayer.Air, 1), Read(WindLayer.Air, 12));
            Assert.AreEqual(Read(WindLayer.Steady, 1), Read(WindLayer.Steady, 12));
            Assert.Zero(Read(WindLayer.Ground, 1));
            Assert.Positive(Read(WindLayer.Ground, 1, RunPhase.Slide));
            foreach (RunPhase phase in Enum.GetValues(typeof(RunPhase)))
                if (phase != RunPhase.Flight) Assert.Zero(Read(WindLayer.Skim, 1, phase));
            snow.SkimEnabled = 0;
            Assert.Zero(Skim(.6f));
            Assert.Positive(Read(WindLayer.Air, .6f));
            Assert.Positive(Read(WindLayer.Ground, .6f, RunPhase.Stacked));
        }

        // Inspector values from old scenes must still refer to Actions and Comic, not the seventh loop.
        [Test]
        public void ImportedSnowAudioAndSavedSoloIndicesStayIndependent()
        {
            Assert.AreEqual(6, (int)WindLayer.Actions);
            Assert.AreEqual(7, (int)WindLayer.Comic);
            var clips = new WindClipLibrary();
            foreach (var cue in new[] { WindLayer.Actions, WindLayer.Comic, WindLayer.All })
                Assert.Throws<ArgumentOutOfRangeException>(() => clips.GetLoop(cue));
            Assert.Throws<ArgumentOutOfRangeException>(() => WindClipLibrary.Layer(WindClipLibrary.LoopCount));
            for (int i = 0; i < WindClipLibrary.LoopCount; i++)
            {
                WindLayer layer = WindClipLibrary.Layer(i);
                Assert.AreEqual(i, WindClipLibrary.Slot(layer));
                Assert.IsNotNull(clips.GetLoop(layer));
            }
            var skim = clips.GetLoop(WindLayer.Skim);
            Assert.AreNotSame(skim, clips.GetLoop(WindLayer.Ground));
            Assert.AreEqual(1, skim.channels);
            Assert.That(skim.length, Is.EqualTo(5.7f).Within(.01f));
        }

        [Test]
        public void PresentationSettingsCannotChangeTheRunOrItsScore()
        {
            var a = new RoundTuning();
            var b = TuningSheet.Parse(TuningSheet.Format(a));
            b.Snow.TrackEnabled = b.Snow.SkimEnabled = 0;
            b.Snow.ApproachMetres = 980;
            b.Snow.PassSeconds = 0;
            Assert.AreNotEqual(TuningSheet.Hash(a), TuningSheet.Hash(b));
            var first = new PenguinRun(new ArcticCourse(13, a), a.Flight);
            var other = new PenguinRun(new ArcticCourse(13, b), b.Flight);
            int tick;
            for (tick = 0; tick < 30000 && first.Frame.Phase != RunPhase.Finished; tick++)
            {
                var input = new RunInput { Pressed = tick == 0, Released = tick == 52 };
                first.Step(.02f, input);
                other.Step(.02f, input);
                Assert.AreEqual(first.Frame, other.Frame, "motion at step " + tick);
            }
            Assert.AreEqual(RunPhase.Finished, other.Frame.Phase);
            Assert.Positive(first.Frame.Distance);
        }
    }
}
