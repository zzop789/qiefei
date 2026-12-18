using NUnit.Framework;

namespace Qiefei.Tests
{
    public sealed class DisplayClockTests
    {
        static RunFlow Flying()
        {
            var flow = new RunFlow(new ArcticCourse(51), new FlightSettings());
            flow.Press();
            for (int i = 0; i < 52; i++) flow.Step(.02f, 0, out _);
            flow.Release();
            for (int i = 0; i < 66; i++) flow.Step(.02f, 0, out _);
            Assert.AreEqual(RunPhase.Flight, flow.Frame.Phase);
            Assert.Greater(flow.Frame.X - flow.Previous.X, 1f);
            return flow;
        }

        [TestCase(0f)]
        [TestCase(.42f)]
        [TestCase(.95f)]
        public void KeyboardPauseUsesThisRenderFractionUntilTheFirstNewPhysicsTick(float fraction)
        {
            var flow = Flying();
            var clock = new RunFrameInterpolation();
            var previous = flow.Previous;
            var current = flow.Frame;
            flow.TogglePause();
            var held = clock.Sample(flow.Previous, flow.Frame, flow.Paused, fraction);
            Assert.That(held.X, Is.EqualTo(previous.X + (current.X - previous.X) * fraction).Within(.0001f));
            Assert.IsFalse(flow.Step(.02f, 0, out _));
            Assert.AreEqual(held, clock.Sample(flow.Previous, flow.Frame, flow.Paused, .1f));
            flow.TogglePause();
            Assert.AreEqual(held, clock.Sample(flow.Previous, flow.Frame, flow.Paused, .02f));
            Assert.IsTrue(flow.Step(.02f, 0, out _));
            var next = clock.Sample(flow.Previous, flow.Frame, false, fraction);
            Assert.That(next.Time - held.Time, Is.EqualTo(.02f).Within(.00001f));
        }

        [Test]
        public void HudPauseAfterRenderingCannotRewindAndRetryClearsTheLatch()
        {
            var flow = Flying();
            var clock = new RunFrameInterpolation();
            var rendered = clock.Sample(flow.Previous, flow.Frame, false, .9f);
            flow.TogglePause();
            Assert.AreEqual(rendered, clock.Sample(flow.Previous, flow.Frame, flow.Paused, .05f));
            Assert.AreEqual(rendered, clock.Sample(flow.Previous, flow.Frame, flow.Paused, .98f));
            flow.Restart();
            Assert.AreEqual(RunPhase.Ready, clock.Sample(flow.Previous, flow.Frame, flow.Paused, .55f).Phase);
            flow.Press();
            flow.Step(.02f, 0, out _);
            Assert.AreEqual(RunPhase.Charging, clock.Sample(flow.Previous, flow.Frame, false, .2f).Phase);
        }
    }
}
