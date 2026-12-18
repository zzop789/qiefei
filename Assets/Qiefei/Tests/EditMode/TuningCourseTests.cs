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
                // At 250 km the float spacing is 1/64 metre. Test the authored bounds with rounding room.
                Assert.That(a.X-last, Is.InRange(i==0 ? 15.98f : 18.98f, i==0 ? 21.02f : 31.02f));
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
            var edited=src.Replace("Elephant,LaunchDegrees,44","Elephant,LaunchDegrees,35");
            var parsed=TuningSheet.Parse(edited);
            Assert.AreEqual(35,new ArcticCourse(5,parsed).Profile(AnimalKind.Elephant).LaunchDegrees);
            Assert.AreNotEqual(TuningSheet.Hash(new RoundTuning()),TuningSheet.Hash(parsed));
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(edited.Replace("Default,GapMin,19","Default,GapMin,60")));
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(edited.Replace("Default,Gravity,9.81","Default,Gravity,NaN")));
            var rows=edited.Split('\n');
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(edited+rows[1]+"\n"));
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(string.Join("\n",rows.Where(s=>!s.Contains(",GapMax,")))));
            foreach(var a in parsed.Animals)a.Weight=0;
            Assert.Throws<FormatException>(()=>TuningSheet.Parse(TuningSheet.Format(parsed)));
        }
    }
}

