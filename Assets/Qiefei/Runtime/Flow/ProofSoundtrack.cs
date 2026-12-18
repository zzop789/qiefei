using System;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Qiefei
{
    // Flow: optional proof recording -> Unity's own rendered mixer output -> interleaved float PCM.
    // The capture clock follows video frames, never wall time. No system audio or microphone is read.
    internal sealed class ProofSoundtrack : IDisposable
    {
        readonly BinaryWriter writer;
        readonly int channels;
        readonly int rate;
        bool active;

        internal ProofSoundtrack(string folder)
        {
            var config = AudioSettings.GetConfiguration();
            rate = config.sampleRate;
            channels = config.speakerMode switch {
                AudioSpeakerMode.Mono => 1, AudioSpeakerMode.Stereo => 2, AudioSpeakerMode.Quad => 4,
                AudioSpeakerMode.Surround => 5, AudioSpeakerMode.Mode5point1 => 6, AudioSpeakerMode.Mode7point1 => 8,
                _ => throw new InvalidOperationException("Unsupported recording speaker mode.")
            };
            File.WriteAllText(Path.Combine(folder, "mix.txt"), $"sampleRate={rate}\nchannels={channels}\nformat=f32le\n");
            writer = new BinaryWriter(File.Open(Path.Combine(folder, "mix.f32"), FileMode.Create, FileAccess.Write));
            active = AudioRenderer.Start();
            if (!active)
            {
                writer.Dispose();
                throw new InvalidOperationException("Unity cannot enter offline audio capture mode.");
            }
        }

        // Called once at the end of each captured frame, including the first and last frames.
        internal bool Capture()
        {
            int samples = AudioRenderer.GetSampleCountForCaptureFrame();
            // A video step may be shorter than one DSP block. Render even an empty buffer
            // so Unity advances the mixer clock and emits the whole block on a later step.
            if (samples < 0) return false;
            using (var data = new NativeArray<float>(samples * channels, Allocator.Temp))
            {
                if (!AudioRenderer.Render(data)) return false;
                for (int i = 0; i < data.Length; i++) writer.Write(data[i]);
            }
            return true;
        }

        public void Dispose()
        {
            if (!active) return;
            AudioRenderer.Stop();
            writer.Dispose();
            active = false;
        }
    }
}
