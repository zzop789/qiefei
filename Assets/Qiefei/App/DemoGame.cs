using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Qiefei
{
    // Flow: scene -> DemoGame -> fixed-step PenguinRun -> ArcticStage / FlightHud / WindSound.
    // World position is never read back from a rendered model.
    public sealed class DemoGame : MonoBehaviour
    {
        [SerializeField] private FlightSettings settings = new FlightSettings();
        private const string BestKey = "qiefei.demo.best.v1";
        private readonly Queue<bool> edges = new Queue<bool>();
        private PenguinRun run;
        private ArcticStage stage;
        private FlightHud hud;
        private WindSound sound;
        private PlayerProof proof;
        private RunFrame previous;
        private float keyboardTilt, best;
        private bool paused, proofMode;
        public RunFrame Frame => run.Frame;
        public bool Paused => paused;
        public event Action<RunFrame, RunEvent> Fact;

        // Scene.isLoaded becomes true after serialized scene objects complete Awake.
        // Start also lets the PhysicsScene see the authored ice/snow box colliders.
        private void Start()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            var course = new SceneCourse(gameObject.scene);
            run = new PenguinRun(course, settings);
            run.Reset();
            previous = run.Frame;
            string proofPath = PlayerProof.OutputDirectory();
            proofMode = !string.IsNullOrWhiteSpace(proofPath);
            best = proofMode ? 0f : PlayerPrefs.GetFloat(BestKey, 0f);
            stage = gameObject.AddComponent<ArcticStage>();
            stage.Initialize(course, settings);
            hud = gameObject.AddComponent<FlightHud>();
            if (!TryGetComponent(out sound)) sound = gameObject.AddComponent<WindSound>();
            hud.PrimaryPressed += Press;
            hud.PrimaryReleased += Release;
            hud.RestartRequested += Restart;
            hud.PauseRequested += TogglePause;
            hud.VolumeChanged += sound.SetVolume;
            sound.SetVolume(hud.Volume);
            stage.Present(previous);
            hud.Present(previous, best, false);
            if (proofMode)
            {
                proof = gameObject.AddComponent<PlayerProof>();
                proof.Begin(this, proofPath);
            }
        }

        private void Update()
        {
            var keyboard = proof != null ? proof.Device : Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) TogglePause();
                if (keyboard.rKey.wasPressedThisFrame) Restart();
                if (keyboard.spaceKey.wasPressedThisFrame) Press();
                if (keyboard.spaceKey.wasReleasedThisFrame) Release();
                keyboardTilt = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                             - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            }
            hud.Present(run.Frame, best, paused);
        }

        private void Press()
        {
            if (paused) return;
            if (Frame.Phase == RunPhase.Finished || Frame.Phase == RunPhase.Miss) Restart();
            edges.Enqueue(true);
        }

        private void Release()
        {
            if (!paused) edges.Enqueue(false);
        }

        // Every restart drops pending input; personal best survives a failed or interrupted attempt.
        private void Restart()
        {
            edges.Clear();
            paused = false;
            run.Reset();
            previous = run.Frame;
            sound.Present(run.Frame, Array.Empty<RunEvent>(), Time.fixedDeltaTime, false);
        }

        private void TogglePause()
        {
            if (Frame.Phase == RunPhase.Ready || Frame.Phase == RunPhase.Finished || Frame.Phase == RunPhase.Miss) return;
            paused = !paused;
            edges.Clear();
            previous = run.Frame;
            sound.Present(run.Frame, Array.Empty<RunEvent>(), Time.fixedDeltaTime, paused);
        }

        private void FixedUpdate()
        {
            if (paused) return;
            var input = new RunInput { Tilt = Mathf.Clamp(keyboardTilt + hud.TouchTilt, -1f, 1f) };
            // Preserve order when a UI press and release arrive during the same render frame.
            if (edges.Count > 0)
            {
                if (edges.Dequeue())
                {
                    input.Pressed = true;
                    if (edges.Count > 0 && !edges.Peek()) { edges.Dequeue(); input.Released = true; }
                }
                else input.Released = true;
            }
            previous = run.Frame;
            run.Step(Time.fixedDeltaTime, input);
            var frame = run.Frame;
            if (proof != null) proof.RecordStep(previous, input, frame, Time.fixedDeltaTime);
            sound.Present(frame, run.Events, Time.fixedDeltaTime, false);
            foreach (var entry in run.Events) Fact?.Invoke(frame, entry);
            if (frame.Phase == RunPhase.Finished && previous.Phase != RunPhase.Finished && frame.Distance > best)
            {
                best = frame.Distance;
                if (!proofMode) { PlayerPrefs.SetFloat(BestKey, best); PlayerPrefs.Save(); }
            }
        }

        private void LateUpdate()
        {
            var f = run.Frame;
            // Only interpolate visuals. Score, hit tests and transitions consume committed steps.
            if (!paused && previous.Phase == f.Phase && previous.HolderIndex == f.HolderIndex)
            {
                float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
                f.X = Mathf.Lerp(previous.X, f.X, t);
                f.Y = Mathf.Lerp(previous.Y, f.Y, t);
                f.Time = Mathf.Lerp(previous.Time, f.Time, t);
                f.Angle = Mathf.LerpAngle(previous.Angle * Mathf.Rad2Deg, f.Angle * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
            }
            stage.Present(f);
        }
    }
}
