using System;
using System.Linq;
using NUnit.Framework;

namespace Qiefei.Tests
{
    public class TuningCourseTests
    {
        [Test]
        public void WeightsAndIntervalsSurviveOutOfOrderQueries()
        {
            var tuning = new RoundTuning();
            var course = new ArcticCourse(-51, tuning);
            var other = new ArcticCourse(-51, tuning);
            other.ActorAt(9999, 18);
            var counts = new int[4];
            float last = 0;
            bool repeated = false;
            for (int i=0; i<10000; i++)
            {
                var a=course.SpawnAt(i);
                // Guard actual spacing against the table, without relying on generator helpers.
                float low = i == 0 ? tuning.Course.FirstMin : tuning.Course.GapMin;
                float high = i == 0 ? tuning.Course.FirstMax : tuning.Course.GapMax;
                Assert.That(a.X-last, Is.InRange(low-.13f, high+.13f));
                last=a.X;
                Assert.AreEqual(a,other.SpawnAt(i));
                counts[(int)a.Kind-1]++;
                if(i>0 && a.Kind==course.SpawnAt(i-1).Kind) repeated=true;
            }
            Assert.IsTrue(repeated);
            for (int i=0; i<4; i++)
            {
                double p=tuning.Animals[i].Weight/100.0;
                Assert.That(Math.Abs(counts[i]/10000.0-p), Is.LessThan(4*Math.Sqrt(p*(1-p)/10000)));
            }
        }

        // A translation of the first anchor must not reweight or compress the second draw.
        [TestCase(52f)]
        [TestCase(8000f)]
        [TestCase(9500f)]
        [TestCase(11000f)]
        [TestCase(50000f)]
        public void EveryDistanceSamplesTheSameFullDraftInterval(float first)
        {
            var reference = new RoundTuning();
            reference.Course.FirstMin = reference.Course.FirstMax = 52;
            reference.Course.GapMin = 40;
            reference.Course.GapMax = 240;
            var shifted = new RoundTuning();
            shifted.Course.FirstMin = shifted.Course.FirstMax = first;
            shifted.Course.GapMin = 40;
            shifted.Course.GapMax = 240;
            var bins = new int[4];
            for (int seed = 0; seed < 2048; seed++)
            {
                var course = new ArcticCourse(seed, shifted);
                Assert.AreEqual(first, course.SpawnAt(0).X);
                float gap = course.SpawnAt(1).X - first;
                Assert.That(gap, Is.InRange(40f, 240f));
                Assert.That(gap, Is.EqualTo(new ArcticCourse(seed, reference).SpawnAt(1).X - 52).Within(.005));
                bins[Math.Min(3, (int)((gap - 40) / 50))]++;
            }
            foreach (int count in bins) Assert.That(count, Is.InRange(410, 614));
        }

        [Test]
        public void FixedSpacingKeepsTheSeededSpeciesSequenceAcrossTheOldTransition()
        {
            var fixedGaps = new RoundTuning();
            fixedGaps.Course.FirstMin = fixedGaps.Course.FirstMax = 60;
            fixedGaps.Course.GapMin = fixedGaps.Course.GapMax = 80;
            var fixedCourse = new ArcticCourse(13, fixedGaps);
            var randomCourse = new ArcticCourse(13);
            for (int i = 0; i < 500; i++)
            {
                Assert.AreEqual(60 + 80 * i, fixedCourse.SpawnAt(i).X);
                Assert.AreEqual(randomCourse.SpawnAt(i).Kind, fixedCourse.SpawnAt(i).Kind);
            }
        }

        [Test]
        public void WorkbenchPreviewsTheEditedWeightsAndGapsBeforePublish()
        {
            var draft = new RoundTuning();
            draft.Course.FirstMin = draft.Course.FirstMax = 60;
            draft.Course.GapMin = draft.Course.GapMax = 80;
            foreach (var animal in draft.Animals) animal.Weight = 0;
            draft.Animal(AnimalKind.Giraffe).Weight = 1;
            var parsed = TuningSheet.Parse(TuningSheet.Format(draft));
            var preview = TuningWorkbench.DescribeCourse(parsed, 13);
            Assert.That(preview, Does.Contain("长颈鹿   60 m   ·   距起点 60 m"));
            Assert.That(preview, Does.Contain("长颈鹿   460 m   ·   间距 80 m"));
            Assert.AreEqual(6, preview.Split('\n').Count(line => line.Contains("长颈鹿")));
        }

        [TestCase("FirstMin,52", "FirstMin,72")]
        [TestCase("GapMin,33", "GapMin,9")]
        [TestCase("Elephant,LaunchSpeed,137", "Elephant,LaunchSpeed,181")]
        public void InvalidSpawnDistancesAndReleaseAreRejected(string original, string replacement)
        {
            string csv = TuningSheet.Format(new RoundTuning());
            Assert.That(csv, Does.Contain(original));
            Assert.Throws<FormatException>(() => TuningSheet.Parse(csv.Replace(original, replacement)));
        }

        [Test]
        public void ParkedActorIsQueryableByItsRealLocationThenResets()
        {
            var t=new RoundTuning();
            foreach(var a in t.Animals) a.Weight=0;
            t.Animal(AnimalKind.Penguin).Weight=1;
            t.Course.GapMin=t.Course.GapMax=14;
            var c=new ArcticCourse(15,t);
            var original=c.ActorAt(0,0);
            Assert.AreEqual(AnimalKind.Penguin,c.ActorAt(231,2).Kind);
            c.ParkPenguin(0,95);
            Assert.AreEqual(95,c.ActorAt(0,3).X);
            Assert.That(c.FirstNear(94),Is.EqualTo(0));
            Assert.That(c.EndNear(96),Is.GreaterThan(0));
            c.ResetActors();
            Assert.AreEqual(original,c.ActorAt(0,0));
        }

        [Test]
        public void StaleOrInvalidDraftCannotReplacePublishedSettings()
        {
            string source = System.IO.File.ReadAllText(TuningWorkbench.Sheet);
            string revision = TuningCatalog.Load().Revision;
            Assert.Throws<System.IO.IOException>(() => TuningWorkbench.Publish(source, source + "#stale"));
            Assert.Throws<FormatException>(() => TuningWorkbench.Publish(source + "\n1,Audio,Air,Gain,NaN", source));
            Assert.AreEqual(source, System.IO.File.ReadAllText(TuningWorkbench.Sheet));
            Assert.AreEqual(revision, TuningCatalog.Load().Revision);
        }

        [Test]
        public void ChangedAnimalReachesRuntimeAndBadRowsRejectWholeCandidate()
        {
            var src=TuningSheet.Format(new RoundTuning());
            var edited=src.Replace("Elephant,LaunchDegrees,37","Elephant,LaunchDegrees,35");
            var parsed=TuningSheet.Parse(edited);
            Assert.AreEqual(35,new ArcticCourse(5,parsed).Profile(AnimalKind.Elephant).LaunchDegrees);
            Assert.AreNotEqual(TuningSheet.Hash(new RoundTuning()),TuningSheet.Hash(parsed));
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(edited.Replace("Default,GapMin,33","Default,GapMin,260")));
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(edited.Replace("Default,Gravity,9.81","Default,Gravity,NaN")));
            var rows=edited.Split('\n');
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(edited+rows[1]+"\n"));
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(string.Join("\n",rows.Where(s=>!s.Contains(",GapMax,")))));
            foreach(var a in parsed.Animals)a.Weight=0;
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(TuningSheet.Format(parsed)));
        }
    }
}
