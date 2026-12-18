using System.Collections.Generic;
using NUnit.Framework;

namespace Qiefei.Tests
{
    // Test the authored course through the same Rules and World boundary used by the playable scene.
    public sealed class ArcticCourseRunTests
    {
        sealed class Replay
        {
            public readonly List<string> Facts = new List<string>();
            public readonly HashSet<AnimalKind> Caught = new HashSet<AnimalKind>();
            public readonly HashSet<AnimalKind> Released = new HashSet<AnimalKind>();
            public int Finishes;
            public float Distance;
        }

        // A render tick lasts 1/600 s. Integer accumulation avoids inventing FPS-dependent rounding drift.
        // Input is deliberately the same recorded fixed-step stream at all three display rates.
        static Replay Play(PenguinRun run, int fps)
        {
            var result = new Replay();
            int remainder = 0, step = 0;
            for (int frame = 0; frame < fps * 480 && run.Frame.Phase != RunPhase.Finished; frame++)
            {
                remainder += 600 / fps;
                while (remainder >= 12 && run.Frame.Phase != RunPhase.Finished)
                {
                    remainder -= 12;
                    // The 0.98 s launch on seed 51 exercises the full long course including its widening gaps.
                    run.Step(0.02f, new RunInput { Pressed = step == 0, Released = step == 49 });
                    foreach (var fact in run.Events)
                    {
                        result.Facts.Add(step + "/" + fact.Kind + "/" + fact.Animal);
                        if (fact.Kind == EventKind.Catch) result.Caught.Add(fact.Animal);
                        if (fact.Kind == EventKind.Release) result.Released.Add(fact.Animal);
                        if (fact.Kind == EventKind.Finish) result.Finishes++;
                    }
                    Assert.That(run.Frame.Distance, Is.GreaterThanOrEqualTo(result.Distance));
                    result.Distance = run.Frame.Distance;
                    step++;
                }
            }
            Assert.That(run.Frame.Phase, Is.EqualTo(RunPhase.Finished), "The demonstration run must terminate.");
            return result;
        }

        [Test]
        public void ProductionCourseReachesAllFourRelaysThenCanBePlayedAgain()
        {
            var run = new PenguinRun(new ArcticCourse(51), new FlightSettings());
            Replay first = Play(run, 60);
            var all = new[] { AnimalKind.Giraffe, AnimalKind.Elephant, AnimalKind.Runner, AnimalKind.Penguin };
            CollectionAssert.AreEquivalent(all, first.Caught);
            CollectionAssert.AreEquivalent(all, first.Released);
            Assert.That(first.Finishes, Is.EqualTo(1));
            Assert.That(first.Distance, Is.GreaterThan(8000f));
            run.Reset();
            Assert.That(run.Frame.Distance, Is.Zero);
            Assert.That(run.Frame.HolderIndex, Is.EqualTo(-1));
            Assert.That(run.Events.Count, Is.Zero);
            Replay next = Play(run, 60);
            CollectionAssert.AreEqual(first.Facts, next.Facts);
            Assert.That(next.Distance, Is.EqualTo(first.Distance));
        }

        [Test]
        public void RecordedPhysicsInputPreservesEventsAndScoreUnderDifferentRenderGrouping()
        {
            Replay baseline = Play(new PenguinRun(new ArcticCourse(), new FlightSettings()), 60);
            foreach (int fps in new[] { 30, 120 })
            {
                Replay alternate = Play(new PenguinRun(new ArcticCourse(), new FlightSettings()), fps);
                CollectionAssert.AreEqual(baseline.Facts, alternate.Facts, "Fact ordering at " + fps + " FPS");
                Assert.That(alternate.Distance, Is.EqualTo(baseline.Distance));
            }
        }
    }
}
