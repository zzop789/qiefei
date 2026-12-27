using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Qiefei.Tests
{
    public class WindPlaybackTests
    {
        [UnityTest]
        public IEnumerator SnowOverlapsTheRealSourcesAndPauseRetryAndMuteDoNotLeak()
        {
            var host = new GameObject("Snow transition");
            try
            {
                var wind = host.AddComponent<WindSound>();
                wind.ApplyTuning(new[] { .42f, .24f, .54f, .30f, .37f, .32f, .75f }, 132);
                var sources = host.GetComponents<AudioSource>();
                AudioSource Find(string name) =>
                    System.Array.Find(sources, s => s.loop && s.clip && s.clip.name == name);
                var air = Find("Air");
                var snow = Find("Ground");
                var steady = Find("Steady");
                var f = new RunFrame { Phase = RunPhase.Flight, Vx = 86, Y = 5, Vy = -11 };
                void Advance(RunEvent[] cues = null)
                {
                    f.Time += .02f;
                    wind.Present(f, cues, .02f, false);
                }
                for (int i = 0; i < 50; i++) Advance();
                float high = air.volume, cruise = steady.volume;
                Assert.Greater(high, .1f);
                Assert.AreEqual(0f, snow.volume);
                f.Phase = RunPhase.Slide;
                f.Y = .4f;
                f.Vy = 0;
                Advance(new[] { new RunEvent(EventKind.Land) });
                Assert.That(air.volume, Is.InRange(high * .75f, high));
                Assert.That(steady.volume, Is.InRange(cruise * .75f, cruise));
                Assert.Greater(snow.volume, 0);
                float start = snow.volume;
                for (int i = 0; i < 12; i++) Advance();
                Assert.Greater(snow.volume, start);
                Assert.Greater(steady.volume, 0);
                Debug.Log($"Landing overlap at 260 ms: steady={steady.volume:F4}, ground={snow.volume:F4}");
                float before = snow.volume;
                wind.Present(f, null, .02f, true);
                Assert.AreEqual(before, snow.volume);
                yield return new WaitForSecondsRealtime(.24f);
                foreach (var source in sources) Assert.Zero(source.volume);
                wind.Present(f, null, .02f, false);
                Assert.Zero(snow.volume);
                yield return new WaitForSecondsRealtime(.24f);
                Assert.Greater(snow.volume, start);
                wind.SetVolume(0);
                yield return new WaitForSecondsRealtime(.15f);
                foreach (var source in sources) Assert.Zero(source.volume);
                wind.Present(default, null, .02f, false);
                wind.SetVolume(.8f);
                yield return new WaitForSecondsRealtime(.15f);
                foreach (var source in sources) if (source.loop) Assert.Zero(source.volume);
            }
            finally { Object.Destroy(host); }
        }
    }
}
