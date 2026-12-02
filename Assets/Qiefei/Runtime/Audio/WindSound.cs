using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace Qiefei
{
    // Flow: fixed-step frames feed six independent looping sources. One-shot events align
    // impacts and releases without changing the flight simulation or reading the camera.
    [MovedFrom(true, sourceNamespace: "Qiefei", sourceAssembly: "Qiefei.View", sourceClassName: "WindSound")]
    public sealed class WindSound : MonoBehaviour
    {
        [Header("试听与分层增益")]
        [SerializeField, InspectorName("独听声层")] WindLayer solo = WindLayer.All;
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
            public AudioClip For(WindLayer layer) => layer switch
            {
                WindLayer.Air => air, WindLayer.Steady => steady, WindLayer.Roll => roll,
                WindLayer.Rise => rise, WindLayer.Brake => brake, WindLayer.Ground => ground, _ => null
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
        readonly AudioSource[] beds = new AudioSource[6];
        readonly WindClipLibrary fallback = new WindClipLibrary();
        readonly WindSignalMap mix = new WindSignalMap();
        readonly float[] gains = new float[6];
        AudioSource effects;
        float master = 0.8f;
        bool wasPaused, active;

        void Awake()
        {
            // Each instance owns its generated recordings and sources. No scenes, assets or
            // authored mixer groups are required to hear the prototype in a standalone build.
            for (int i = 0; i < beds.Length; i++)
            {
                beds[i] = NewSource(true);
                beds[i].clip = GetLoop((WindLayer)i);
                beds[i].Play();
            }
            effects = NewSource(false);
            // Warm the chosen one-shots during setup so the first bat hit adds no synthesis work.
            for (int i = 0; i < WindClipLibrary.CueCount; i++) GetAction((EventKind)i);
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
                beds[i].volume = Audible((WindLayer)i) ? gains[i] * master : 0f;
            effects.volume = Audible(WindLayer.Actions) ? actions * master : 0f;
        }

        bool Audible(WindLayer channel) => solo == WindLayer.All || solo == channel;

        // Jump: WindClipLibrary owns its fallback clips. Inspector assets are borrowed,
        // and replacing or clearing a slot in Play mode selects its new content on the next step.
        AudioClip GetLoop(WindLayer layer)
        {
            AudioClip asset = loopClips.For(layer);
            return asset != null ? asset : fallback.GetLoop(layer);
        }

        AudioClip GetAction(EventKind kind)
        {
            AudioClip asset = actionClips.For(kind);
            return asset != null ? asset : fallback.GetAction(kind);
        }

        // App forwards ordered events once per fixed step; sampling scalar speed makes a turn
        // at constant speed quiet. Phase changes and clock resets cannot create false surges.
        public void Present(RunFrame f, IReadOnlyList<RunEvent> events, float dt, bool paused)
        {
            if (!active || !isActiveAndEnabled) return;
            if (wasPaused != paused)
            {
                wasPaused = paused;
                mix.ResetTracking();
                foreach (var bed in beds)
                {
                    if (paused) bed.Pause();
                    else bed.UnPause();
                }
                if (paused) effects.Stop();
            }
            if (paused) return;
            effects.volume = Audible(WindLayer.Actions) ? actions * master : 0f;

            if (mix.ClockRestarted(f.Time))
            {
                // A restart discards tails and impulses belonging to the previous attempt.
                effects.Stop();
                System.Array.Clear(gains, 0, gains.Length);
                mix.ResetTracking();
            }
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

            // Flow: sample the committed frame once, then apply the six Inspector levels to its targets.
            mix.Sample(f, impulse, speedToIntensity, speedFilterSeconds);
            float mixTime = Mathf.Clamp(dt, 0f, 0.12f);
            Apply(WindLayer.Air, air, mixTime);
            Apply(WindLayer.Steady, steady, mixTime);
            Apply(WindLayer.Roll, roll, mixTime);
            Apply(WindLayer.Rise, acceleration, mixTime);
            Apply(WindLayer.Brake, braking, mixTime);
            Apply(WindLayer.Ground, ground, mixTime);
        }

        void Apply(WindLayer layer, float level, float dt)
        {
            mix.GetTarget(layer, level, out float gain, out float pitch);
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
            if (layer == WindLayer.Roll && gain > 0f) seconds = rollPulseSeconds;
            gains[index] = Mathf.Lerp(gains[index], gain, WindSignalMap.Response(dt, seconds));
            source.volume = Audible(layer) ? gains[index] * master : 0f;
            source.pitch = pitch;
        }

        void OnDisable()
        {
            if (!active) return;
            foreach (var bed in beds) bed.Stop();
            System.Array.Clear(gains, 0, gains.Length);
            effects.Stop();
            mix.ResetTracking();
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
            fallback.Release();
        }
    }
}
