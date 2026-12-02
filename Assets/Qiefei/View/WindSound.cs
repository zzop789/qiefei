using System.Collections.Generic;
using UnityEngine;

namespace Qiefei
{
    // Flow: fixed-step frames feed six independent looping sources. One-shot events align
    // impacts and releases without changing the flight simulation or reading the camera.
    public sealed class WindSound : MonoBehaviour
    {
        enum Layer
        {
            [InspectorName("全部")] All = -1,
            [InspectorName("风底")] Air,
            [InspectorName("稳飞")] Steady,
            [InspectorName("翻滚")] Roll,
            [InspectorName("加速")] Rise,
            [InspectorName("减速")] Brake,
            [InspectorName("地表")] Ground,
            [InspectorName("动作")] Actions
        }

        [Header("试听与分层增益")]
        [SerializeField, InspectorName("独听声层")] Layer solo = Layer.All;
        [SerializeField, Range(0f, 1f)] float air = 0.42f, steady = 0.24f, roll = 0.54f;
        [SerializeField, Range(0f, 1f)] float acceleration = 0.30f, braking = 0.37f, ground = 0.32f;
        [SerializeField, Range(0f, 1f)] float actions = 0.75f;

        [Header("响应曲线与时间（秒）")]
        [SerializeField, Tooltip("横轴为空速（米/秒），纵轴为相对强度（0–1）。")]
        AnimationCurve speedToIntensity = AnimationCurve.Linear(0.4f, 0f, 28f, 1f);
        [SerializeField, Tooltip("横轴为动作强度（0–1），纵轴为该动作的音量倍率（0–1）。")]
        AnimationCurve impactToGain = AnimationCurve.Linear(0f, 0.45f, 1f, 1f);
        [SerializeField, Min(0f)] float attackSeconds = 0.08f, releaseSeconds = 0.12f, rollPulseSeconds = 0.03f;
        [SerializeField, Min(0f)] float speedFilterSeconds = 0.125f;

        // Named slots avoid relying on a designer remembering the order of a clip array.
        [System.Serializable] sealed class LoopClips
        {
            public AudioClip air = null, steady = null, roll = null, rise = null, brake = null, ground = null;
            public AudioClip For(Layer layer) => layer switch
            {
                Layer.Air => air, Layer.Steady => steady, Layer.Roll => roll,
                Layer.Rise => rise, Layer.Brake => brake, Layer.Ground => ground, _ => null
            };
        }

        [System.Serializable] sealed class ActionClips
        {
            public AudioClip swing = null, hit = null, miss = null, land = null, catchSound = null, release = null, finish = null;
            public AudioClip For(EventKind kind) => kind switch
            {
                EventKind.Swing => swing, EventKind.Hit => hit, EventKind.Miss => miss,
                EventKind.Land => land, EventKind.Catch => catchSound, EventKind.Release => release,
                EventKind.Finish => finish, _ => null
            };
        }

        [Header("自定义素材（留空使用合成音）")]
        [SerializeField] LoopClips loopClips = new LoopClips();
        [SerializeField] ActionClips actionClips = new ActionClips();
        const int SampleRate = 22050;
        const float Tau = 2f * Mathf.PI;
        readonly AudioSource[] beds = new AudioSource[6];
        readonly AudioClip[] fallbackBeds = new AudioClip[6], fallbackCues = new AudioClip[7];
        readonly float[] gains = new float[6];
        readonly List<AudioClip> owned = new List<AudioClip>();
        AudioSource effects;
        float master = 0.8f, previousSpeed, previousTime, filteredAcceleration;
        bool tracking, wasPaused, active;

        void Awake()
        {
            // Each instance owns its generated recordings and sources. No scenes, assets or
            // authored mixer groups are required to hear the prototype in a standalone build.
            for (int i = 0; i < beds.Length; i++)
            {
                beds[i] = NewSource(true);
                beds[i].clip = GetLoop((Layer)i);
                beds[i].Play();
            }
            effects = NewSource(false);
            // Warm the chosen one-shots during setup so the first bat hit adds no synthesis work.
            for (int i = 0; i < fallbackCues.Length; i++) GetAction((EventKind)i);
            active = true;
            SetVolume(master);
        }

        AudioSource NewSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            return source;
        }

        // Scene components have no guaranteed Awake order. Store the setting even if App calls
        // first, then apply it after our sources exist. Independent gains survive a mute/unmute.
        public void SetVolume(float amount)
        {
            master = Mathf.Clamp01(amount);
            if (!active) return;
            for (int i = 0; i < beds.Length; i++)
                beds[i].volume = Audible((Layer)i) ? gains[i] * master : 0f;
            effects.volume = Audible(Layer.Actions) ? actions * master : 0f;
        }

        bool Audible(Layer channel) => solo == Layer.All || solo == channel;

        // Only clips created by SaveClip enter the lifetime list. Inspector assets are borrowed,
        // and replacing or clearing a slot in Play mode selects its new content on the next step.
        AudioClip GetLoop(Layer layer)
        {
            AudioClip asset = loopClips.For(layer);
            return asset != null ? asset : (fallbackBeds[(int)layer] ??= MakeBed(layer));
        }

        AudioClip GetAction(EventKind kind)
        {
            AudioClip asset = actionClips.For(kind);
            return asset != null ? asset : (fallbackCues[(int)kind] ??= MakeCue(kind));
        }

        // App forwards ordered events once per fixed step; sampling scalar speed makes a turn
        // at constant speed quiet. Phase changes and clock resets cannot create false surges.
        public void Present(RunFrame f, IReadOnlyList<RunEvent> events, float dt, bool paused)
        {
            if (!active || !isActiveAndEnabled) return;
            if (wasPaused != paused)
            {
                wasPaused = paused;
                tracking = false;
                filteredAcceleration = 0f;
                foreach (var bed in beds)
                {
                    if (paused) bed.Pause();
                    else bed.UnPause();
                }
                if (paused) effects.Stop();
            }
            if (paused) return;
            effects.volume = Audible(Layer.Actions) ? actions * master : 0f;

            if (f.Time < previousTime)
            {
                // A restart discards tails and impulses belonging to the previous attempt.
                effects.Stop();
                System.Array.Clear(gains, 0, gains.Length);
                tracking = false;
            }
            bool flying = f.Phase == RunPhase.Flight;
            bool sliding = f.Phase == RunPhase.Slide || f.Phase == RunPhase.Stacked;
            float speed = Mathf.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy);
            bool impulse = false;
            if (events != null)
            {
                for (int i = 0; i < events.Count; i++)
                {
                    RunEvent cue = events[i];
                    if (cue.Kind == EventKind.Hit || cue.Kind == EventKind.Release) impulse = true;
                    if (effects.volume > 0f)
                    {
                        float strength01 = Mathf.Clamp01(cue.Strength);
                        float gain = Mathf.Clamp01(impactToGain.Evaluate(strength01));
                        effects.PlayOneShot(GetAction(cue.Kind), gain);
                    }
                }
            }

            float elapsed = f.Time - previousTime;
            if (!flying || !tracking || impulse || elapsed < 0f || elapsed > 0.25f)
                filteredAcceleration = 0f;
            else if (elapsed > 0.0001f)
            {
                float derivative = Mathf.Clamp((speed - previousSpeed) / elapsed, -45f, 45f);
                filteredAcceleration = Mathf.Lerp(filteredAcceleration, derivative, Response(elapsed, speedFilterSeconds));
            }
            previousSpeed = speed;
            previousTime = f.Time;
            tracking = flying;

            float strength = Mathf.Clamp01(speedToIntensity.Evaluate(speed));
            float spin = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 7f, Mathf.Abs(f.Omega)));
            float aligned = Mathf.Clamp01((f.Vx * Mathf.Cos(f.Angle) + f.Vy * Mathf.Sin(f.Angle)) / Mathf.Max(speed, 0.1f));
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(f.Angle), 4f);
            float rise = Mathf.InverseLerp(0.65f, 10f, filteredAcceleration);
            float fall = Mathf.InverseLerp(0.8f, 13f, -filteredAcceleration);
            float mixTime = Mathf.Clamp(dt, 0f, 0.12f);

            Apply(Layer.Air, flying ? strength * air : sliding ? strength * air * 0.20f : 0f,
                0.69f + 0.78f * strength + 0.10f * Mathf.Clamp01(f.Area), mixTime);
            Apply(Layer.Steady, flying ? steady * strength * (1f - spin) * (0.28f + 0.72f * aligned) : 0f,
                0.83f + strength * 0.37f, mixTime);
            Apply(Layer.Roll, flying ? roll * spin * (0.2f + 0.8f * strength) * (0.07f + 0.93f * pulse) : 0f,
                0.85f + 0.38f * strength + 0.12f * pulse, mixTime);
            Apply(Layer.Rise, flying ? acceleration * rise : 0f, 0.78f + 0.75f * strength + 0.25f * rise, mixTime);
            Apply(Layer.Brake, flying ? braking * fall : 0f, 0.75f + 0.40f * strength - 0.10f * fall, mixTime);
            float roughness = f.Surface == SurfaceKind.Ice ? 0.48f : f.Surface == SurfaceKind.Powder ? 1.0f : 0.75f;
            Apply(Layer.Ground, sliding ? ground * Mathf.Sqrt(strength) * roughness : 0f,
                0.63f + 0.48f * strength + (1f - roughness) * 0.28f, mixTime);
        }

        void Apply(Layer layer, float gain, float pitch, float dt)
        {
            int index = (int)layer;
            var source = beds[index];
            AudioClip clip = GetLoop(layer);
            if (source.clip != clip)
            {
                source.clip = clip;
                source.Play();
            }
            // Fast roll pulses use their own response; leaving the layer uses the common release.
            float seconds = gain > gains[index] ? attackSeconds : releaseSeconds;
            if (layer == Layer.Roll && gain > 0f) seconds = rollPulseSeconds;
            gains[index] = Mathf.Lerp(gains[index], gain, Response(dt, seconds));
            source.volume = Audible(layer) ? gains[index] * master : 0f;
            source.pitch = pitch;
        }

        static float Response(float dt, float seconds) => seconds <= 0f ? 1f : 1f - Mathf.Exp(-dt / seconds);

        // Each recording has its own spectrum. The side-on roll is a throaty filtered burst;
        // aligned flight retains a high soft whistle, acceleration hisses, braking exhales.
        AudioClip MakeBed(Layer layer)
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
                    case Layer.Air: samples[i] = 1.35f * low + 0.44f * mid; break;
                    case Layer.Steady:
                        samples[i] = 0.33f * upper + 0.13f * Mathf.Sin(Tau * 617f * t + 2f * Mathf.Sin(Tau * 2f * t));
                        break;
                    case Layer.Roll: samples[i] = 2.1f * (mid - low) + 0.28f * low; break;
                    case Layer.Rise:
                        samples[i] = 0.54f * upper + 0.10f * Mathf.Sin(Tau * 857f * t + 5f * Mathf.Sin(Tau * 3f * t));
                        break;
                    case Layer.Brake: samples[i] = (1.7f * mid - 0.5f * low) * (0.78f + 0.22f * Mathf.Sin(Tau * 19f * t)); break;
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
        AudioClip MakeCue(EventKind kind)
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

        AudioClip SaveClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create("Qiefei " + name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            owned.Add(clip);
            return clip;
        }

        void OnDisable()
        {
            if (!active) return;
            foreach (var bed in beds) bed.Stop();
            System.Array.Clear(gains, 0, gains.Length);
            effects.Stop();
            tracking = false;
        }

        void OnEnable()
        {
            if (!active) return;
            foreach (var bed in beds)
            {
                if (!bed.isPlaying)
                {
                    bed.volume = 0f;
                    bed.Play();
                    if (wasPaused) bed.Pause();
                }
            }
        }

        void OnDestroy()
        {
            // Generated clips are native objects; destroying the component relinquishes them.
            foreach (var source in beds)
                if (source != null) Destroy(source);
            if (effects != null) Destroy(effects);
            foreach (var clip in owned) Destroy(clip);
        }
    }
}
