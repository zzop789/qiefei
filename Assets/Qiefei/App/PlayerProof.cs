using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Qiefei
{
    // Optional packaged-player acceptance run. Keyboard events travel through the same App input
    // as human play. Evidence comes from committed gameplay facts and the rendered backbuffer.
    public sealed class PlayerProof : MonoBehaviour
    {
        private DemoGame game;
        private string directory;
        private readonly List<string> facts = new List<string>();
        private readonly HashSet<AnimalKind> animals = new HashSet<AnimalKind>();
        private readonly HashSet<string> captures = new HashSet<string>();
        private Keyboard keys;
        private bool hit, finished;
        private readonly Dictionary<string, float> peakLayerGain = new Dictionary<string, float>();

        public static string OutputDirectory()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-qiefei-check") return Path.GetFullPath(args[i + 1]);
            return null;
        }

        public void Begin(DemoGame host, string folder)
        {
            game = host;
            directory = folder;
            Directory.CreateDirectory(folder);
            game.Fact += Record;
            keys = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            StartCoroutine(Exercise());
        }

        private void Record(RunFrame frame, RunEvent fact)
        {
            facts.Add(string.Format(CultureInfo.InvariantCulture, "{0:F3} {1} {2} x={3:F2} y={4:F2} distance={5:F2}",
                frame.Time, fact.Kind, fact.Animal, frame.X, frame.Y, frame.Distance));
            if (fact.Kind == EventKind.Catch) animals.Add(fact.Animal);
            hit |= fact.Kind == EventKind.Hit;
            finished |= fact.Kind == EventKind.Finish;
        }

        private void Keys(params Key[] pressed)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(pressed));
        }

        // Wait for the final composited image so the score and controls are part of the evidence.
        private IEnumerator Capture(string name)
        {
            if (!captures.Add(name)) yield break;
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            if (texture == null) { Fail("No framebuffer: " + name); yield break; }
            // A hidden Windows swap chain may return an all-black buffer while simulation still runs.
            Color first = texture.GetPixel(0, 0);
            bool visible = false;
            for (int y = 1; y <= 8 && !visible; y++)
                for (int x = 1; x <= 12; x++)
                {
                    Color sample = texture.GetPixel(texture.width * x / 13, texture.height * y / 9);
                    if (Mathf.Abs(sample.grayscale - first.grayscale) > 0.1f) { visible = true; break; }
                }
            if (!visible)
            {
                Destroy(texture);
                Fail("Empty rendered image: " + name);
                yield break;
            }
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }

        private IEnumerator Exercise()
        {
            bool allRelays = Array.IndexOf(Environment.GetCommandLineArgs(), "-qiefei-all-relays") >= 0;
            Time.captureFramerate = allRelays ? 50 : 60;
            yield return null;
            yield return Capture("01-ready");
            Keys(Key.Space);
            for (int n = 0; n < 18; n++) yield return null;
            Keys();
            for (int n = 0; n < 200 && game.Frame.Phase != RunPhase.Miss; n++) yield return null;
            if (game.Frame.Phase != RunPhase.Miss) { Fail("Early swing did not miss"); yield break; }
            yield return Capture("02-miss");
            Keys(Key.R); yield return null; yield return null; Keys(); yield return null;
            if (game.Frame.Phase != RunPhase.Ready) { Fail("Retry did not restore Ready"); yield break; }

            Keys(Key.Space);
            // Pick the fixed-step charge value by public frame time, without mutating the simulator.
            // At 50 Hz a queued key is sampled in Update and reaches the next FixedUpdate.
            float releaseAt = allRelays ? 0.675f : 0.955f;
            for (int n = 0; n < 200 && game.Frame.Time < releaseAt; n++) yield return null;
            Keys();
            bool pauseChecked = false;
            var soundLayers = game.GetComponents<AudioSource>();
            for (int n = 0; n < 4200; n++)
            {
                var frame = game.Frame;
                foreach (var source in soundLayers)
                    if (source.clip != null && source.loop)
                    {
                        string layer = source.clip.name;
                        peakLayerGain.TryGetValue(layer, out float peak);
                        peakLayerGain[layer] = Mathf.Max(peak, source.volume);
                    }
                if (frame.Phase == RunPhase.Miss) { Fail("Timed launch missed"); yield break; }
                if (frame.Phase == RunPhase.Flight && frame.PhaseTime > 0.14f)
                {
                    yield return Capture("03-flight");
                    if (!pauseChecked)
                    {
                        Keys(Key.Escape); yield return null; yield return null; Keys(); yield return null;
                        float before = game.Frame.Time;
                        for (int j = 0; j < 5; j++) yield return null;
                        if (!game.Paused || game.Frame.Time != before) { Fail("Pause advanced the run"); yield break; }
                        Keys(Key.Escape); yield return null; yield return null; Keys(); yield return null;
                        pauseChecked = !game.Paused;
                    }
                }
                if ((frame.Phase == RunPhase.Held || frame.Phase == RunPhase.Stacked) && frame.PhaseTime > 0.12f)
                    yield return Capture("04-relay-" + frame.HolderKind);
                if (frame.Phase == RunPhase.Finished) break;
                yield return null;
            }
            if (!hit || !finished || !pauseChecked || animals.Count < (allRelays ? 4 : 1) || game.Frame.Distance <= 0)
            { Fail("Playable loop did not reach a scored finish and relay"); yield break; }
            yield return Capture("05-result");
            float distance = game.Frame.Distance;
            Keys(Key.R); yield return null; yield return null; Keys(); yield return null;
            if (game.Frame.Phase != RunPhase.Ready || game.Frame.Distance != 0f)
            { Fail("Finished retry did not reset distance"); yield break; }
            foreach (var layer in peakLayerGain)
                facts.Add("Audio peak gain " + layer.Key + "=" + layer.Value.ToString("F3", CultureInfo.InvariantCulture));
            facts.Add("PASS distance=" + distance.ToString("F2", CultureInfo.InvariantCulture) +
                      " uniqueAnimals=" + animals.Count + " miss/pause/retry=true");
            File.WriteAllLines(Path.Combine(directory, "player-check.txt"), facts);
            Debug.Log("QIEFEI_PLAYER_CHECK_PASSED");
            Application.Quit(0);
        }

        private void Fail(string reason)
        {
            facts.Add("FAIL " + reason + " phase=" + game.Frame.Phase);
            File.WriteAllLines(Path.Combine(directory, "player-check.txt"), facts);
            Debug.LogError("QIEFEI_PLAYER_CHECK_FAILED " + reason);
            Application.Quit(2);
        }
    }
}
