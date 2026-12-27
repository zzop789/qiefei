using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace Qiefei
{
    // Flow: fixed-step frames feed independent looping sources. One-shot events align
    // impacts and releases without changing the flight simulation or reading the camera.
    [MovedFrom(true, sourceNamespace: "Qiefei", sourceAssembly: "Qiefei.View", sourceClassName: "WindSound")]
    public sealed class WindSound : MonoBehaviour
    {
        [Header("试听与分层增益")]
        [SerializeField, InspectorName("独听声层")] WindLayer solo = WindLayer.All;
        [SerializeField, Range(0f, 1f)] float air = 0.42f, steady = 0.24f, roll = 0.54f;
        [SerializeField, Range(0f, 1f)] float acceleration = 0.30f, braking = 0.37f, ground = 0.32f;
        [SerializeField, Range(0f, 1f)] float actions = 0.75f;

        float speedScale = 1f;
        // Proximity has its own level and time constant in the workbench. It does not change the ground bus gain.
        SnowTuning snow = new SnowTuning();

        [Header("响应曲线与时间（秒）")]
        [SerializeField, Tooltip("横轴为参考空速（28 对应本局最大离棒速度），纵轴为相对强度（0–1）。")]
        AnimationCurve speedToIntensity = AnimationCurve.Linear(0.4f, 0f, 28f, 1f);
        [SerializeField, Tooltip("横轴为动作强度（0–1），纵轴为该动作的音量倍率（0–1）。")]
        AnimationCurve impactToGain = AnimationCurve.Linear(0f, 0.45f, 1f, 1f);
        [SerializeField, Min(0f)] float attackSeconds = 0.08f, releaseSeconds = 0.12f, rollPulseSeconds = 0.03f;
        [SerializeField, Min(0f)] float speedFilterSeconds = 0.125f;

        // Named slots avoid relying on a designer remembering the order of a clip array.
        [System.Serializable] sealed class LoopClips
        {
            public AudioClip air = null, steady = null, roll = null, rise = null, brake = null, ground = null;
            [InspectorName("掠雪声")] public AudioClip skim = null;
            public AudioClip For(WindLayer layer) => layer switch
            {
                WindLayer.Air => air, WindLayer.Steady => steady, WindLayer.Roll => roll,
                WindLayer.Rise => rise, WindLayer.Brake => brake, WindLayer.Ground => ground,
                WindLayer.Skim => skim, _ => null
            };
        }

        [System.Serializable] sealed class ActionClips
        {
            public AudioClip swing = null, hit = null, miss = null, land = null, catchSound = null, release = null, finish = null;
            // The shared action bus owns all three cues. Muting the optional comic bus leaves them audible.
            public AudioClip stuntReady = null, wingFlap = null, bellyHop = null;
            // 单次气爆单独可替换，和持续风层走不同的总线。
            public AudioClip snowBurst = null;
            public AudioClip For(EventKind kind) => kind switch
            {
                EventKind.Swing => swing, EventKind.Hit => hit, EventKind.Miss => miss,
                EventKind.Land => land, EventKind.Catch => catchSound, EventKind.Release => release,
                EventKind.Finish => finish, EventKind.StuntReady => stuntReady,
                EventKind.WingFlap => wingFlap, EventKind.BellyHop => bellyHop,
                EventKind.SnowBurst => snowBurst, _ => null
            };
        }

        [Header("素材替换（留空使用随包的实录剪辑）")]
        [SerializeField] LoopClips loopClips = new LoopClips();
        [SerializeField] ActionClips actionClips = new ActionClips();
        readonly AudioSource[] beds = new AudioSource[WindClipLibrary.LoopCount];
        WindClipLibrary library;
        readonly WindSignalMap mix = new WindSignalMap();
        readonly float[] gains = new float[WindClipLibrary.LoopCount];
        AudioSource effects, comic, music;
        float musicLevel, musicFade;
        AudioClip comicClip;
        [SerializeField, Range(0f, 1f)] float comicGain = 0.38f;
        [SerializeField] bool muteComic;
        [SerializeField, Range(0f, 1f)] float impactDuckDepth = 0.42f;
        [SerializeField, Min(0.01f)] float duckRecoverySeconds = 0.13f;
        float duck;
        bool comicRequested;
        float master = 0.8f;
        float rushGain = 1f;
        bool wasPaused, active;

        void Awake()
        {
            library = new WindClipLibrary();
            for (int i = 0; i < beds.Length; i++)
            {
                WindLayer layer = WindClipLibrary.Layer(i);
                string bus = layer == WindLayer.Skim || layer == WindLayer.Ground ? "Ground" : i < 2 ? "Wind" : "Motion";
                beds[i] = NewSource(true, bus);
                beds[i].clip = GetLoop(layer);
                beds[i].Play();
            }
            effects = NewSource(false, "Contact");
            // Warm the chosen one-shots during setup so the first bat hit adds no synthesis work.
            for (int i = 0; i < WindClipLibrary.CueCount; i++) GetAction((EventKind)i);
            active = true;
            if (comicRequested) EnableComicLayer();
            SetVolume(master);
        }

        AudioSource NewSource(bool loop, string bus)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.outputAudioMixerGroup = library.Bus(bus);
            source.volume = 0f;
            return source;
        }

        // Called by the round composition root after a complete tuning-table snapshot is loaded.
        public void ApplyTuning(float[] levels, float launchReference = 28f, SnowTuning proximity = null,
            ChaseTuning chase = null)
        {
            if (levels == null || levels.Length != 7) throw new System.ArgumentException("Expected seven audio gains.");
            // Retain the designer's speed curve while giving high-speed rounds the same dynamic range.
            speedScale = 28f / Mathf.Max(1f, launchReference);
            snow = proximity ?? new SnowTuning();
            rushGain = chase?.RushGain ?? 1f;
            gains[WindClipLibrary.Slot(WindLayer.Skim)] = 0f;
            air = Mathf.Clamp01(levels[0]);
            steady = Mathf.Clamp01(levels[1]);
            roll = Mathf.Clamp01(levels[2]);
            acceleration = Mathf.Clamp01(levels[3]);
            braking = Mathf.Clamp01(levels[4]);
            ground = Mathf.Clamp01(levels[5]);
            actions = Mathf.Clamp01(levels[6]);
            SetVolume(master);
        }

        // Scene lifetime only. The listening room creates its own WindSound for wind-only tests.
        public void PlayMusic(AudioClip clip, float level)
        {
            if (music == null) music = NewSource(true, "Music");
            if (music.clip != clip)
            {
                music.clip = clip;
                StartMusic();
            }
            SetMusicVolume(level);
        }

        void StartMusic()
        {
            musicFade = 0f;
            music.volume = 0f;
            music.Play();
            if (wasPaused) music.Pause();
        }

        public void SetMusicVolume(float amount)
        {
            musicLevel = Mathf.Clamp01(amount);
            ApplyMusicVolume();
        }

        void ApplyMusicVolume()
        {
            if (music != null)
                music.volume = Audible(WindLayer.Music) ? master * musicLevel * musicFade : 0f;
        }

        // The funny presentation opts in; the independent Comic bus can be muted during play.
        public void EnableComicLayer()
        {
            comicRequested = true;
            if (!active || comic != null) return;
            comicClip = library.GetComic();
            comic = NewSource(false, "Comic");
            SetVolume(master);
        }

        public bool ComicEnabled => comicRequested;
        public bool ComicMuted => muteComic;
        public void SetComicMuted(bool value)
        {
            muteComic = value;
            SetVolume(master);
        }

        // Scene components have no guaranteed Awake order. Store the setting even if App calls
        // first, then apply it after our sources exist. Independent gains survive a mute/unmute.
        public void SetVolume(float amount)
        {
            master = Mathf.Clamp01(amount);
            if (!active) return;
            for (int i = 0; i < beds.Length; i++)
                beds[i].volume = Audible(WindClipLibrary.Layer(i)) ? gains[i] * master * (1f - duck) : 0f;
            effects.volume = Audible(WindLayer.Actions) ? actions * master : 0f;
            if (comic != null) comic.volume = Audible(WindLayer.Comic) && !muteComic ? master * comicGain : 0f;
            ApplyMusicVolume();
        }

        bool Audible(WindLayer channel) => solo == WindLayer.All || solo == channel;

        // Inspector overrides take priority over the recordings in the shared library.
        AudioClip GetLoop(WindLayer layer)
        {
            AudioClip asset = loopClips.For(layer);
            return asset != null ? asset : library.GetLoop(layer);
        }

        AudioClip GetAction(EventKind kind)
        {
            AudioClip asset = actionClips.For(kind);
            return asset != null ? asset : library.GetAction(kind);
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
                if (music != null)
                {
                    if (paused) music.Pause();
                    else music.UnPause();
                }
                if (paused) { effects.Stop(); if (comic != null) comic.Stop(); }
            }
            if (paused) return;
            // 只在进入场景时淡入。重开、蓄力、触球和接力都不改音乐的进度、增益或音高。
            if (music != null) musicFade = Mathf.MoveTowards(musicFade, 1f, dt * 1.5f);
            SetVolume(master);
            duck *= 1f - WindSignalMap.Response(dt, duckRecoverySeconds);

            if (mix.ClockRestarted(f.Time))
            {
                // A restart discards tails and impulses belonging to the previous attempt.
                effects.Stop();
                if (comic != null) comic.Stop();
                duck = 0f;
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
                    if (cue.Kind == EventKind.Hit || cue.Kind == EventKind.Catch || cue.Kind == EventKind.Land)
                        duck = Mathf.Max(duck, impactDuckDepth * Mathf.Clamp01(cue.Strength));
                    if (comic != null && comic.volume > 0f && (cue.Kind == EventKind.Hit || cue.Kind == EventKind.Release))
                        comic.PlayOneShot(comicClip);
                    if (effects.volume > 0f)
                    {
                        float strength01 = Mathf.Clamp01(cue.Strength);
                        float gain = Mathf.Clamp01(impactToGain.Evaluate(strength01));
                        // 冲刺不压低原有风声，不播挥棒或搞笑敲击。
                        if (cue.Kind == EventKind.SnowBurst) gain *= rushGain;
                        if (gain > 0) effects.PlayOneShot(GetAction(cue.Kind), gain);
                    }
                }
            }

            // Flow: sample the same committed frame for high wind, the low pass and actual sliding.
            mix.Sample(f, impulse, speedToIntensity, speedFilterSeconds, speedScale, snow, rushGain);
            float mixTime = Mathf.Clamp(dt, 0f, 0.12f);
            Apply(WindLayer.Air, air, mixTime);
            Apply(WindLayer.Steady, steady, mixTime);
            Apply(WindLayer.Roll, roll, mixTime);
            Apply(WindLayer.Rise, acceleration, mixTime);
            Apply(WindLayer.Brake, braking, mixTime);
            Apply(WindLayer.Ground, ground, mixTime);
            Apply(WindLayer.Skim, snow.SkimGain, mixTime);
        }

        void Apply(WindLayer layer, float level, float dt)
        {
            mix.GetTarget(layer, level, out float gain, out float pitch);
            int index = WindClipLibrary.Slot(layer);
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
            // End the air texture promptly on contact even with a very long designer-selected fade.
            if (layer == WindLayer.Skim)
                seconds = gain > 0 ? snow.SkimResponseSeconds : Mathf.Min(.055f, snow.SkimResponseSeconds);
            gains[index] = Mathf.Lerp(gains[index], gain, WindSignalMap.Response(dt, seconds));
            source.volume = Audible(layer) ? gains[index] * master * (1f - duck) : 0f;
            source.pitch = pitch;
        }

        void OnDisable()
        {
            if (!active) return;
            foreach (var bed in beds) bed.Stop();
            if (music != null) music.Stop();
            System.Array.Clear(gains, 0, gains.Length);
            effects.Stop();
            if (comic != null) comic.Stop();
            duck = 0f;
            mix.ResetTracking();
        }

        void OnEnable()
        {
            if (!active) return;
            if (music != null) StartMusic();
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
            // Imported clips and buses are owned by the asset database; this instance owns sources.
            foreach (var source in beds)
                if (source != null) Destroy(source);
            if (effects != null) Destroy(effects);
            if (comic != null) Destroy(comic);
            if (music != null) Destroy(music);
        }
    }
}
