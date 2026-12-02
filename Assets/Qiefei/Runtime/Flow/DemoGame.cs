using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Qiefei
{
    // Scene composition root. Frame and Fact are the read-only boundary for effects and packaged replay checks.
    public sealed class DemoGame : MonoBehaviour
    {
        [SerializeField] private FlightSettings settings = new FlightSettings();
        readonly KeyboardRunInput keyboard = new KeyboardRunInput();
        RunFlow round;
        BestDistanceStore record;
        ArcticStage stage;
        FlightHud hud;
        WindSound sound;
        PlayerProof proof;

        public RunFrame Frame => round.Frame;
        public bool Paused => round.Paused;
        public event Action<RunFrame, RunEvent> Fact;

        // Wait until scene load completes so the physical course can discover its authored material strips.
        private void Start()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            var course = new SceneCourse(gameObject.scene);
            round = new RunFlow(course, settings);
            string proofPath = PlayerProof.OutputDirectory();
            bool proofMode = !string.IsNullOrWhiteSpace(proofPath);
            record = new BestDistanceStore(!proofMode);

            stage = gameObject.AddComponent<ArcticStage>();
            stage.Initialize(course, settings);
            hud = gameObject.AddComponent<FlightHud>();
            if (!TryGetComponent(out sound)) sound = gameObject.AddComponent<WindSound>();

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

        private void Update()
        {
            keyboard.Poll(proof != null ? proof.Device : Keyboard.current, round);
            hud.Present(round.Frame, record.Best, round.Paused);
        }

        // Flow: committed snapshot -> proof recorder -> sound -> event observers -> best-distance storage.
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (!round.Step(dt, keyboard.Tilt + hud.TouchTilt, out var input)) return;
            var frame = round.Frame;
            if (proof != null) proof.RecordStep(round.Previous, input, frame, dt);
            sound.Present(frame, round.Events, dt, false);
            foreach (var fact in round.Events) Fact?.Invoke(frame, fact);
            record.RecordFinish(round.Previous, frame);
        }

        private void LateUpdate()
        {
            float fraction = (Time.time - Time.fixedTime) / Time.fixedDeltaTime;
            stage.Present(RunFrameInterpolation.Sample(round.Previous, round.Frame, round.Paused, fraction));
        }

        private void ResetPresentation()
        {
            sound.Present(round.Frame, Array.Empty<RunEvent>(), Time.fixedDeltaTime, round.Paused);
        }

        private void OnDestroy()
        {
            if (round == null) return;
            round.PresentationReset -= ResetPresentation;
            if (hud == null) return;
            hud.PrimaryPressed -= round.Press;
            hud.PrimaryReleased -= round.Release;
            hud.RestartRequested -= round.Restart;
            hud.PauseRequested -= round.TogglePause;
            if (sound != null) hud.VolumeChanged -= sound.SetVolume;
        }
    }
}
