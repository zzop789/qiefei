using NUnit.Framework;

namespace Qiefei.Tests
{
    // Only public frame transitions are sampled. No PlayerPrefs or actual record is touched.
    public sealed class RecentRoundTests
    {
        static bool Record(RecentRounds recent, float metres, float seconds, bool practice = false)
        {
            var start = new RunFrame { Phase = RunPhase.Ready };
            var live = new RunFrame { Phase = RunPhase.Charging };
            var end = new RunFrame { Phase = metres == 0 ? RunPhase.Miss : RunPhase.Finished,
                Distance = metres, Time = seconds };
            recent.Observe(start, live, !practice);
            bool added = recent.Observe(live, end, !practice);
            Assert.IsFalse(recent.Observe(end, end, !practice));
            return added;
        }

        [Test]
        public void MedianUsesLastTenRealAttemptsIncludingMissesIndependentOfRecord()
        {
            var recent = new RecentRounds(false);
            Assert.IsTrue(Record(recent, 0, 3));
            Assert.IsTrue(Record(recent, 11000, 160));
            Assert.AreEqual(5500, recent.MedianMetres);
            Assert.AreEqual(81.5f, recent.MedianSeconds);
            for (int i = 1; i <= 10; i++) Record(recent, i * 1000, 101 + i);
            Assert.AreEqual(10, recent.Count);
            Assert.AreEqual(5500, recent.MedianMetres);
            Assert.AreEqual(106.5f, recent.MedianSeconds);
            var restored = new RecentRounds(false);
            restored.Restore(recent.Serialize());
            Record(restored, 1, 500);
            Assert.AreEqual(5500, restored.MedianMetres);
            Assert.AreEqual(107.5f, restored.MedianSeconds);
            restored.Restore("{\"Items\":[{\"Metres\":-1,\"Seconds\":55}]}");
            Assert.AreEqual(10, restored.Count);
        }

        [Test]
        public void PracticeCancellationAndLockingDuringPauseDoNotEnterStatistics()
        {
            var recent = new RecentRounds(false);
            Assert.IsFalse(Record(recent, 123, 1, true));
            var flight = new RunFrame { Phase = RunPhase.Flight };
            recent.Observe(default, flight, true);
            recent.ExcludeAttempt();
            Assert.IsFalse(recent.Observe(flight, new RunFrame {Phase = RunPhase.Finished,
                Time = 90, Distance = 4000}, true));
            recent.Observe(default, flight, true);
            recent.Observe(flight, default, true);
            Assert.AreEqual(0, recent.Count);
            Assert.IsTrue(Record(recent, 10051, 155));
            Assert.IsFalse(Record(recent, 1, 9, true));
            Assert.AreEqual(1, recent.Count);
            Assert.AreEqual(10051, recent.MedianMetres);
        }
    }
}
