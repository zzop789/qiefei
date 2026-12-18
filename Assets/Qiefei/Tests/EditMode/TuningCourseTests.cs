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
                // Ten thousand spawns now span over 2,000 km. Allow one single-precision step there.
                tuning.Course.GapAt(last, out float low, out float high);
                if (i == 0) { low = tuning.Course.FirstMin; high = tuning.Course.FirstMax; }
                Assert.That(a.X-last, Is.InRange(low-.26f, high+.26f));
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

        // Check each landmark separately from the production RNG. The ramp changes placement only.
        [TestCase(0f, 33f, 55f)]
        [TestCase(8000f, 33f, 55f)]
        [TestCase(9500f, 132f, 154f)]
        [TestCase(11000f, 231f, 253f)]
        [TestCase(50000f, 231f, 253f)]
        public void CourseEnvelopeClampsAtBothEndsAndCanBeDisabled(float x, float a, float b)
        {
            var c = new CourseSettings();
            c.GapAt(x, out float low, out float high);
            Assert.That(low, Is.EqualTo(a).Within(.001));
            Assert.That(high, Is.EqualTo(b).Within(.001));
            c.GapBias = 0f;
            c.GapAt(x, out low, out high);
            Assert.AreEqual(c.GapMin, low);
            Assert.AreEqual(c.GapMax, high);
        }

        [TestCase("GapBias,0.9", "GapBias,1")]
        [TestCase("GapEndKm,11", "GapEndKm,8")]
        [TestCase("Elephant,LaunchSpeed,137", "Elephant,LaunchSpeed,181")]
        public void UnplayableDistanceRampAndReleaseAreRejected(string original, string replacement)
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
