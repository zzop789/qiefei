using NUnit.Framework;

namespace Qiefei.Tests
{
    public sealed class RelayForecastTests
    {
        static RoundTuning Only(AnimalKind kind, float first, float gap)
        {
            var tuning = new RoundTuning();
            foreach (var a in tuning.Animals) a.Weight = 0f;
            tuning.Animal(kind).Weight = 1f;
            tuning.Course.FirstMin = tuning.Course.FirstMax = first;
            tuning.Course.GapMin = tuning.Course.GapMax = gap;
            return tuning;
        }

        [Test]
        public void IncludesOnlyUpcomingAnchorsAndResetsOnRetryOrDisable()
        {
            var strip = new RelayForecast();
            var course = new ArcticCourse(13, Only(AnimalKind.Elephant, 50, 50));
            var frame = new RunFrame { Phase = RunPhase.Held, X = 50, HolderIndex = 1 };
            strip.Sample(course, frame, true);
            Assert.IsTrue(strip.Visible);
            Assert.AreEqual(50f, strip.Origin);
            Assert.AreEqual(2, strip.Count);
            Assert.AreEqual(150f, strip[0].X);
            Assert.AreEqual(200f, strip[1].X);
            strip.Sample(course, frame, false);
            Assert.IsFalse(strip.Visible);
            Assert.Zero(strip.Count);
            frame.Phase = RunPhase.Ready;
            strip.Sample(course, frame, true);
            Assert.IsFalse(strip.Visible);
            Assert.Zero(strip.Count);
        }

        [Test]
        public void RecoversParkedCarriersAndSortsTheNearestTenByActualPosition()
        {
            var strip = new RelayForecast();
            var course = new ArcticCourse(13, Only(AnimalKind.Penguin, 50, 10));
            course.ParkPenguin(0, 96f);
            course.ParkPenguin(21, 87f);
            var frame = new RunFrame { Phase = RunPhase.Slide, X = 75, HolderIndex = -1 };
            strip.Sample(course, frame, true);
            Assert.AreEqual(10, strip.Count);
            Assert.AreEqual(80, strip[0].X);
            Assert.AreEqual(21, strip[1].Index);
            Assert.AreEqual(0, strip[3].Index);
            for (int i = 1; i < strip.Count; i++) Assert.Greater(strip[i].X, strip[i-1].X);
            Assert.AreEqual(150, strip[9].X);
            Assert.AreEqual(50, course.SpawnAt(0).X);
            course.ResetActors();
            strip.Sample(course, frame, true);
            Assert.AreEqual(170, strip[9].X);
        }

        [Test]
        public void RunnerFollowsTheDisplayedTimeAndPreviewCannotChangeFutureRolls()
        {
            var course = new ArcticCourse(42, Only(AnimalKind.Runner, 54, 42));
            var strip = new RelayForecast();
            var frame = new RunFrame { Phase = RunPhase.Flight, X = 20, HolderIndex = -1 };
            strip.Sample(course, frame, true);
            float x = strip[0].X;
            frame.Time = 1.2f;
            strip.Sample(course, frame, true);
            Assert.AreNotEqual(x, strip[0].X);
            Assert.AreEqual(course.ActorAt(0, frame.Time), strip[0]);
            var a = new ArcticCourse(51);
            var b = new ArcticCourse(51);
            for (int i = 0; i < 300; i++)
            {
                frame.X = i * 105;
                strip.Sample(a, frame, true);
                Assert.AreEqual(b.SpawnAt(i), a.SpawnAt(i));
            }
        }
    }
}
