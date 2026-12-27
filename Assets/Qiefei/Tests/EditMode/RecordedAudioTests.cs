using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;

namespace Qiefei.Tests
{
    public class RecordedAudioTests
    {
        // The take-off and throw are discrete speed gains. A constant-speed turn and a
        // stack release with unchanged speed must not create a synthetic gust.
        [Test]
        public void WindDistinguishesCruiseThrowCoastAndConstantSpeedRelease()
        {
            var map = new WindSignalMap();
            var curve = AnimationCurve.Linear(0, 0, 28, 1);
            float time = 0;
            float Sample(RunPhase phase, float speed, bool impulse, WindLayer layer)
            {
                map.Sample(new RunFrame { Phase = phase, Time = time += .02f, Vx = speed },
                    impulse, curve, .125f, 28f / 132f);
                map.GetTarget(layer, 1, out float gain, out _);
                return gain;
            }
            Sample(RunPhase.Held, 2, false, WindLayer.Air);
            float surge = Sample(RunPhase.Flight, 128, true, WindLayer.Rise);
            Assert.That(surge, Is.GreaterThan(.9f));
            float tail = Sample(RunPhase.Flight, 122, false, WindLayer.Rise);
            Assert.That(tail, Is.InRange(.1f, surge - .01f));
            for (int i = 0; i < 60; i++) tail = Sample(RunPhase.Flight, 85, false, WindLayer.Rise);
            Assert.That(tail, Is.LessThan(.001f));
            Assert.That(Sample(RunPhase.Flight, 85, false, WindLayer.Air), Is.EqualTo(85f / 132f).Within(.001f));
            Sample(RunPhase.Stacked, 52, false, WindLayer.Ground);
            Assert.AreEqual(0f, Sample(RunPhase.Flight, 52, true, WindLayer.Rise));
            map.ResetTracking();
            Assert.AreEqual(0f, Sample(RunPhase.Flight, 105, false, WindLayer.Rise));
        }

        // Production resources must be available after a fresh checkout, including isolated comedy routing.
        [Test]
        public void RecordingLibraryContainsEveryLoopCueAndBus()
        {
            const string root = "QiefeiFieldAudio/";
            var mixer = Resources.Load<AudioMixer>(root + "FlightMix");
            Assert.That(mixer, Is.Not.Null);
            foreach (string bus in new[] { "Wind", "Motion", "Contact", "Ground", "Comic", "Music" })
                Assert.That(mixer.FindMatchingGroups("Master/" + bus), Has.Length.EqualTo(1), bus);
            // Every new rule event must resolve to a real one-shot when the Inspector override is blank.
            foreach (string clip in System.Linq.Enumerable.Concat(
                new[] { "Air", "Steady", "Roll", "Rise", "Brake", "Ground", "ComicKnock" },
                System.Enum.GetNames(typeof(EventKind))))
            {
                var asset = Resources.Load<AudioClip>(root + clip);
                Assert.That(asset, Is.Not.Null, clip);
                Assert.That(asset.samples, Is.GreaterThan(256), clip);
                Assert.That(asset.channels, Is.EqualTo(1), clip);
            }
        }

        [Test]
        public void FlightMusicIsStereoAndIndependentOfTheSpeedMappedLoops()
        {
            var music = GameAssets.FlightMusic;
            Assert.AreEqual(2, music.channels);
            Assert.Greater(music.samples, music.frequency);
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory, music.loadType);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WindClipLibrary.Slot(WindLayer.Music));
        }
    }
}
