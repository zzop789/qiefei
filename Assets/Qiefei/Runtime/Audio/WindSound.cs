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

        [Header("声层衔接")]
        [SerializeField, InspectorName("风与雪交叠（秒）"), Range(.05f, .42f)]
        [Tooltip("离开稳飞或滑行时旧声层的衰减时间常数。新声层同时按原有渐入速度接上。")]
        float tailSeconds = .19f;
        [SerializeField, InspectorName("音高过渡（秒）"), Range(.01f, .25f)] float pitchSeconds = .092f;
        [SerializeField, InspectorName("接触让位（秒）"), Range(.01f, .1f)] float duckAttackSeconds = .038f;
        [SerializeField, InspectorName("暂停与恢复淡化（秒）"), Range(.03f, .25f)] float pauseSeconds = .085f;
        [SerializeField, InspectorName("触雪响度"), Range(0, 1)] float landingGain = .94f;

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
        readonly WindVoice[] voices = new WindVoice[WindClipLibrary.LoopCount];
        AudioSource effects, comic, music;
        float musicLevel, musicFade;
        AudioClip comicClip;
        [SerializeField, Range(0f, 1f)] float comicGain = 0.38f;
        [SerializeField] bool muteComic;
        [SerializeField, Range(0f, 1f)] float impactDuckDepth = 0.42f;
        [SerializeField, Min(0.01f)] float duckRecoverySeconds = 0.13f;
        WindContact contact;
        WindFader fader;
        bool suspended;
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
            fader = default;
            active = true;
            if (comicRequested) EnableComicLayer();
            ApplyLevels();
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
            voices[WindClipLibrary.Slot(WindLayer.Skim)] = default;
            air = Mathf.Clamp01(levels[0]);
            steady = Mathf.Clamp01(levels[1]);
            roll = Mathf.Clamp01(levels[2]);
            acceleration = Mathf.Clamp01(levels[3]);
            braking = Mathf.Clamp01(levels[4]);
            ground = Mathf.Clamp01(levels[5]);
            actions = Mathf.Clamp01(levels[6]);
            ApplyLevels();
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
            ApplyLevels();
        }

        public bool ComicEnabled => comicRequested;
        public bool ComicMuted => muteComic;
        public void SetComicMuted(bool value)
        {
            muteComic = value;
            ApplyLevels();
        }

        // Scene components have no guaranteed Awake order. Store the setting even if App calls
        // first, then apply it after our sources exist. Independent gains survive a mute/unmute.
        public void SetVolume(float amount)
        {
            master = Mathf.Clamp01(amount);
            ApplyLevels();
        }

        void ApplyLevels()
        {
            if (!active) return;
            float volume = fader.Output * master;
            for (int i = 0; i < beds.Length; i++)
                beds[i].volume = Audible(WindClipLibrary.Layer(i)) ? voices[i].Gain * volume * (1 - contact.Duck) : 0f;
            effects.volume = Audible(WindLayer.Actions) ? actions * volume : 0f;
            if (comic != null) comic.volume = Audible(WindLayer.Comic) && !muteComic ? volume * comicGain : 0f;
            ApplyMusicVolume();
        }

        void Update()
        {
            if (!active || !fader.Step(wasPaused, Time.unscaledDeltaTime, pauseSeconds)) return;
            ApplyLevels();
            if (!wasPaused || !fader.Silent || suspended) return;
            // Wait for silence before parking the loops. A rapid pause/resume reverses the same ramp.
            foreach (var bed in beds) bed.Pause();
            effects.Stop();
            if (comic != null) comic.Stop();
            suspended = true;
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
                if (!paused && suspended)
                {
                    foreach (var bed in beds) bed.UnPause();
                    suspended = false;
                }
                if (music != null)
                {
                    if (paused) music.Pause();
                    else music.UnPause();
                }
            }
            if (paused) return;
            // 只在进入场景时淡入。重开、蓄力、触球和接力都不改音乐的进度、增益或音高。
            if (music != null) musicFade = Mathf.MoveTowards(musicFade, 1f, dt * 1.5f);

            if (mix.ClockRestarted(f.Time))
            {
                // Retry discards the previous attempt, including its contact and fade state.
                effects.Stop();
                if (comic != null) comic.Stop();
                contact = default;
                fader = default;
                System.Array.Clear(voices, 0, voices.Length);
                mix.ResetTracking();
            }
            bool impulse = false;
            if (events != null)
            {
                for (int i = 0; i < events.Count; i++)
                {
                    RunEvent cue = events[i];
                    if (cue.Kind == EventKind.Hit || cue.Kind == EventKind.Release) impulse = true;
                    contact.Trigger(cue.Kind, cue.Strength, impactDuckDepth);
                    if (comic != null && !muteComic && master > 0 && Audible(WindLayer.Comic) &&
                        (cue.Kind == EventKind.Hit || cue.Kind == EventKind.Release))
                        comic.PlayOneShot(comicClip);
                    if (master > 0 && actions > 0 && Audible(WindLayer.Actions))
                    {
                        float strength01 = Mathf.Clamp01(cue.Strength);
                        float gain = Mathf.Clamp01(impactToGain.Evaluate(strength01));
                        // 冲刺不压低原有风声，不播挥棒或搞笑敲击。
                        if (cue.Kind == EventKind.SnowBurst) gain *= rushGain;
                        if (cue.Kind == EventKind.Land) gain *= landingGain * contact.TouchLevel;
                        if (gain > 0) effects.PlayOneShot(GetAction(cue.Kind), gain);
                    }
                }
            }

            // Flow: sample the same committed frame for high wind, the low pass and actual sliding.
            mix.Sample(f, impulse, speedToIntensity, speedFilterSeconds, speedScale, snow, rushGain);
            float mixTime = Mathf.Clamp(dt, 0f, 0.12f);
            contact.Step(f, mixTime, duckAttackSeconds, duckRecoverySeconds);
            Apply(WindLayer.Air, air, mixTime);
            Apply(WindLayer.Steady, steady, mixTime);
            Apply(WindLayer.Roll, roll, mixTime);
            Apply(WindLayer.Rise, acceleration, mixTime);
            Apply(WindLayer.Brake, braking, mixTime);
            Apply(WindLayer.Ground, ground, mixTime);
            Apply(WindLayer.Skim, snow.SkimGain, mixTime);
            ApplyLevels();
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
            ref WindVoice voice = ref voices[index];
            float seconds = gain > voice.Gain ? attackSeconds : releaseSeconds;
            // Keep roll pulses legible. Only the broad textures overlap into the next surface.
            if (layer == WindLayer.Roll && gain > 0f) seconds = rollPulseSeconds;
            if (gain <= 0 && (layer == WindLayer.Air || layer == WindLayer.Steady || layer == WindLayer.Ground))
                seconds = Mathf.Max(releaseSeconds, tailSeconds);
            if (layer == WindLayer.Skim)
                seconds = gain > 0 ? snow.SkimResponseSeconds : Mathf.Clamp(snow.SkimResponseSeconds, .08f, .12f);
            voice.Step(gain, pitch, dt, seconds, pitchSeconds);
            if (voice.Pitch > 0) source.pitch = voice.Pitch;
        }

        void OnDisable()
        {
            if (!active) return;
            foreach (var bed in beds) bed.Stop();
            if (music != null) music.Stop();
            System.Array.Clear(voices, 0, voices.Length);
            effects.Stop();
            if (comic != null) comic.Stop();
            contact = default;
            fader = default;
            suspended = false;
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
                    if (wasPaused) { bed.Pause(); suspended = true; }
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
