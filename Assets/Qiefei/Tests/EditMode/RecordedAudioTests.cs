using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;

namespace Qiefei.Tests
{
    public class RecordedAudioTests
    {
        // Production resources must be available after a fresh checkout, including isolated comedy routing.
        [Test]
        public void RecordingLibraryContainsEveryLoopCueAndBus()
        {
            const string root = "QiefeiFieldAudio/";
            var mixer = Resources.Load<AudioMixer>(root + "FlightMix");
            Assert.That(mixer, Is.Not.Null);
            foreach (string bus in new[] { "Wind", "Motion", "Contact", "Ground", "Comic" })
                Assert.That(mixer.FindMatchingGroups("Master/" + bus), Has.Length.EqualTo(1), bus);
            foreach (string clip in new[] { "Air", "Steady", "Roll", "Rise", "Brake", "Ground",
                "Swing", "Hit", "Miss", "Land", "Catch", "Release", "Finish", "ComicKnock" })
            {
                var asset = Resources.Load<AudioClip>(root + clip);
                Assert.That(asset, Is.Not.Null, clip);
                Assert.That(asset.samples, Is.GreaterThan(256), clip);
                Assert.That(asset.channels, Is.EqualTo(1), clip);
            }
        }
    }
}
