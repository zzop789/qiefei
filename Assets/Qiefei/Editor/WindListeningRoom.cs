using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Qiefei
{
    // Control-room transport. Enter Play once, drive the real WindSound, and write Unity's stereo master.
    [InitializeOnLoad]
    public static class WindListeningRoom
    {
        private const string Pending = "Qiefei.WindRoom.Output", Quit = "Qiefei.WindRoom.Batch";
        private const int Rate = 48000, FramesPerSecond = 50, LeadIn = 25, Ticks = 100;
        private static readonly string[] Names = { "steady", "roll", "rise", "brake" };
        private static readonly List<AudioSource> muted = new List<AudioSource>();
        private static readonly List<float> pcm = new List<float>();
        private static readonly List<string> trace = new List<string>();
        private static GameObject host;
        private static WindSound wind;
        private static WindMasterTap tap;
        private static double startClock;
        private static readonly List<string> hostTrace = new List<string>();
        private static AudioConfiguration previousAudio;
        private static float previousDelta, listenerVolume;
        private static bool listenerPause, editorMuted, changedDevice, enteredPlay, capturing;
        private static int state, tick;
        private static string folder;

        static WindListeningRoom()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += PollForCapture;
        }

        private static void PollForCapture()
        {
            if (SessionState.GetString(Pending, "") == "") return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (!capturing && EditorApplication.isPlaying && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && Application.isPlaying) StartCapture();
        }

        [MenuItem("Qiefei/声音/导出四段飞行总线 WAV")]
        public static void Open()
        {
            if (capturing) return;
            string destination = EditorUtility.OpenFolderPanel("飞行风声与固定步遥测输出", "", "");
            if (!string.IsNullOrEmpty(destination)) Queue(destination, false);
        }

        // CLI: Unity -projectPath <checkout> -executeMethod Qiefei.WindListeningRoom.Batch -qiefei-audio <dir>
        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-qiefei-audio");
            if (i < 0 || i + 1 >= args.Length) throw new ArgumentException("-qiefei-audio needs a directory.");
            Queue(args[i + 1], true);
        }

        private static void Queue(string output, bool batch)
        {
            Directory.CreateDirectory(output);
            SessionState.SetString(Pending, Path.GetFullPath(output));
            SessionState.SetBool(Quit, batch);
            if (EditorApplication.isPlaying) StartCapture();
            else { SessionState.SetBool("Qiefei.WindRoom.Entered", true); EditorApplication.EnterPlaymode(); }
        }

        private static void OnPlayMode(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.ExitingPlayMode && capturing) Finish(false);
        }

        private static void StartCapture()
        {
            if (capturing) return;
            folder = SessionState.GetString(Pending, "");
            if (string.IsNullOrEmpty(folder)) return;
            enteredPlay = SessionState.GetBool("Qiefei.WindRoom.Entered", false);
            capturing = true;
            previousDelta = Time.captureDeltaTime;
            previousAudio = AudioSettings.GetConfiguration();
            listenerVolume = AudioListener.volume;
            listenerPause = AudioListener.pause;
            editorMuted = EditorUtility.audioMasterMute;
            try
            {
                var requested = previousAudio;
                requested.sampleRate = Rate;
                requested.speakerMode = AudioSpeakerMode.Stereo;
                changedDevice = previousAudio.sampleRate != Rate || previousAudio.speakerMode != AudioSpeakerMode.Stereo;
                if (changedDevice && !AudioSettings.Reset(requested)) throw new IOException("Stereo 48 kHz device reset failed.");
                if (AudioSettings.outputSampleRate != Rate || AudioSettings.speakerMode != AudioSpeakerMode.Stereo)
                    throw new IOException("Could not open a 48 kHz stereo Unity audio device.");
                Time.captureDeltaTime = 0;
                EditorUtility.audioMasterMute = false;
                AudioListener.volume = 1; AudioListener.pause = false;
                foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                    if (!source.mute) { source.mute = true; muted.Add(source); }
                var original = Object.FindAnyObjectByType<WindSound>();
                host = new GameObject("Wind listening room");
                host.SetActive(false);
                wind = host.AddComponent<WindSound>();
                if (original != null) EditorUtility.CopySerialized(original, wind);
                var listener = Object.FindAnyObjectByType<AudioListener>();
                if (listener == null) listener = host.AddComponent<AudioListener>();
                tap = listener.gameObject.AddComponent<WindMasterTap>();
                host.SetActive(true);
                wind.SetVolume(.8f);
                tap.Arm(Rate * 12);
                startClock = EditorApplication.timeSinceStartup;
                trace.Clear(); trace.Add("clip,tick,speed_mps,angle_rad,omega_rad_s,area");
                state = 0; tick = -LeadIn; pcm.Clear();
                hostTrace.Clear(); hostTrace.Add("clip,callback_audio_frame,scheduled_tick");
                Debug.Log("QIEFEI_AUDIO_RECORDING " + folder);
                EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Show();
                EditorApplication.update += Advance;
            }
            catch (Exception e) { Debug.LogException(e); Finish(false); }
        }

        // Let the native DSP run in real time. The stereo frame index defines exact extraction boundaries.
        private static void Advance()
        {
            if (!capturing) return;
            try
            {
                const int samplesPerTick = Rate / FramesPerSecond;
                const int segmentTicks = LeadIn + Ticks;
                int available = tap.Frames;
                if (EditorApplication.timeSinceStartup - startClock > 40)
                    throw new IOException("AudioListener did not deliver the required stereo PCM in 40 seconds.");
                int segmentStart = state * segmentTicks * samplesPerTick;
                int elapsedTicks = (available - segmentStart) / samplesPerTick;
                int dueTick = Mathf.Min(Ticks - 1, elapsedTicks - LeadIn);
                if (tick <= dueTick) hostTrace.Add($"{Names[state]},{available},{dueTick}");
                while (tick <= dueTick)
                {
                    const float dt = 1f / FramesPerSecond;
                    float t = Mathf.Max(tick, 0) * dt;
                    float speed = state == 2 ? 6f + 10f * t : state == 3 ? 26f - 10f * t : 18f;
                    float omega = state == 1 ? 8f : 0f;
                    float angle = state == 3 ? 1.25f : omega * t;
                    var frame = new RunFrame { Phase = RunPhase.Flight, Time = (tick + LeadIn) * dt,
                        Vx = speed, Omega = omega, Angle = angle, Area = Mathf.Abs(Mathf.Sin(angle)) };
                    wind.Present(frame, Array.Empty<RunEvent>(), dt, false);
                    if (tick >= 0) trace.Add(FormattableString.Invariant($"{Names[state]},{tick},{speed:F3},{angle:F3},{omega:F3},{frame.Area:F4}"));
                    tick++;
                }
                if (elapsedTicks < segmentTicks) return;
                pcm.Clear();
                pcm.AddRange(tap.ReadFrames(segmentStart + LeadIn * samplesPerTick, Ticks * samplesPerTick));
                WriteWav(Path.Combine(folder, Names[state] + ".wav"));
                if (++state == Names.Length)
                {
                    File.WriteAllLines(Path.Combine(folder, "audio-telemetry.csv"), trace);
                    File.WriteAllLines(Path.Combine(folder, "dsp-scheduling.csv"), hostTrace);
                    Finish(true);
                }
                else tick = -LeadIn;
            }
            catch (Exception e) { Debug.LogException(e); Finish(false); }
        }

        private static void WriteWav(string path)
        {
            float peak = 0f;
            foreach (float sample in pcm) peak = Mathf.Max(peak, Mathf.Abs(sample));
            if (peak < .0001f || peak >= 1f || pcm.Count != 2 * Rate * Ticks / FramesPerSecond)
                throw new IOException($"Invalid {Names[state]} export, peak={peak}, stereoValues={pcm.Count}.");
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write("RIFF".ToCharArray()); w.Write(36 + pcm.Count * 2);
                w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)2);
                w.Write(Rate); w.Write(Rate * 4); w.Write((short)4); w.Write((short)16);
                w.Write("data".ToCharArray()); w.Write(pcm.Count * 2);
                foreach (float sample in pcm) w.Write((short)Mathf.RoundToInt(sample * 32767));
            }
            Debug.Log("QIEFEI_AUDIO_CLIP " + path + " peak=" + peak);
        }

        private static void Finish(bool success)
        {
            capturing = false;
            EditorApplication.update -= Advance;
            if (tap != null) Object.Destroy(tap);
            if (host != null) Object.Destroy(host);
            foreach (var source in muted) if (source != null) source.mute = false;
            muted.Clear(); pcm.Clear();
            if (changedDevice) AudioSettings.Reset(previousAudio);
            changedDevice = false;
            AudioListener.volume = listenerVolume; AudioListener.pause = listenerPause;
            EditorUtility.audioMasterMute = editorMuted;
            Time.captureDeltaTime = previousDelta;
            bool batch = SessionState.GetBool(Quit, false);
            SessionState.EraseString(Pending); SessionState.EraseBool(Quit); SessionState.EraseBool("Qiefei.WindRoom.Entered");
            if (success) Debug.Log("QIEFEI_AUDIO_EXPORTED " + folder);
            if (batch) EditorApplication.Exit(success ? 0 : 2);
            else if (enteredPlay && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }
    }
}
