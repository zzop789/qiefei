using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Qiefei
{
    // Scene composition root. Frame and Fact are the read-only boundary for effects and packaged replay checks.
    public sealed class DemoGame : MonoBehaviour
    {
        [SerializeField, Tooltip("开启后使用此组件的飞行参数，下一局生效。默认使用数值工作台。")] bool useSceneFlight;
        [SerializeField] private FlightSettings settings = new FlightSettings();
        [SerializeField, InspectorName("练习锁种")] bool lockSeed;
        [SerializeField, InspectorName("练习种子")] int practiceSeed = 73;
        readonly FlightSettings activeFlight = new FlightSettings();
        SceneCourse course;
        int nextSeed = Guid.NewGuid().GetHashCode();
        public int Seed { get; private set; }
        public string Revision { get; private set; }
        RoundTuning practiceDraft;
        CameraZoomTuning activeZoom;
        // Flow: accepted settings + previous settlement -> the stage, HUD and wind for one round.
        LastStopStore stops;
        SnowTuning activeSnow;
        float nextTestStop;
        string draftHash;

        // The editor can audition a validated candidate in the same seeded layout without writing the CSV.
        public void Audition(RoundTuning candidate, string hash, float testStop = 0f)
        {
            if (round == null) return;
            practiceSeed = Seed;
            lockSeed = true;
            practiceDraft = candidate;
            draftHash = hash;
            nextTestStop = testStop;
            round.Restart();
        }
        readonly KeyboardRunInput keyboard = new KeyboardRunInput();
        readonly RunFrameInterpolation displayClock = new RunFrameInterpolation();
        RunFlow round;
        BestDistanceStore record;
        RecentRounds recent;
        ArcticStage stage;
        FlightHud hud;
        WindSound sound;
        PlayerProof proof;

        public bool HasFrame => round != null;
        public RunFrame Frame => round.Frame;
        public FlightCameraPose CameraPose => stage.CameraPose;
        public bool Paused => round.Paused;
        public event Action<RunFrame, RunEvent> Fact;

        // Wait until scene load completes so the physical course can discover its authored material strips.
        private void Start()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            course = new SceneCourse(gameObject.scene);
            if (!TryGetComponent(out sound)) sound = gameObject.AddComponent<WindSound>();
            string[] args = Environment.GetCommandLineArgs();
            string proofPath = PlayerProof.OutputDirectory();
            bool proofMode = !string.IsNullOrWhiteSpace(proofPath);
            int flag = Array.IndexOf(args, "-qiefei-seed");
            if (flag >= 0 && flag + 1 < args.Length && int.TryParse(args[flag + 1], out int supplied))
            { practiceSeed = supplied; lockSeed = true; }
            else if (proofMode)
            {
                // The v3 acceptance fixture exercises all four handoffs. Normal rounds never use this seed override.
                practiceSeed = Array.IndexOf(args, "-qiefei-all-relays") >= 0 ? 120 : 13;
                lockSeed = true;
            }
            // Both batch checks and editor Play Mode use an isolated, in-memory previous stop.
            stops = new LastStopStore(!proofMode && !Application.isEditor);
            if (proofMode) nextTestStop = PlayerProof.TestStop(args);
            BeginLayout();
            round = new RunFlow(course, activeFlight);
            round.StartingRound += BeginLayout;
            record = new BestDistanceStore(!proofMode);
            // Session-only in the editor. Automated playback never enters the player's window.
            if (!proofMode) recent = new RecentRounds(!Application.isEditor);

            stage = gameObject.AddComponent<ArcticStage>();
            stage.Initialize(course, activeFlight);
            BeginStage();
            Fact += stage.OnRunFact;
            hud = gameObject.AddComponent<FlightHud>();
            hud.Forecast = stage.Forecast;
            PublishRecent();
            hud.SeedModeChanged += ToggleSeed;
            hud.SetCourse(Seed, lockSeed);

            // Both keyboard and pointer input reach the same lifecycle and edge buffer.
            hud.PrimaryPressed += round.Press;
            hud.PrimaryReleased += round.Release;
            hud.RestartRequested += round.Restart;
            hud.PauseRequested += round.TogglePause;
            hud.VolumeChanged += sound.SetVolume;
            round.PresentationReset += ResetPresentation;
            sound.SetVolume(hud.Volume);
            stage.Present(round.Frame);
            hud.Present(round.Frame, record.Best, false);
            if (proofMode)
            {
                proof = gameObject.AddComponent<PlayerProof>();
                proof.Begin(this, proofPath);
            }
        }

        // Stage creation is deferred until after the first snapshot has been selected.
        void BeginStage()
        {
            stage.BeginCameraRound(activeZoom);
            stage.BeginSnowRound(activeSnow, stops.Target, activeFlight.PivotUp);
        }

        // A retry changes layout and configuration together, before Rules resets its pivot.
        void BeginLayout()
        {
            var catalog = TuningCatalog.Load();
            var profile = practiceDraft ?? catalog.OpenRound();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(useSceneFlight && practiceDraft == null ? settings : profile.Flight), activeFlight);
            Revision = practiceDraft != null ? draftHash : catalog.Revision;
            Seed = lockSeed ? practiceSeed : unchecked(++nextSeed);
            course.BeginRound(new ArcticCourse(Seed, profile));
            activeZoom = profile.Camera;
            activeSnow = profile.Snow;
            stops.Begin(activeFlight.PivotUp, nextTestStop);
            nextTestStop = 0f;
            if (stage != null) BeginStage();
            // Normalize the legacy wind curve once per trial so a fast cruise does not pin the bus.
            sound.ApplyTuning(profile.Gains, activeFlight.MaximumLaunchSpeed, activeSnow);
            if (hud != null) hud.SetCourse(Seed, lockSeed);
        }

        void ToggleSeed()
        {
            lockSeed = !lockSeed;
            if (round.Paused)
            {
                recent?.ExcludeAttempt();
                stops.ExcludeAttempt();
            }
            if (lockSeed) practiceSeed = Seed;
            else practiceDraft = null;
            hud.SetCourse(Seed, lockSeed);
        }

        private void Update()
        {
            var device = proof != null ? proof.Device : Keyboard.current;
            keyboard.Poll(device, round);
            if (sound.ComicEnabled && device != null && device.f8Key.wasPressedThisFrame)
                sound.SetComicMuted(!sound.ComicMuted);
            hud.Present(round.Frame, record.Best, round.Paused);
        }

        // Flow: committed snapshot -> proof recorder -> sound -> event observers -> best-distance storage.
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (!round.Step(dt, keyboard.Tilt + hud.TouchTilt, out var input)) return;
            var frame = round.Frame;
            stage.ObserveCamera(frame);
            if (proof != null) proof.RecordStep(round.Previous, input, frame, dt);
            sound.Present(frame, round.Events, dt, false);
            foreach (var fact in round.Events) Fact?.Invoke(frame, fact);
            if (practiceDraft == null) record.RecordFinish(round.Previous, frame);
            // A miss belongs to recent statistics but has no snow print. The two stores decide independently.
            bool regular = !lockSeed && practiceDraft == null;
            stops.Observe(round.Previous, frame, regular);
            if (recent != null && recent.Observe(round.Previous, frame, regular))
                PublishRecent();
        }

        // No access to persistence from the HUD. The view receives a summary only at load or settlement.
        void PublishRecent()
        {
            if (recent != null) hud.SetRecent(recent.Count, recent.MedianMetres, recent.MedianSeconds);
        }

        private void LateUpdate()
        {
            float fraction = (Time.time - Time.fixedTime) / Time.fixedDeltaTime;
            var display = displayClock.Sample(round.Previous, round.Frame, round.Paused, fraction);
            stage.Present(display);
            if (proof != null) proof.RecordView(display, stage.CameraPose);
            hud.ScoreOffsetPixels = stage.ScoreOffsetPixels;
            hud.BatterScreenPoint = stage.BatterScreenPoint;
            hud.PenguinScreenX = stage.PenguinScreenX;
            // Keep distances, the crossing fade and the 3D print on the same paused/interpolated clock.
            hud.Snow = stage.Snow;
            hud.SettledMetres = activeSnow.TrackEnabled > 0 ? stops.SettledMetres : 0;
        }

        private void ResetPresentation()
        {
            sound.Present(round.Frame, Array.Empty<RunEvent>(), Time.fixedDeltaTime, round.Paused);
        }

        private void OnDestroy()
        {
            if (round == null) return;
            round.StartingRound -= BeginLayout;
            round.PresentationReset -= ResetPresentation;
            if (stage != null) Fact -= stage.OnRunFact;
            if (hud == null) return;
            hud.SeedModeChanged -= ToggleSeed;
            hud.PrimaryPressed -= round.Press;
            hud.PrimaryReleased -= round.Release;
            hud.RestartRequested -= round.Restart;
            hud.PauseRequested -= round.TogglePause;
            if (sound != null) hud.VolumeChanged -= sound.SetVolume;
        }
    }
}
