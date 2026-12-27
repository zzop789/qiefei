using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    public class WindTransitionsTests
    {
        [Test]
        public void ChangingPitchAndFadingOutDoNotJumpToTheCarrierSpeed()
        {
            var voice = new WindVoice();
            voice.Step(.8f, 1.45f, .02f, .08f, .092f);
            Assert.That(voice.Gain, Is.InRange(.1f, .25f));
            voice.Step(.8f, 1, .02f, .08f, .092f);
            Assert.That(voice.Pitch, Is.InRange(1.3f, 1.44f));
            float pitch = voice.Pitch, level = voice.Gain;
            for (int i = 0; i < 110; i++)
            {
                voice.Step(0, .65f, .02f, .19f, .092f);
                Assert.That(voice.Gain, Is.LessThanOrEqualTo(level));
                Assert.AreEqual(pitch, voice.Pitch);
                level = voice.Gain;
            }
            Assert.Zero(voice.Gain);
        }

        [Test]
        public void LoopRampsAreIndependentOfTheNumberOfSubsteps()
        {
            var a = new WindVoice();
            var b = new WindVoice();
            a.Step(.32f, .7f, .02f, .08f, .092f);
            b.Step(.32f, .7f, .02f, .08f, .092f);
            a.Step(.68f, 1.5f, .12f, .08f, .092f);
            for (int i = 0; i < 6; i++) b.Step(.68f, 1.5f, .02f, .08f, .092f);
            Assert.That(a.Gain, Is.EqualTo(b.Gain).Within(1e-5f));
            Assert.That(a.Pitch, Is.EqualTo(b.Pitch).Within(1e-5f));
        }

        [Test]
        public void DuckRampsInAndReleasesAndSoftSnowTouchesLeaveMoreAir()
        {
            var shape = new WindContact();
            shape.Step(new RunFrame { Phase = RunPhase.Flight, Vy = -2 }, .02f, .038f, .13f);
            float brush = shape.TouchLevel;
            shape.Step(new RunFrame { Phase = RunPhase.Flight, Vy = -15 }, .02f, .038f, .13f);
            Assert.Less(brush, shape.TouchLevel);
            shape.Trigger(EventKind.SnowBurst, 1, .42f);
            shape.Step(default, .02f, .038f, .13f);
            Assert.Zero(shape.Duck);
            shape.Trigger(EventKind.Land, 1, .42f);
            shape.Step(default, .02f, .038f, .13f);
            float first = shape.Duck;
            Assert.That(first, Is.InRange(.001f, .05f));
            shape.Step(default, .02f, .038f, .13f);
            Assert.Greater(shape.Duck, first);
            shape.Trigger(EventKind.Hit, 1, .42f);
            shape.Step(default, .02f, .038f, .13f);
            Assert.That(shape.Duck, Is.InRange(.1f, .33f));
            for (int i = 0; i < 100; i++) shape.Step(default, .02f, .038f, .13f);
            Assert.Zero(shape.Duck);
        }

        [Test]
        public void PauseMayReverseWithoutResettingTheRamp()
        {
            var fader = new WindFader();
            fader.Step(true, .04f, .08f);
            Assert.That(fader.Output, Is.EqualTo(.5f).Within(.001f));
            fader.Step(false, .02f, .08f);
            Assert.That(fader.Output, Is.InRange(.51f, .99f));
            fader.Step(true, .08f, .08f);
            Assert.True(fader.Silent);
            Assert.Zero(fader.Output);
            fader.Step(false, .08f, .08f);
            Assert.AreEqual(1, fader.Output);
        }
    }
}
