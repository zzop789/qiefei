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
    public sealed partial class PlayerProof : MonoBehaviour
    {
        private DemoGame game;
        private Camera filmCamera;
        private string directory;
        private readonly List<string> facts = new List<string>();
        private readonly HashSet<AnimalKind> animals = new HashSet<AnimalKind>();
        private readonly HashSet<string> captures = new HashSet<string>();
        private Keyboard keys;
        private ProofSoundtrack soundtrack;
        private int filmFrames;

        // Keep the normal proof lightweight. Only an explicit recording writes per-frame media.
        bool StartRecording()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-qiefei-record") < 0) return true;
            try { soundtrack = new ProofSoundtrack(directory); return true; }
            catch (Exception e) { Fail("Audio capture could not start: " + e.Message); return false; }
        }

        void CaptureMedia()
        {
            if (soundtrack != null && !soundtrack.Capture())
            {
                Fail("Unity did not render audio for frame " + filmFrames);
                return;
            }
            SaveFrame($"frame-{filmFrames:00000}");
            filmFrames++;
        }

        void EndRecording()
        {
            soundtrack?.Dispose();
            soundtrack = null;
        }
        public Keyboard Device => keys;
        private readonly List<string> steps = new List<string>(1100);
        private readonly List<string> cameraFrames = new List<string>(1100);
        private int nonNeutralTiltSteps, chargedTicks;
        private bool hit, finished, failed, relayReleased;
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
            filmCamera = Camera.main;
            // The replay clock is fixed at 50 Hz. Remove display throttling only in proof builds' runs.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            directory = folder;
            Directory.CreateDirectory(folder);
            game.Fact += Record;
            // Use the regular keyboard adapter with a dedicated device during an automated run.
            // A letter typed into a different foreground app must not steer the replay.
            keys = InputSystem.AddDevice<Keyboard>("QiefeiReplayKeyboard");
            var args = Environment.GetCommandLineArgs();
            // 同一输入的混音对照。仅隔离回放可用，不改变风层、动作或物理采样。
            if (Array.IndexOf(args, "-qiefei-no-music") >= 0)
                host.GetComponent<FlightHud>().SetMusicVolume(0f);
            // Jump: 只在 -qiefei-check 隔离回放内采集追逐过程，普通玩家仍用真实输入。
            int pursuit = Array.IndexOf(args, "-qiefei-chase");
            if (pursuit >= 0)
            {
                if (pursuit+1 >= args.Length || !int.TryParse(args[pursuit+1], out int limit) || limit < 150 || limit > 30000)
                    Fail("Choose 150–30000 capture ticks for -qiefei-chase.");
                else StartCoroutine(ExerciseChase(limit));
                return;
            }
            // Jump: StuntProof drives the ordinary keyboard and only observes committed gameplay.
            int stunt = Array.IndexOf(args, "-qiefei-stunt");
            if (stunt >= 0)
            {
                StartCoroutine(ExerciseStunt(stunt + 1 < args.Length ? args[stunt + 1] : ""));
                return;
            }
            if (Array.IndexOf(args, "-qiefei-optics") >= 0)
            {
                StartCoroutine(Optics());
                return;
            }
            if (Array.IndexOf(args, "-qiefei-cruise") >= 0)
            {
                StartCoroutine(Cruise());
                return;
            }
            int strike = Array.IndexOf(args, "-qiefei-strike");
            if (strike >= 0)
            {
                if (strike + 1 >= args.Length || !int.TryParse(args[strike + 1], out int ticks) || ticks < 1 || ticks > 600)
                {
                    Fail("Choose a Space hold of 1 to 600 ticks for -qiefei-strike.");
                    return;
                }
                StartCoroutine(Film(ticks, true));
                return;
            }
            if (Array.IndexOf(args, "-qiefei-film") >= 0)
            {
                if (game.Seed != 13) { Fail("The film expects -qiefei-seed 13."); return; }
                StartCoroutine(Film(208, false));
                return;
            }
            int aim = Array.IndexOf(args, "-qiefei-aim");
            if (aim >= 0)
            {
                if (aim + 1 >= args.Length || (args[aim + 1] != "tap" && args[aim + 1] != "hold") || game.Seed != 13)
                {
                    Fail("Aim comparison expects -qiefei-seed 13 -qiefei-aim tap|hold.");
                    return;
                }
                StartCoroutine(ExerciseAim(args[aim + 1] == "tap"));
                return;
            }
            StartCoroutine(Exercise());
        }

        private void OnDestroy()
        {
            EndRecording();
            if (game != null) game.Fact -= Record;
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
        }

        // Each row is the input actually consumed by one fixed step and the resulting committed pose.
        // Keep the latest attempt, so waiting at the title and the early miss cannot shift trace rows.
        public void RecordStep(RunFrame before, RunInput input, RunFrame after, float dt)
        {
            if (before.Phase == RunPhase.Ready && input.Pressed)
            {
                steps.Clear();
                stuntSteps.Clear();
                stuntSteps.Add("step,points,turns,fraction,available,flaps,hops,spent,needTilt,lock,holder,kind");
                cameraFrames.Clear();
                cameraFrames.Add("time,phase,centerX,centerY,halfHeight,zoom,filteredAcceleration,x,y,fieldOfView,focusDistance,horizonNear,horizonFar,pivotY,pivotX,pivotScale,ridgeScale,iceScale,swingWeight,visibleWidth,speed");
                File.WriteAllText(Path.Combine(directory, "course.txt"), $"seed={game.Seed}\ngenerator={ArcticCourse.GeneratorVersion}\nconfig={game.Revision}\n");
                steps.Add("step,dt,press,release,tilt,phase,x,y,vx,vy,angle,omega,distance,attack,inputAlpha,alignmentAlpha,dampingAlpha,drag,area,gravityFree,charge,returning,swingDelay,swing,exitSpeed,exitDegrees,phaseTime,time,shotTime,fallTime,lineDegrees");
                nonNeutralTiltSteps = chargedTicks = 0;
            }
            if (before.Phase == RunPhase.Miss || before.Phase == RunPhase.Finished || after.Phase == RunPhase.Ready) return;
            if (input.Tilt != 0f) nonNeutralTiltSteps++;
            // Keep the original motion CSV comparable byte-for-byte with older no-stunt replays.
            var s = after.Stunts;
            stuntSteps.Add(FormattableString.Invariant(
                $"{steps.Count},{s.Points},{s.Turns},{s.TurnFraction:R},{s.Available},{s.Flaps},{s.Hops},{s.SpentThisFlight},{s.NeedsNewTilt},{after.LockRemaining:R},{after.HolderIndex},{after.HolderKind}"));
            if (input.Released && before.Phase == RunPhase.Charging) chargedTicks = steps.Count - 1;
            steps.Add(FormattableString.Invariant(
                $"{steps.Count},{dt:R},{input.Pressed},{input.Released},{input.Tilt:R},{after.Phase},{after.X:R},{after.Y:R},{after.Vx:R},{after.Vy:R},{after.Angle:R},{after.Omega:R},{after.Distance:R},{after.AttackAngle:R},{after.InputAcceleration:R},{after.AlignmentAcceleration:R},{after.DampingAcceleration:R},{after.DragAcceleration:R},{after.Area:R},{after.GravityFree},{after.Charge:R},{after.ChargeReturning},{after.SwingDelay:R},{after.Swing:R},{after.LaunchSpeed:R},{after.LaunchDegrees:R},{after.PhaseTime:R},{after.Time:R},{after.ShotTime:R},{after.FallTime:R},{after.LineDegrees:R}"));
        }

        // Store displayed lens samples separately from the deterministic simulation and keyboard stream.
        public void RecordView(RunFrame frame, FlightCameraPose pose)
        {
            if (cameraFrames.Count == 0 || frame.Phase == RunPhase.Ready) return;
            // Query the actual Unity camera, including the applied projection. Distinct depth markers
            // measure parallax. Use a fixed ruler and the real pivot, never a ruler scaled to the frustum.
            Vector3 Project(float y, float z) => filmCamera.WorldToViewportPoint(new Vector3(frame.X, y, z));
            float height = pose.Lens.ReferenceHeight;
            var anchor = Project(0, DollyLens.FlightPlaneZ);
            float pivot = Project(frame.Y, DollyLens.FlightPlaneZ).y;
            float speed = Mathf.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy);
            float ice = Project(0, -6.5f).y, ridge = Project(0, 21f).y;
            float subject = (Project(height, DollyLens.FlightPlaneZ).y - anchor.y);
            float farScale = Project(height, 21f).y - ridge, nearScale = Project(height, -6.5f).y - ice;
            cameraFrames.Add(FormattableString.Invariant(
                $"{frame.Time:R},{frame.Phase},{pose.CenterX:R},{pose.CenterY:R},{pose.HalfHeight:R},{pose.ZoomFraction:R},{pose.SpeedChange:R},{frame.X:R},{frame.Y:R},{filmCamera.fieldOfView:R},{DollyLens.FlightPlaneZ - filmCamera.transform.position.z:R},{ice:R},{ridge:R},{pivot:R},{anchor.x:R},{subject:R},{farScale:R},{nearScale:R},{pose.Lens.SwingWeight:R},{2 * pose.Lens.HalfWidth:R},{speed:R}"));
        }

        void SaveEvidence()
        {
            File.WriteAllLines(Path.Combine(directory, "player-check.txt"), facts);
            File.WriteAllLines(Path.Combine(directory, "fixed-steps.csv"), steps);
            File.WriteAllLines(Path.Combine(directory, "stunt-steps.csv"), stuntSteps);
            File.WriteAllLines(Path.Combine(directory, "camera-frames.csv"), cameraFrames);
        }

        private void Record(RunFrame frame, RunEvent fact)
        {
            facts.Add(string.Format(CultureInfo.InvariantCulture, "{0:F3} {1} {2} x={3:F2} y={4:F2} distance={5:F2}",
                frame.Time, fact.Kind, fact.Animal, frame.X, frame.Y, frame.Distance));
            if (fact.Kind == EventKind.Catch) animals.Add(fact.Animal);
            if (fact.Kind == EventKind.Release && animals.Contains(fact.Animal)) relayReleased = true;
            hit |= fact.Kind == EventKind.Hit;
            finished |= fact.Kind == EventKind.Finish;
        }

        private void Keys(params Key[] pressed)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(pressed));
        }

        // At 50 Hz the dynamic input poll follows the committed physics frame and feeds exactly
        // the next fixed step. Both strategies charge for 52 ticks; only D key duration changes.
        IEnumerator ExerciseAim(bool tap)
        {
            Time.captureFramerate = 50;
            yield return null;
            void InputForNextStep()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                var frame = game.Frame;
                if (frame.Phase == RunPhase.Ready || (frame.Phase == RunPhase.Charging && steps.Count - 1 < 52))
                    Keys(Key.Space);
                else if (frame.Phase == RunPhase.Flight && frame.LockRemaining <= 0 && (!tap || nonNeutralTiltSteps < 4))
                    Keys(Key.D);
                else Keys();
            }
            InputSystem.onBeforeUpdate += InputForNextStep;
            try
            {
                for (int i = 0; i < 700 && animals.Count == 0; i++)
                {
                    // Keyboard polling is independent of captures. The before-update hook still controls each tick.
                    var f = game.Frame;
                    if (tap && f.Phase == RunPhase.Charging && f.ShotTime >= .96f && !captures.Contains("charge"))
                        yield return Capture("charge");
                    else if (tap && f.Phase == RunPhase.Drop && f.PhaseTime > .66f && !captures.Contains("fall"))
                        yield return Capture("fall");
                    else if (tap && f.Phase == RunPhase.Flight && f.PhaseTime > .2f && !captures.Contains("exit"))
                        yield return Capture("exit");
                    else if (tap && f.Phase == RunPhase.Flight && f.PhaseTime > .65f && !captures.Contains("glide"))
                        yield return Capture("glide");
                    else yield return null;
                    if (failed) yield break;
                }
            }
            finally { InputSystem.onBeforeUpdate -= InputForNextStep; }
            // Flow: the replay records the first real catch. Edited gaps and weights can change its index and kind.
            if (!hit || chargedTicks != 52 || !animals.Contains(game.Frame.HolderKind) || game.Frame.HolderIndex < 0 ||
                (tap ? nonNeutralTiltSteps != 4 : nonNeutralTiltSteps <= 4))
            {
                Fail("Incorrect first catch or D key duration for aim trial: " + game.Frame.HolderKind + " tiltSteps=" + nonNeutralTiltSteps);
                yield break;
            }
            var caught = game.Frame;
            yield return Capture(tap ? "aim-tap" : "aim-hold");
            if (failed) yield break;
            facts.Add(FormattableString.Invariant(
                $"PASS aim={(tap ? "tap" : "hold")} first={caught.HolderKind} index={caught.HolderIndex} x={caught.X:F3} tiltSteps={nonNeutralTiltSteps}"));
            SaveEvidence();
            Debug.Log("QIEFEI_PLAYER_AIM_PASSED");
            Application.Quit(0);
        }

        // Stop a descending shot below the height guard and rephotograph the identical stage at two
        // speed responses. The two final camera rows are calibration views, not gameplay samples.
        IEnumerator Optics()
        {
            Time.captureFramerate = 50;
            yield return null;
            Keys(Key.Space);
            for (int i = 0; i < 120 && steps.Count - 1 < 51; i++) yield return null;
            Keys();
            for (int i = 0; i < 500; i++)
            {
                if (hit && game.Frame.Phase == RunPhase.Flight && game.Frame.Vy < 0 && game.Frame.Y <= 4.5f)
                    break;
                yield return null;
            }
            var frozen = game.Frame;
            if (!hit || chargedTicks != 52 || frozen.Phase != RunPhase.Flight || frozen.Y > 4.5f || frozen.Vy >= 0)
            { Fail("Lens comparison requires a real launch."); yield break; }
            game.enabled = false;
            game.GetComponent<FlightHud>().enabled = false;
            var stage = game.GetComponent<ArcticStage>();
            foreach (float response in new[] { 0f, .83f })
            {
                // Use a flat response over the flight speed and let the normal filter settle.
                var profile = new CameraZoomTuning();
                for (int n = 1; n < profile.Speed.Length; n++) profile.Speed[n].Response = response;
                foreach (var p in profile.Acceleration) p.Response = 0;
                stage.BeginCameraRound(profile);
                var warm = frozen;
                warm.Time -= 4;
                stage.ObserveCamera(warm);
                stage.Present(frozen);
                RecordView(frozen, stage.CameraPose);
                yield return Capture(response == 0 ? "near-view" : "far-view");
                if (failed) yield break;
            }
            facts.Add(FormattableString.Invariant($"PASS optics fixedX={frozen.X:F3} fixedY={frozen.Y:F3}"));
            SaveEvidence();
            Application.Quit(0);
        }

        // Flow: hold for 52 ticks and make alternating 0.20 s corrections after each free release.
        // This is a reproducible input policy, never an auto-steering option during normal play.
        IEnumerator Cruise()
        {
            Time.captureFramerate = 50;
            yield return null;
            if (!StartRecording()) yield break;
            var endOfFrame = new WaitForEndOfFrame();
            int handoffs = 0;
            void Count(RunFrame _, RunEvent e)
            {
                if (e.Kind == EventKind.Catch) handoffs++;
            }
            void InputForNextStep()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                var f = game.Frame;
                if (f.Phase == RunPhase.Ready || f.Phase == RunPhase.Charging && steps.Count - 1 < 52)
                    Keys(Key.Space);
                else if (f.Phase == RunPhase.Flight && f.LockRemaining <= 0 &&
                    f.PhaseTime > .48f && f.PhaseTime < .68f)
                    Keys((handoffs & 1) == 0 ? Key.D : Key.A);
                else Keys();
            }
            game.Fact += Count;
            InputSystem.onBeforeUpdate += InputForNextStep;
            int nextKm = 1;
            try
            {
                for (int i = 0; i < 30000 && !finished && game.Frame.Phase != RunPhase.Miss; i++)
                {
                    if (soundtrack != null)
                    {
                        yield return endOfFrame;
                        CaptureMedia();
                        if (failed) yield break;
                    }
                    else if (game.Frame.Distance >= nextKm * 1000)
                    {
                        if (nextKm == 1 || nextKm % 5 == 0) yield return Capture("km-" + nextKm);
                        nextKm++;
                        if (failed) yield break;
                    }
                    else yield return null;
                }
                // Include the result and the finish sound in a complete review recording.
                for (int j = 0; j < 72 && soundtrack != null && finished; j++)
                {
                    yield return endOfFrame;
                    CaptureMedia();
                    if (failed) yield break;
                }
            }
            finally
            {
                EndRecording();
                InputSystem.onBeforeUpdate -= InputForNextStep;
                game.Fact -= Count;
            }
            if (!finished || !hit || chargedTicks != 52 || nonNeutralTiltSteps == 0 || handoffs == 0)
            { Fail("Long run did not reach a natural finish with steering and relays."); yield break; }
            yield return Capture("finish");
            if (failed) yield break;
            facts.Add(FormattableString.Invariant(
                $"PASS cruise ticks={steps.Count - 1} distance={game.Frame.Distance:F2} catches={handoffs} tiltSteps={nonNeutralTiltSteps}"));
            SaveEvidence();
            Application.Quit(0);
        }

        // Use identical keyboard and rendering paths for a single strike or the longer review film.
        // The long replay covers a later swing and a full handoff with the published spacing and weights.
        IEnumerator Film(int ticks, bool strikeOnly)
        {
            Time.captureFramerate = 50;
            yield return null;
            if (!StartRecording()) yield break;
            int i = 0;
            void Next()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                var f = game.Frame;
                if (i < 20) Keys();
                else if (f.Phase == RunPhase.Ready || (f.Phase == RunPhase.Charging && steps.Count - 1 < ticks))
                    Keys(Key.Space);
                else if (!strikeOnly && animals.Count == 0 && f.Phase == RunPhase.Flight && f.LockRemaining <= 0)
                    Keys(Key.D);
                else Keys();
            }
            InputSystem.onBeforeUpdate += Next;
            var end = new WaitForEndOfFrame();
            try
            {
                for (; i < (strikeOnly ? ticks + 130 : 530); i++)
                {
                    yield return end;
                    if (soundtrack != null) CaptureMedia();
                    else if (!strikeOnly || i == 0 || i == ticks + 20 || i == ticks + 52 || i == ticks + 77 || i == ticks + 90)
                        SaveFrame($"frame-{i:0000}");
                    if (failed) yield break;
                }
            }
            finally { InputSystem.onBeforeUpdate -= Next; EndRecording(); }
            if (chargedTicks != ticks || !hit && game.Frame.Phase != RunPhase.Miss)
            { Fail("Space was not released on time or the strike never resolved."); yield break; }
            if (!strikeOnly && (!hit || !relayReleased || game.Frame.HolderIndex >= 0))
            { Fail("Expected a catch and matching release in the film."); yield break; }
            var result = game.Frame;
            facts.Add(FormattableString.Invariant(
                $"PASS film frames={i} fps=50 held={ticks} hit={hit} time={result.ShotTime:F5} power={result.Charge:F5} angle={result.LaunchDegrees:F3} speed={result.LaunchSpeed:F3}"));
            SaveEvidence();
            Debug.Log("QIEFEI_PLAYER_FILM_PASSED");
            Application.Quit(0);
        }

        // Wait for the final composited image so the score and controls are part of the evidence.
        private IEnumerator Capture(string name)
        {
            if (!captures.Add(name)) yield break;
            yield return new WaitForEndOfFrame();
            SaveFrame(name);
        }

        void SaveFrame(string name)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            if (texture == null) { Fail("No framebuffer: " + name); return; }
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
                return;
            }
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }

        private IEnumerator Exercise()
        {
            bool allRelays = Array.IndexOf(Environment.GetCommandLineArgs(), "-qiefei-all-relays") >= 0;
            Time.captureFramerate = 50;
            yield return null;
            yield return Capture("01-ready");
            if (failed) yield break;
            var sound = game.GetComponent<WindSound>();
            if (sound != null && sound.ComicEnabled)
            {
                bool initialMute = sound.ComicMuted;
                Keys(Key.F8); yield return null; yield return null; Keys(); yield return null;
                if (sound.ComicMuted == initialMute) { Fail("F8 did not change the comic bus mute."); yield break; }
                Keys(Key.F8); yield return null; yield return null; Keys(); yield return null;
                if (sound.ComicMuted != initialMute) { Fail("F8 did not restore the comic bus mute."); yield break; }
                facts.Add("Comic F8 mute and restore: PASS");
            }
            Keys(Key.Space);
            for (int n = 0; n < 18; n++) yield return null;
            Keys();
            for (int n = 0; n < 200 && game.Frame.Phase != RunPhase.Miss; n++) yield return null;
            if (game.Frame.Phase != RunPhase.Miss) { Fail("Early swing did not miss"); yield break; }
            yield return Capture("02-miss");
            if (failed) yield break;
            Keys(Key.R); yield return null; yield return null; Keys(); yield return null;
            if (game.Frame.Phase != RunPhase.Ready) { Fail("Retry did not restore Ready"); yield break; }

            Keys(Key.Space);
            // Pick the fixed-step charge value by public frame time, without mutating the simulator.
            // At 50 Hz a queued key is sampled in Update and reaches the next FixedUpdate.
            // Re-run the historical seed 51 hold independently of the four-species fixture.
            bool passive = Array.IndexOf(Environment.GetCommandLineArgs(), "-qiefei-passive") >= 0;
            int ticks = allRelays || passive ? 49 : 52;
            for (int n = 0; n < 200 && Mathf.RoundToInt(game.Frame.Time / Time.fixedDeltaTime) < ticks - 1; n++)
                yield return null;
            Keys();
            bool pauseChecked = false;
            var soundLayers = game.GetComponents<AudioSource>();
            // A timeout fails the proof without changing the physical stopping condition.
            for (int n = 0; n < 30000; n++)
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
                    if (failed) yield break;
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
                {
                    yield return Capture("04-relay-" + frame.HolderKind);
                    if (failed) yield break;
                }
                if (frame.Phase == RunPhase.Finished) break;
                yield return null;
            }
            if (!hit || chargedTicks != ticks || !finished || !pauseChecked || nonNeutralTiltSteps != 0 ||
                animals.Count < (allRelays ? 4 : 1) || game.Frame.Distance <= 0)
            { Fail("Playable loop did not reach a scored finish and relay"); yield break; }
            yield return Capture("05-result");
            if (failed) yield break;
            float distance = game.Frame.Distance;
            Keys(Key.R); yield return null; yield return null; Keys(); yield return null;
            if (game.Frame.Phase != RunPhase.Ready || game.Frame.Distance != 0f)
            { Fail("Finished retry did not reset distance"); yield break; }
            yield return Capture("06-retry");
            if (failed) yield break;
            foreach (var layer in peakLayerGain)
                facts.Add("Audio peak gain " + layer.Key + "=" + layer.Value.ToString("F3", CultureInfo.InvariantCulture));
            facts.Add("Input trace fixedSteps=" + (steps.Count - 1) + " chargeTicks=" + chargedTicks + " nonNeutralTilt=" + nonNeutralTiltSteps);
            facts.Add("PASS distance=" + distance.ToString("F2", CultureInfo.InvariantCulture) +
                      " uniqueAnimals=" + animals.Count + " miss/pause/retry=true");
            SaveEvidence();
            Debug.Log("QIEFEI_PLAYER_CHECK_PASSED");
            Application.Quit(0);
        }

        private void Fail(string reason)
        {
            // Application.Quit is deferred. A failed nested capture must not be overwritten by a later PASS.
            failed = true;
            facts.Add("FAIL " + reason + " phase=" + game.Frame.Phase);
            SaveEvidence();
            Debug.LogError("QIEFEI_PLAYER_CHECK_FAILED " + reason);
            Application.Quit(2);
        }
    }
}
