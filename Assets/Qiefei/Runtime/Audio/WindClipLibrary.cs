using UnityEngine;

namespace Qiefei
{
    // WindSound borrows Inspector assets and asks this per-player library to supply missing clips.
    // Only generated clips enter these caches and are destroyed with the component.
    internal sealed class WindClipLibrary
    {
        internal const int CueCount = 7;
        const int SampleRate = 22050;
        const float Tau = 2f * Mathf.PI;
        readonly AudioClip[] beds = new AudioClip[6];
        readonly AudioClip[] cues = new AudioClip[CueCount];

        internal AudioClip GetLoop(WindLayer layer) => beds[(int)layer] ??= MakeBed(layer);
        internal AudioClip GetAction(EventKind kind) => cues[(int)kind] ??= MakeCue(kind);

        // Each recording has its own spectrum. The side-on roll is a throaty filtered burst;
        // aligned flight retains a high soft whistle, acceleration hisses, braking exhales.
        static AudioClip MakeBed(WindLayer layer)
        {
            int length = SampleRate * 2, overlap = SampleRate / 20;
            var samples = new float[length + overlap];
            var random = new System.Random(717 + (int)layer * 709);
            float low = 0f, mid = 0f, high = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                low += 0.024f * (noise - low);
                mid += 0.13f * (noise - mid);
                high += 0.45f * (noise - high);
                float upper = high - mid;
                switch (layer)
                {
                    case WindLayer.Air: samples[i] = 1.35f * low + 0.44f * mid; break;
                    case WindLayer.Steady:
                        samples[i] = 0.33f * upper + 0.13f * Mathf.Sin(Tau * 617f * t + 2f * Mathf.Sin(Tau * 2f * t));
                        break;
                    case WindLayer.Roll: samples[i] = 2.1f * (mid - low) + 0.28f * low; break;
                    case WindLayer.Rise:
                        samples[i] = 0.54f * upper + 0.10f * Mathf.Sin(Tau * 857f * t + 5f * Mathf.Sin(Tau * 3f * t));
                        break;
                    case WindLayer.Brake: samples[i] = (1.7f * mid - 0.5f * low) * (0.78f + 0.22f * Mathf.Sin(Tau * 19f * t)); break;
                    default: samples[i] = (0.6f * upper + 0.72f * mid) * (0.69f + 0.31f * Mathf.Sin(Tau * 47f * t)); break;
                }
            }
            // Overlap the continuation with the head to avoid a transient at the loop boundary.
            for (int i = 0; i < overlap; i++)
                samples[i] = Mathf.Lerp(samples[length + i], samples[i], i / (float)overlap);
            System.Array.Resize(ref samples, length);
            return SaveClip(layer.ToString(), samples);
        }

        // Contact transients use different attacks and frequency sweeps so a catch, an ice
        // landing and a release can be distinguished even while watching the next animal.
        static AudioClip MakeCue(EventKind kind)
        {
            float duration = kind == EventKind.Finish ? 0.50f : kind == EventKind.Miss ? 0.32f : 0.22f;
            var samples = new float[Mathf.CeilToInt(SampleRate * duration)];
            var random = new System.Random(319 + (int)kind);
            float filtered = 0f, angle = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate, u = t / duration;
                float noise = (float)random.NextDouble() * 2f - 1f;
                filtered += 0.25f * (noise - filtered);
                float freq, tone, hiss, decay;
                switch (kind)
                {
                    case EventKind.Swing: freq = 180f + 360f * u; tone = 0.10f; hiss = 0.67f; decay = 3.5f; break;
                    case EventKind.Hit: freq = 64f + 237f * Mathf.Exp(-23f * t); tone = 0.79f; hiss = 0.49f; decay = 7f; break;
                    case EventKind.Miss: freq = 360f - 158f * u; tone = 0.24f; hiss = 0.12f; decay = 3.8f; break;
                    case EventKind.Land: freq = 88f - 47f * u; tone = 0.40f; hiss = 0.78f; decay = 6.4f; break;
                    case EventKind.Catch: freq = 280f - 167f * u; tone = 0.51f; hiss = 0.27f; decay = 5.7f; break;
                    case EventKind.Release: freq = 270f + 460f * u; tone = 0.31f; hiss = 0.53f; decay = 3.6f; break;
                    default: freq = u < 0.49f ? 392f : 523.25f; tone = 0.31f; hiss = 0f; decay = 3.3f; break;
                }
                angle += Tau * freq / SampleRate;
                float envelope = Mathf.Min(t * 390f, 1f) * Mathf.Exp(-decay * u) * Mathf.Clamp01((1f - u) * 26f);
                samples[i] = (tone * Mathf.Sin(angle) + hiss * filtered) * envelope;
            }
            return SaveClip(kind.ToString(), samples);
        }

        static AudioClip SaveClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create("Qiefei " + name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // WindSound.OnDestroy releases its playback sources before releasing generated native clips.
        internal void Release()
        {
            foreach (var clip in beds)
                if (clip != null) Object.Destroy(clip);
            foreach (var clip in cues)
                if (clip != null) Object.Destroy(clip);
        }
    }
}
