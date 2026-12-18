using System;
using System.Linq;
using NUnit.Framework;

namespace Qiefei.Tests
{
    // The longer held-out sweep is exported separately. This smaller run guards everyday balance edits.
    public sealed class LongCourseTests
    {
        [Test]
        public void AlternatingSteeringSustainsKilometresAndTwoToThreeMinuteMedian()
        {
            var batch = new RangeStudy(TuningCatalog.Load().OpenRound(), .02f, 20001, 80);
            while (!batch.Complete) batch.Next();
            Assert.IsTrue(batch.Valid);
            Assert.Zero(batch.Misses);
            TestContext.WriteLine($"80 automated attempts: median {batch.MedianDistance:F1} m, {batch.MedianSeconds:F2} s");
            Assert.That(batch.MedianDistance, Is.InRange(8000f, 15000f));
            Assert.That(batch.MedianSeconds, Is.InRange(120f, 180f));
            Assert.That(batch.InBand, Is.GreaterThan(20));
        }

        [Test]
        public void WideningTheReleaseSweepPreservesMissesAndExportsEveryAttemptOnce()
        {
            var source = new RoundTuning();
            var study = new RangeStudy(source, .02f, 10001, 18, RangeStudy.Steering.Alternate, true);
            Assert.Throws<InvalidOperationException>(() => study.Csv());
            study.Next();
            source.Flight.MaximumLaunchSpeed = 45;
            while (!study.Complete) study.Next();
            study.Next();
            Assert.IsTrue(study.Valid);
            Assert.That(study.Misses, Is.GreaterThan(0));
            var rows = Enumerable.Range(0,18).Select(i => study[i]).ToArray();
            Assert.IsTrue(rows.Any(r => r.Phase == RunPhase.Finished));
            Assert.IsTrue(rows.Where(r => r.Phase == RunPhase.Miss).All(r => r.Metres == 0f));
            CollectionAssert.AreEquivalent(Enumerable.Range(43, 18), rows.Select(r => r.Release).ToArray());
            Assert.AreEqual(19, study.Csv().Trim().Split('\n').Length);
            Assert.AreEqual(TuningSheet.Hash(new RoundTuning()), study.Revision);
            var expected = rows.Select(r => r.Metres).OrderBy(v => v).ToArray();
            Assert.AreEqual((expected[8] + expected[9]) / 2, study.MedianDistance, .01f);
        }

        [TestCase(1, 0)]
        [TestCase(2, 4)]
        [TestCase(3, 5)]
        public void AlternateInputsAreReproducibleAndSeparateFromTheGame(int id, int expected)
        {
            var mode = (RangeStudy.Steering)id;
            var first = new RangeStudy(new RoundTuning(), .02f, 13, 1, mode);
            var second = new RangeStudy(new RoundTuning(), .02f, 13, 1, mode);
            first.Next();
            second.Next();
            Assert.AreEqual(first.Csv(), second.Csv());
            if (mode == RangeStudy.Steering.Dive) Assert.Greater(first[0].Inputs, expected);
            else Assert.AreEqual(expected, first[0].Inputs);
        }
    }
}
