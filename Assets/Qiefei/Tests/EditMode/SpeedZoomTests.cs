using System;
using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    // Flow: round data -> fixed motion and acceleration -> rendered field of view at the display clock.
    public sealed class SpeedZoomTests
    {
        static readonly FlightCameraSettings Settings = new FlightCameraSettings();
        static readonly FlightSettings Flight = new FlightSettings();
        static RunFrame Moving(float time, float speed, RunPhase phase = RunPhase.Flight) =>
            new RunFrame { Time = time, Vx = speed, Phase = phase, X = 10, Y = 4 };
        static FlightCameraPose Sample(FlightCameraMotion camera, RunFrame frame) =>
            camera.Sample(frame, 16f / 9f, Settings);

        [Test]
        public void SignedSpeedChangeExpandsThenContractsAtEqualSpeed()
        {
            var profile = new CameraZoomTuning();
            // Hold the speed contribution constant so the signed acceleration points are the only variable.
            for (int i = 1; i < profile.Speed.Length; i++) profile.Speed[i].Response = .5f;
            FlightCameraPose AtCruise(float from)
            {
                var c = new FlightCameraMotion(Flight, profile);
                Sample(c, Moving(0, from));
                Sample(c, Moving(2, from));
                return Sample(c, Moving(2.16f, 85));
            }
            // All three starting speeds lie on the flat part, above the first nonzero point.
            var up = AtCruise(40);
            var steady = AtCruise(85);
            var down = AtCruise(130);
            Assert.That(up.SpeedChange, Is.GreaterThan(0));
            Assert.That(down.SpeedChange, Is.LessThan(0));
            Assert.That(up.ZoomFraction, Is.GreaterThan(steady.ZoomFraction + .035f));
            Assert.That(down.ZoomFraction, Is.LessThan(steady.ZoomFraction - .015f));
            Assert.That(steady.SpeedChange, Is.Zero);
            Assert.That(up.Lens.Distance, Is.GreaterThan(steady.Lens.Distance));
            Assert.That(down.Lens.Distance, Is.LessThan(steady.Lens.Distance));
            Assert.That(up.Lens.HalfWidth, Is.GreaterThan(down.Lens.HalfWidth * 1.04f));
        }

        [Test]
        public void TurningWithoutSpeedChangeDoesNotPumpTheLens()
        {
            var c = new FlightCameraMotion(Flight);
            Sample(c, Moving(0, 20));
            var initial = Sample(c, Moving(3, 20));
            var turn = Moving(3.02f, 12);
            turn.Vy = -16;
            var turned = Sample(c, turn);
            Assert.That(turned.SpeedChange, Is.EqualTo(0).Within(1e-5));
            Assert.That(turned.ZoomFraction, Is.EqualTo(initial.ZoomFraction).Within(1e-5));
        }

        [Test]
        public void CatchMovesInAndReleasePullsBackAtTheSameHeight()
        {
            var c = new FlightCameraMotion(Flight);
            Sample(c, Moving(0, 0, RunPhase.Drop));
            var departure = Sample(c, Moving(.02f, 132));
            Assert.That(departure.ZoomFraction, Is.InRange(.005f, .02f));
            var cruise = Sample(c, Moving(.3f, 110));
            var carry = Sample(c, Moving(.55f, 2, RunPhase.Held));
            var release = Sample(c, Moving(.75f, 104));
            Assert.That(cruise.ZoomFraction, Is.GreaterThan(.20f));
            Assert.That(carry.ZoomFraction, Is.LessThan(cruise.ZoomFraction));
            Assert.That(release.ZoomFraction, Is.GreaterThan(carry.ZoomFraction));
            Assert.That(carry.Lens.Magnification, Is.GreaterThan(cruise.Lens.Magnification));
            Assert.That(release.Lens.Distance, Is.GreaterThan(carry.Lens.Distance));
            foreach (var p in new[] {departure, cruise, carry, release})
            {
                Assert.That(p.ZoomFraction, Is.InRange(0, Settings.ZoomFraction));
                Assert.That(.5f + (4f - p.CenterY) / (2 * p.HalfHeight), Is.InRange(.12f, .7f));
                Assert.That(p.CenterY - p.HalfHeight, Is.LessThan(0));
            }
        }

        [Test]
        public void DisplayGroupingPauseAndRetryLeaveTheFixedEnvelopeIntact()
        {
            var a = new FlightCameraMotion(Flight);
            var b = new FlightCameraMotion(Flight);
            for (int i = 0; i <= 120; i++)
            {
                var f = Moving(i * .02f, i == 0 ? 0 : i < 55 ? 35 - i * .3f : i < 74 ? 3 : 30);
                a.Observe(f);
                b.Observe(f);
                if (i > 0) Sample(a, Moving(f.Time - .008f, f.Vx));
                var pose = Sample(a, f);
                Assert.That(Sample(a, f).ZoomFraction, Is.EqualTo(pose.ZoomFraction));
                if (i % 3 == 0)
                    Assert.That(Sample(b, f).ZoomFraction, Is.EqualTo(pose.ZoomFraction).Within(1e-6));
            }
            a.Reset();
            var reset = Sample(a, Moving(0, 0, RunPhase.Ready));
            Assert.That(reset.ZoomFraction, Is.Zero);
            Assert.That(reset.SpeedChange, Is.Zero);
        }

        [Test]
        public void CameraPairsBindByKeyAndFallBackForBrokenSheets()
        {
            string[] rows = TuningSheet.Format(new RoundTuning()).TrimEnd().Split('\n');
            Array.Reverse(rows, 1, rows.Length - 1);
            int response = Array.FindIndex(rows, row => row.Contains("Camera,Acceleration06,Response"));
            var table = CameraPointTable.Bind(rows);
            Assert.That(table, Is.Not.Null);
            Assert.That(table.Contains(response), Is.True);
            Assert.That(table.Contains(Array.FindIndex(rows, row => row.Contains("Camera,Default"))), Is.False);
            rows[response] = rows[response].Replace("Acceleration06", "Acceleration03");
            Assert.That(CameraPointTable.Bind(rows), Is.Null);
        }

        [Test]
        public void PointEditsAndStrikeSettingsRoundTripIntoFreshProfiles()
        {
            var values = new RoundTuning();
            values.Flight.DropToSwingSeconds = .98f;
            values.Flight.RiseAdvanceSeconds = .6f;
            values.Camera.Speed[2].Response = .72f;
            values.Camera.Acceleration[1].Input = -46;
            string csv = TuningSheet.Format(values);
            var decoded = TuningSheet.Parse(csv);
            Assert.AreEqual(csv, TuningSheet.Format(decoded));
            Assert.AreEqual(.98f, decoded.Flight.DropToSwingSeconds);
            Assert.AreEqual(.6f, decoded.Flight.RiseAdvanceSeconds);
            Assert.AreEqual(-46, decoded.Camera.Acceleration[1].Input);
            var motion = new FlightCameraMotion(decoded.Flight, decoded.Camera);
            Sample(motion, Moving(0, 70));
            Assert.That(Sample(motion, Moving(4, 70)).ZoomFraction, Is.EqualTo(.72f * Settings.ZoomFraction).Within(1e-5));
            Assert.AreEqual(.44f, new RoundTuning().Camera.Speed[2].Response);
        }

        [TestCase("Speed02,Input,35", "Speed02,Input,70")]
        [TestCase("Acceleration01,Input,-450", "Acceleration01,Input,0")]
        [TestCase("Acceleration04,Response,0", "Acceleration04,Response,0.5")]
        [TestCase("Speed02,Response,0.12", "Speed02,Response,-1")]
        [TestCase("ContractSeconds,0.22", "ContractSeconds,0")]
        [TestCase("ChargeRiseSeconds,2.24", "ChargeRiseSeconds,0")]
        [TestCase("RiseAdvanceSeconds,0.4", "RiseAdvanceSeconds,-0.2")]
        [TestCase("ReboundDelaySeconds,0.038", "ReboundDelaySeconds,0.28")]
        [TestCase("RiseAdvanceSeconds,0.4", "RiseAdvanceSeconds,0.70")]
        public void InvalidCandidateHasLineNumberAndCannotAffectLiveData(string from, string to)
        {
            string csv = TuningSheet.Format(new RoundTuning());
            Assert.That(csv, Does.Contain(from));
            var catalog = TuningCatalog.Load();
            string before = catalog.Revision;
            var ex = Assert.Throws<FormatException>(() => TuningSheet.Parse(csv.Replace(from, to)));
            Assert.That(ex.Message, Does.Contain("行"));
            Assert.That(catalog.Revision, Is.EqualTo(before));
        }
    }
}
