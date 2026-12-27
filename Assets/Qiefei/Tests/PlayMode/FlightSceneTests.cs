using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Qiefei.Tests
{
    // Scene -> Input System dynamic update -> DemoGame.Update -> production fixed-step simulation.
    public class FlightSceneTests
    {
        DemoGame game;
        Keyboard keys, previousKeyboard;
        InputSettings productionSettings, testSettings;
        float previousCaptureDelta;

        [UnitySetUp]
        public IEnumerator OpenSceneWithPlayerKeyboard()
        {
            previousCaptureDelta = Time.captureDeltaTime;
            productionSettings = InputSystem.settings;
            previousKeyboard = Keyboard.current;
            yield return SceneManager.LoadSceneAsync("Flight", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<DemoGame>();
            Assert.IsNotNull(game);
            Assert.AreEqual(RunPhase.Ready, game.Frame.Phase);

            // Launch timing is measured in simulation seconds. Advancing one fixed step per display frame
            // lets the actual keyboard adapter observe the chosen release even on an overloaded CI machine.
            Time.captureDeltaTime = Time.fixedDeltaTime;
            testSettings = Object.Instantiate(productionSettings);
            testSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            // Headless editors have no focused Game View. Do not persist this setting in the project.
            testSettings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = testSettings;
            keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keys);
            keys.MakeCurrent();
            // Give DemoGame.Update a neutral frame before the first key edge.
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreSame(keys, Keyboard.current);
        }

        [TearDown]
        public void RestoreInputAndClock()
        {
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (productionSettings != null) InputSystem.settings = productionSettings;
            if (testSettings != null) Object.Destroy(testSettings);
            Time.captureDeltaTime = previousCaptureDelta;
        }

        [UnityTest]
        public IEnumerator SceneStartsAndConsumesChargeMissRetry()
        {
            int swings = 0;
            void Observe(RunFrame frame, RunEvent fact) { if (fact.Kind == EventKind.Swing) swings++; }
            game.Fact += Observe;
            try
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
                yield return WaitForPhase(RunPhase.Charging);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return WaitForPhase(RunPhase.Drop);
                Assert.AreEqual(0, swings);
                yield return WaitForPhase(RunPhase.Miss);
                Assert.AreEqual(1, swings, "Releasing Space must reach the swing adapter exactly once.");
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.R));
                yield return WaitForPhase(RunPhase.Ready);
                Assert.AreEqual(0, game.Frame.Distance);
            }
            finally
            {
                game.Fact -= Observe;
            }
        }

        [UnityTest]
        public IEnumerator MountainLayersMeetAcrossTilesAndKeepTheirOwnDepth()
        {
            var stage = game.GetComponent<ArcticStage>();
            var filters = stage.GetComponentsInChildren<MeshFilter>();
            float lastDepth = float.PositiveInfinity;
            foreach (string layer in new[] { "Distant peaks", "Glacier spurs" })
            {
                var tiles = System.Array.FindAll(filters, f => f.name == layer);
                Assert.Greater(tiles.Length, 1);
                System.Array.Sort(tiles, (a,b) => a.transform.position.x.CompareTo(b.transform.position.x));
                var mesh = tiles[0].sharedMesh;
                Assert.AreSame(GameAssets.WinterLight, tiles[0].GetComponent<MeshRenderer>().sharedMaterial.shader);
                float depth = tiles[0].transform.position.z;
                Assert.That(depth, Is.InRange(1f,lastDepth-1f));
                lastDepth = depth;
                var vertices = mesh.vertices;
                var colors = mesh.colors;
                Assert.AreEqual(vertices.Length, colors.Length);
                int end = System.Array.FindIndex(vertices, p => Mathf.Approximately(p.x,mesh.bounds.max.x));
                Assert.Greater(end, 0);
                for (int i=0; i<vertices.Length && vertices[i].x==0; i++)
                {
                    var a = tiles[0].transform.TransformPoint(vertices[end+i]);
                    var b = tiles[1].transform.TransformPoint(vertices[i]);
                    Assert.Less(Vector3.Distance(a,b), .001f);
                    Assert.Less(Vector4.Distance(colors[i],colors[end+i]), .001f);
                }
                Assert.IsFalse(System.Array.Exists(colors, c => c.r>.96f && c.g>.96f && c.b>.96f));
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator MusicFollowsBothSlidersAndPausesWithoutRewindingOnRetry()
        {
            var hud = game.GetComponent<FlightHud>();
            var sources = game.GetComponents<AudioSource>();
            var music = System.Array.Find(sources, s => s.clip == GameAssets.FlightMusic);
            var actions = System.Array.Find(sources, s => s.outputAudioMixerGroup && s.outputAudioMixerGroup.name == "Contact");
            Assert.IsNotNull(music);
            Assert.IsNotNull(actions);
            Assert.AreEqual("Music", music.outputAudioMixerGroup.name);
            Assert.IsTrue(music.loop);
            Assert.Zero(music.spatialBlend);
            Assert.Greater(hud.MusicVolume, 0f);
            float level = hud.Volume * hud.MusicVolume;
            yield return WaitForState(() => Mathf.Approximately(music.volume, level), "music fade-in during Ready");
            float before = actions.volume;
            hud.SetMusicVolume(0f);
            Assert.Zero(music.volume);
            Assert.AreEqual(before, actions.volume);
            hud.SetVolume(0f);
            hud.SetMusicVolume(.4f);
            Assert.Zero(music.volume);
            Assert.Zero(actions.volume);
            hud.SetVolume(.5f);
            Assert.That(music.volume, Is.EqualTo(.2f).Within(.001f));
            Assert.Positive(actions.volume);

            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return WaitForPhase(RunPhase.Charging);
            Assert.AreEqual(1f, music.pitch);
            Assert.That(music.volume, Is.EqualTo(.2f).Within(.001f));
            hud.PauseRequested();
            yield return null;
            Assert.IsFalse(music.isPlaying);
            int pausedSample = music.timeSamples;
            yield return null;
            Assert.AreEqual(pausedSample, music.timeSamples);
            hud.RestartRequested();
            yield return WaitForPhase(RunPhase.Ready);
            Assert.AreEqual(1, System.Array.FindAll(game.GetComponents<AudioSource>(),
                s => s.clip == GameAssets.FlightMusic).Length);
            Assert.That(music.volume, Is.EqualTo(.2f).Within(.001f));
            Assert.IsTrue(music.isPlaying);
            Assert.GreaterOrEqual(music.timeSamples, pausedSample);
        }

        [UnityTest]
        public IEnumerator FlightReadsBothTiltDirectionsFromTheKeyboard()
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return WaitForPhase(RunPhase.Charging);
            float originalY = game.Frame.Y;
            yield return WaitForState(() => game.Frame.PhaseTime >= 0.96f, "release point during charge");
            Assert.That(game.Frame.Y, Is.EqualTo(originalY));
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return WaitForPhase(RunPhase.Drop);
            Assert.That(game.Frame.Y, Is.LessThan(originalY));
            Assert.AreEqual(0, game.Frame.Swing);
            var earlyDrop = game.Frame;
            yield return WaitForState(() => game.Frame.FallTime > .7f, "live power during vertical fall");
            Assert.AreEqual(RunPhase.Drop, game.Frame.Phase);
            Assert.That(game.Frame.Charge, Is.GreaterThan(earlyDrop.Charge + .2f));
            Assert.That(game.Frame.LineDegrees, Is.Not.EqualTo(earlyDrop.LineDegrees));
            Assert.Zero(game.Frame.LaunchSpeed);
            yield return WaitForPhase(RunPhase.Flight);
            Assert.That(game.Frame.Charge, Is.GreaterThan(.93f));
            Assert.AreEqual(game.Frame.LineDegrees, game.Frame.LaunchDegrees);
            yield return WaitForState(() => game.Frame.Phase == RunPhase.Flight && game.Frame.LockRemaining == 0,
                "initial launch lock to finish");
            // Input and aerodynamic torques are independently observable on the committed simulation step.
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D));
            yield return WaitForState(() => keys.dKey.isPressed && game.Frame.Phase == RunPhase.Flight &&
                game.Frame.InputAcceleration > 1f, "D to produce positive control torque");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.A));
            yield return WaitForState(() => keys.aKey.isPressed && game.Frame.Phase == RunPhase.Flight &&
                game.Frame.InputAcceleration < -1f, "A to produce negative control torque");
            Assert.IsFalse(keys.dKey.isPressed);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return WaitForState(() => !keys.aKey.isPressed && game.Frame.Phase == RunPhase.Flight &&
                game.Frame.InputAcceleration == 0f, "release to remove control torque");
        }

        [UnityTest]
        public IEnumerator PausingDropsReleaseEdgesAndFreezesTheCommittedFrame()
        {
            int swings = 0;
            void CountSwings(RunFrame frame, RunEvent fact) { if (fact.Kind == EventKind.Swing) swings++; }
            game.Fact += CountSwings;
            try
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
                yield return WaitForPhase(RunPhase.Charging);
                int originalSeed = game.Seed;
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape, Key.Space));
                yield return WaitForState(() => game.Paused, "pause while charging");
                var frozen = game.Frame;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return WaitForState(() => !keys.spaceKey.isPressed && !keys.escapeKey.isPressed, "release during pause");
                yield return new WaitForFixedUpdate();
                Assert.That(game.Frame.Time, Is.EqualTo(frozen.Time));
                Assert.That(game.Frame.Y, Is.EqualTo(frozen.Y));
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
                yield return WaitForState(() => !game.Paused, "resume without replaying the release");
                // Releasing while paused cancels the pending charge without silently firing or changing course.
                yield return WaitForPhase(RunPhase.Ready);
                Assert.AreEqual(originalSeed, game.Seed);
                Assert.AreEqual(0, swings);
            }
            finally
            {
                game.Fact -= CountSwings;
            }
        }

        [UnityTest]
        public IEnumerator HudReleaseSurvivesPauseInDropAndCameraDraftOnlyChangesFraming()
        {
            var hud = game.GetComponent<FlightHud>();
            var draft = new RoundTuning();
            draft.Flight.ChargeRiseSeconds = .5f;
            draft.Flight.RiseAdvanceSeconds = draft.Flight.ReboundDelaySeconds = 0;
            draft.Flight.DropToSwingSeconds = 1.02f;
            draft.Flight.MinimumLaunchSpeed = draft.Flight.MaximumLaunchSpeed = 120;
            var original = draft.Camera;
            var flat = new CameraZoomTuning();
            foreach (var p in flat.Acceleration) p.Response = 0;
            foreach (var p in flat.Speed) p.Response = 0;
            int seed = game.Seed, swings = 0;
            RunFrame baseline = default;
            void Observe(RunFrame f, RunEvent e) { if (e.Kind == EventKind.Swing) swings++; }
            game.Fact += Observe;
            try
            {
                for (int pass = 0; pass <= 1; pass++)
                {
                    draft.Camera = pass == 0 ? flat : original;
                    game.Audition(draft, "lens-draft-" + pass);
                    Assert.AreEqual(seed, game.Seed);
                    hud.PrimaryPressed.Invoke();
                    yield return WaitForPhase(RunPhase.Charging);
                    yield return WaitForState(() => game.Frame.ChargeReturning, "power rebound");
                    Assert.That(game.Frame.PhaseTime, Is.InRange(.49f, .55f));
                    hud.PrimaryReleased.Invoke();
                    yield return WaitForPhase(RunPhase.Drop);
                    Assert.That(game.Frame.SwingDelay, Is.EqualTo(1.02f));
                    yield return WaitForState(() => game.Frame.PhaseTime >= .4f, "pending swing");
                    var pending = game.Frame;
                    hud.PauseRequested.Invoke();
                    for (int i = 0; i < 5; i++) yield return null;
                    Assert.AreEqual(pending.PhaseTime, game.Frame.PhaseTime);
                    Assert.AreEqual(pending.Y, game.Frame.Y);
                    Assert.AreEqual(pending.ShotTime, game.Frame.ShotTime);
                    Assert.AreEqual(pending.Charge, game.Frame.Charge);
                    Assert.AreEqual(pending.LineDegrees, game.Frame.LineDegrees);
                    Assert.AreEqual(pass, swings);
                    Assert.That(game.CameraPose.ZoomFraction, Is.Zero);
                    var waiting = game.CameraPose.Lens;
                    Assert.That(waiting.SwingWeight, Is.Zero);
                    hud.PauseRequested.Invoke();
                    yield return WaitForState(() => game.CameraPose.Lens.SwingWeight > .65f, "visible swing");
                    var close = game.CameraPose.Lens;
                    Assert.That(close.Distance, Is.LessThan(waiting.Distance));
                    Assert.That(close.Magnification, Is.GreaterThan(waiting.Magnification * 1.45f));
                    yield return WaitForPhase(RunPhase.Flight);
                    yield return WaitForState(() => game.Frame.PhaseTime >= .22f, "visible camera response");
                    Assert.AreEqual(pass + 1, swings);
                    // The short draft crossed its trough during the fall and reached the next rise.
                    Assert.IsFalse(game.Frame.ChargeReturning);
                    LaunchTiming.ChargeAt(draft.Flight, game.Frame.ShotTime, out float live, out _, out _);
                    Assert.That(game.Frame.Charge, Is.EqualTo(live).Within(.0001f));
                    Assert.That(game.Frame.LaunchSpeed, Is.EqualTo(120f));
                    if (pass == 0)
                    {
                        baseline = game.Frame;
                        Assert.That(game.CameraPose.ZoomFraction, Is.Zero);
                    }
                    else
                    {
                        // Measure the actual rendered frustum, not only the values fed to the camera.
                        var camera = Camera.main;
                        var pose = game.CameraPose;
                        Assert.IsFalse(camera.orthographic);
                        Assert.That(pose.ZoomFraction, Is.GreaterThan(.2f));
                        Assert.That(camera.fieldOfView, Is.EqualTo(pose.Lens.FieldOfView).Within(.001f));
                        Assert.That(pose.Lens.Distance, Is.GreaterThan(close.Distance));
                        Assert.That(pose.Lens.HalfWidth, Is.GreaterThan(close.HalfWidth * 1.35f));
                        var pivot = GameObject.Find("Flight pivot").transform;
                        float y = camera.WorldToViewportPoint(new Vector3(pivot.position.x, 0, 21)).y;
                        Assert.That(y, Is.EqualTo(-draft.Flight.ViewBottom / draft.Flight.ViewHeight).Within(.0001f));
                        float pivotY = camera.WorldToViewportPoint(pivot.position).y;
                        Assert.That(pivotY, Is.InRange(y, .7001f));
                        float metre = camera.WorldToViewportPoint(pivot.position + Vector3.up).y - pivotY;
                        Assert.That(metre * draft.Flight.ViewHeight,
                            Is.EqualTo(pose.Lens.Magnification).Within(.0001f));
                        Assert.That(game.Frame.LaunchDegrees, Is.EqualTo(baseline.LaunchDegrees));
                        Assert.That(game.Frame.X, Is.EqualTo(baseline.X).Within(.001f));
                        Assert.That(game.Frame.Y, Is.EqualTo(baseline.Y).Within(.001f));
                    }
                }
            }
            finally { game.Fact -= Observe; }
        }

        [UnityTest]
        public IEnumerator RetryRotatesSeedsAndPracticeCanReplayOneLayout()
        {
            var hud = game.GetComponent<FlightHud>();
            int first = game.Seed;
            hud.RestartRequested.Invoke();
            Assert.AreNotEqual(first, game.Seed);
            int second = game.Seed;
            hud.SeedModeChanged.Invoke();
            hud.RestartRequested.Invoke();
            Assert.AreEqual(second, game.Seed);
            var originalRevision = game.Revision;
            game.Audition(new RoundTuning(), "temporary-config");
            Assert.AreEqual("temporary-config", game.Revision);
            Assert.AreEqual(second, game.Seed);
            game.Audition(null, null);
            Assert.AreEqual(originalRevision, game.Revision);
            hud.SeedModeChanged.Invoke();
            hud.RestartRequested.Invoke();
            Assert.AreNotEqual(second, game.Seed);
            yield return null;
        }

        // The proof keyboard drives the same input path as the Windows player. Keep the first
        // encounter out of the way here so both buttons can be checked on a single known flight.
        IEnumerator FillStuntBank(Key turn)
        {
            var draft = new RoundTuning();
            draft.Course.FirstMin = draft.Course.FirstMax = 900;
            game.Audition(draft, "stunt-control-trial");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return WaitForPhase(RunPhase.Charging);
            yield return WaitForState(() => game.Frame.PhaseTime >= 1.01f, "charged trial");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return WaitForPhase(RunPhase.Flight);
            Assert.AreEqual(0, game.Frame.Stunts.Points);
            yield return WaitForState(() => game.Frame.LockRemaining == 0, "tilt available");
            InputSystem.QueueStateEvent(keys, new KeyboardState(turn));
            yield return WaitForState(() => game.Frame.Stunts.Available == StuntAction.WingFlap, "turn completed");
            Assert.AreEqual(100, game.Frame.Stunts.Points);
            Assert.AreEqual(1, game.Frame.Stunts.Turns);
        }

        [UnityTest]
        public IEnumerator SpaceFlapsOnceAndTheVisibleGustPausesAndClearsOnRestart()
        {
            int ready = 0, flaps = 0;
            void Observe(RunFrame frame, RunEvent fact)
            {
                if (fact.Kind == EventKind.StuntReady) ready++;
                if (fact.Kind == EventKind.WingFlap) flaps++;
            }
            game.Fact += Observe;
            try
            {
                yield return FillStuntBank(Key.D);
                Assert.AreEqual(1, ready);
                float falling = game.Frame.Vy;
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
                yield return WaitForState(() => game.Frame.Stunts.Flaps == 1, "Space spent the bank");
                Assert.Greater(game.Frame.Vy, falling + 10);
                Assert.AreEqual(0, game.Frame.Stunts.Points);
                Assert.AreEqual(StuntAction.None, game.Frame.Stunts.Available);
                yield return WaitForState(() => game.Frame.Time - game.Frame.Stunts.UsedAt > .08f, "gust");
                var gust = GameObject.Find("Stunt strokes").GetComponentsInChildren<LineRenderer>();
                Assert.AreEqual(2, gust.Length);
                Assert.IsTrue(gust[0].enabled && gust[1].enabled);
                var hud = game.GetComponent<FlightHud>();
                hud.PauseRequested.Invoke();
                yield return null;
                var frozen = game.Frame;
                var point = gust[0].GetPosition(5);
                yield return null;
                yield return null;
                Assert.AreEqual(frozen, game.Frame);
                Assert.AreEqual(point, gust[0].GetPosition(5));
                hud.PauseRequested.Invoke();
                yield return WaitForState(() => game.Frame.Time - game.Frame.Stunts.UsedAt > .4f, "gust dissipated");
                Assert.IsFalse(gust[0].enabled || gust[1].enabled);
                Assert.AreEqual(1, flaps);
                Assert.AreEqual(0, game.Frame.Stunts.Hops);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.R));
                yield return WaitForPhase(RunPhase.Ready);
                Assert.AreEqual(default(StuntState), game.Frame.Stunts);
            }
            finally { game.Fact -= Observe; }
        }

        [UnityTest]
        public IEnumerator LeftTurnAndHudHopRespectPauseAndCoalesceButtonEdges()
        {
            int hops = 0;
            void Observe(RunFrame frame, RunEvent fact) { if (fact.Kind == EventKind.BellyHop) hops++; }
            game.Fact += Observe;
            try
            {
                yield return FillStuntBank(Key.A);
                yield return WaitForPhase(RunPhase.Slide);
                Assert.AreEqual(StuntAction.BellyHop, game.Frame.Stunts.Available);
                var hud = game.GetComponent<FlightHud>();
                hud.PauseRequested.Invoke();
                hud.PrimaryPressed.Invoke();
                yield return null;
                hud.PauseRequested.Invoke();
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
                yield return null;
                Assert.AreEqual(0, hops);
                Assert.AreEqual(100, game.Frame.Stunts.Points);
                hud.PrimaryPressed.Invoke();
                hud.PrimaryPressed.Invoke();
                hud.PrimaryReleased.Invoke();
                yield return WaitForPhase(RunPhase.Flight);
                Assert.Greater(game.Frame.Vy, 7);
                Assert.AreEqual(0, game.Frame.LockRemaining);
                Assert.AreEqual(0, game.Frame.Stunts.Points);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D, Key.Space));
                yield return WaitForPhase(RunPhase.Slide);
                Assert.AreEqual(1, hops);
                Assert.AreEqual(1, game.Frame.Stunts.Turns);
                Assert.AreEqual(0, game.Frame.Stunts.Flaps);
                Assert.AreEqual(StuntAction.None, game.Frame.Stunts.Available);
            }
            finally { game.Fact -= Observe; }
        }

        // Inspect the pooled geometry at two close stops. The Rules frame remains untouched.
        [UnityTest]
        public IEnumerator CompanionStaysBuriedUntilStrictCrossingThenLeavesWithoutColliding()
        {
            var stage = game.GetComponent<ArcticStage>();
            var preset = new SnowTuning();
            var f = new RunFrame { Phase=RunPhase.Flight, LaunchSpeed=80, Time=5, X=96, Y=4,
                Distance=96, HolderIndex=-1, Vx=60 };
            stage.BeginSnowRound(preset,100,0);
            stage.Present(f);
            var pit = GameObject.Find("Rescue pit");
            var companion = GameObject.Find("Rescue partner");
            Assert.NotNull(companion);
            Assert.AreEqual(100,pit.transform.position.x);
            Assert.AreEqual(100,companion.transform.position.x);
            Assert.IsNull(pit.GetComponentInChildren<Collider>());
            Assert.IsNull(companion.GetComponentInChildren<Collider>());
            var model = companion.GetComponentInChildren<ActorArtTemplate>();
            Assert.AreEqual("HeroPenguin",model.role);
            Assert.Less(model.transform.parent.localRotation.eulerAngles.z,310f);
            Assert.Greater(model.transform.parent.localRotation.eulerAngles.z,280f);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            int kick = skin.sharedMesh.GetBlendShapeIndex("KickLeft");
            if (kick >= 0)
            {
                float first = skin.GetBlendShapeWeight(kick);
                stage.Present(f);
                Assert.AreEqual(first,skin.GetBlendShapeWeight(kick));
                f.Time += .16f;
                stage.Present(f);
                Assert.AreNotEqual(first,skin.GetBlendShapeWeight(kick));
            }
            f.Distance=f.X=100;
            stage.Present(f);
            Assert.IsFalse(stage.Snow.Passed);
            f.Distance=f.X=100.01f;
            stage.Present(f);
            Assert.IsTrue(stage.Snow.Passed);
            f.Time+=.4f;
            stage.Present(f);
            Assert.Greater(companion.transform.position.y,2);
            Assert.Less(companion.transform.position.x,f.X);
            Assert.AreEqual(100,pit.transform.position.x);
            // 高水位不回退，伙伴不会被重新埋回去。
            f.X=99;
            f.Time+=preset.PassSeconds;
            stage.Present(f);
            Assert.IsFalse(companion.activeSelf);
            Assert.IsTrue(stage.Snow.Passed);
            preset.TrackEnabled=0;
            stage.BeginSnowRound(preset,103,0);
            stage.Present(f);
            Assert.False(pit.activeSelf || companion.activeSelf);
            Assert.Zero(stage.Snow.Target);
            Assert.AreEqual(RunPhase.Ready,game.Frame.Phase);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FlagPickupAndPanelRemainInStepAcrossReplayPauseAndCarry()
        {
            var hud = game.GetComponent<FlightHud>();
            var f = new RunFrame { Phase=RunPhase.Flight, LaunchSpeed=80, Time=5, Distance=2499.99f };
            hud.BeginChase(new ChaseTuning(),new SnowTuning());
            hud.ShowFlight(f,default);
            Assert.AreEqual(4,hud.Nodes.Pennants);
            f.Time+=.02f;
            f.Distance=2500;
            hud.ShowFlight(f,default);
            Assert.AreEqual(5,hud.Nodes.Count);
            Assert.AreEqual(1,hud.Nodes.Pennants);
            Assert.AreEqual(1,hud.PickupRank);
            Assert.AreEqual(1,hud.Nodes.AtRank(hud.PickupRank));
            float at = hud.PickupAge;
            hud.ShowFlight(f,default);
            Assert.AreEqual(at,hud.PickupAge);
            f.Time+=.5f;
            f.X-=12;
            hud.ShowFlight(f,default);
            Assert.That(hud.PickupAge,Is.EqualTo(at+.5f).Within(.001f));
            hud.BeginChase(new ChaseTuning {NodeSpacing=100},new SnowTuning());
            Assert.AreEqual(0,hud.Nodes.Count);
            hud.ShowFlight(f,default);
            Assert.AreEqual(25,hud.Nodes.Count);
            Assert.AreEqual(2,hud.PickupRank);
            Assert.AreEqual(1,hud.Nodes.AtRank(2));
            yield return null;
        }

        // 关闭上一局小地图，仍应在实际飞行中看到节点预告。暂停冻结同一读数，过旗即交给下一面。
        [UnityTest]
        public IEnumerator NodeCueFollowsTheDisplayedTravelWithoutARescueGoal()
        {
            var settings = GameAssets.Catalog.FlightCamera;
            float original = settings.NodeHintMetres;
            bool preview = settings.ShowForecast;
            try
            {
                settings.ShowForecast = true;
                settings.NodeHintMetres = RelayForecast.Range;
                var stage = game.GetComponent<ArcticStage>();
                var hud = game.GetComponent<FlightHud>();
                var draft = new RoundTuning();
                draft.Chase.NodeSpacing = 190;
                draft.Snow.TrackEnabled = 0;
                game.Audition(draft, "node-preview");
                yield return null;
                Assert.False(hud.UpcomingFlag.InStrip);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
                yield return WaitForPhase(RunPhase.Charging);
                yield return WaitForState(() => game.Frame.PhaseTime >= .96f, "test release");
                Assert.False(hud.UpcomingFlag.InBubble);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return WaitForPhase(RunPhase.Drop);
                Assert.False(hud.UpcomingFlag.InStrip);
                yield return WaitForState(() => hud.UpcomingFlag.Reveal == 1, "first node on the strip");
                var first = hud.UpcomingFlag;
                Assert.IsFalse(hud.Chase.Visible);
                Assert.AreEqual(1, first.Next);
                Assert.AreEqual(0, hud.Nodes.Count);
                Assert.AreEqual(190 - stage.ChaseProjection.Travel, first.Remaining, .001f);
                settings.NodeHintMetres = 0;
                Assert.True(hud.UpcomingFlag.InStrip);
                Assert.False(hud.UpcomingFlag.InBubble);
                settings.NodeHintMetres = first.Remaining - 1;
                Assert.False(hud.UpcomingFlag.InBubble);
                settings.NodeHintMetres = first.Remaining;
                Assert.True(hud.UpcomingFlag.InBubble);
                settings.NodeHintMetres = RelayForecast.Range;
                hud.PauseRequested();
                yield return null;
                var frozen = hud.UpcomingFlag;
                float phase = frozen.Phase(hud.DisplayedFrame.Time);
                for (int i = 0; i < 5; i++) yield return null;
                Assert.AreEqual(frozen, hud.UpcomingFlag);
                Assert.AreEqual(phase, hud.UpcomingFlag.Phase(hud.DisplayedFrame.Time));
                hud.PauseRequested();
                yield return WaitForState(() => hud.Nodes.Count == 1, "first flag collected");
                Assert.IsFalse(hud.UpcomingFlag.InStrip);
                Assert.AreEqual(first.Rank, hud.PickupRank);
                yield return WaitForState(() => hud.UpcomingFlag.InBubble, "next flag enters range");
                Assert.AreEqual(2, hud.UpcomingFlag.Next);
                hud.RestartRequested();
                yield return WaitForPhase(RunPhase.Ready);
                yield return null;
                Assert.False(hud.UpcomingFlag.InBubble);
                Assert.Zero(hud.Nodes.Count);
            }
            finally
            {
                settings.NodeHintMetres = original;
                settings.ShowForecast = preview;
            }
        }

        // Flow: workbench audition -> real Space input -> stage and audio, with no pre-existing personal record.
        [UnityTest]
        public IEnumerator SnowPreviewCrossesOnceFreezesOnPauseAndClearsOnRetry()
        {
            var stage = game.GetComponent<ArcticStage>();
            var draft = new RoundTuning();
            draft.Snow.ApproachMetres = 60;
            draft.Snow.PassSeconds = .6f;
            draft.Snow.TrackLength = 6.5f;
            draft.Snow.SkimStartHeight = 15;
            draft.Snow.SkimFullHeight = 13;
            var hud = game.GetComponent<FlightHud>();
            int boosts = 0;
            void Watch(RunFrame f, RunEvent e)
            {
                if (e.Kind == EventKind.SnowBurst) boosts++;
            }
            game.Fact += Watch;
            game.Audition(draft, "snow-preview", 120);
            yield return null;
            Assert.Zero(stage.Snow.Target);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return WaitForPhase(RunPhase.Charging);
            yield return WaitForState(() => game.Frame.PhaseTime >= .96f, "test release");
            Assert.Zero(stage.Snow.Target);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return WaitForPhase(RunPhase.Drop);
            Assert.Zero(stage.Snow.Target);
            yield return WaitForState(() => stage.Snow.Approach > .86f, "rescue partner approaching");
            Assert.AreEqual(120, stage.Snow.Target);
            Assert.True(hud.Chase.HasGoal && hud.Chase.Visible);
            Assert.False(hud.Chase.Passed);
            Assert.False(stage.Snow.Passed);
            var print = GameObject.Find("Rescue pit");
            Assert.IsNotNull(print);
            Assert.That(print.transform.position.x, Is.EqualTo(120 + draft.Flight.PivotUp).Within(.001f));
            Assert.IsNotNull(GameObject.Find("Rescue partner"));
            Assert.IsNull(print.GetComponent<Collider>());
            yield return WaitForState(() => stage.Snow.Passed, "real first crossing");
            Assert.AreEqual(1, boosts);
            Assert.True(game.Frame.Chase.Active(game.Frame.Time));
            Assert.True(hud.Chase.Passed && hud.Chase.Boosting);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            var skim = System.Array.Find(game.GetComponents<AudioSource>(), s => s.clip && s.clip.name == "Skim");
            Assert.IsNotNull(skim);
            Assert.Greater(skim.volume, .01f);
            yield return WaitForState(() => stage.Snow.Opacity < .95f, "the pass label starts fading");
            game.GetComponent<FlightHud>().PauseRequested();
            yield return null;
            float paused = stage.Snow.Opacity;
            var pausedJet = hud.Chase;
            var anchor = stage.ChaseProjection;
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(paused, stage.Snow.Opacity);
            Assert.AreEqual(pausedJet, hud.Chase);
            Assert.That(Vector2.Distance(anchor.Body, stage.ChaseProjection.Body), Is.LessThan(.0001f));
            Assert.That(Vector2.Distance(anchor.Trail, stage.ChaseProjection.Trail), Is.LessThan(.0001f));
            game.GetComponent<FlightHud>().PauseRequested();
            yield return WaitForState(() => stage.Snow.Opacity == 0, "pass fade finished");
            Assert.True(stage.Snow.Passed);
            game.GetComponent<FlightHud>().RestartRequested();
            yield return null;
            Assert.Zero(stage.Snow.Target);
            Assert.Zero(skim.volume);
            Assert.False(hud.Chase.Boosting || hud.Chase.Visible);
            Assert.False(print.activeSelf);

            // The editor's simulated distance is one-shot. Even a real flight after restart must not inherit it.
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return WaitForPhase(RunPhase.Charging);
            yield return WaitForState(() => game.Frame.PhaseTime >= .96f, "second release");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return WaitForState(() => game.Frame.Distance > 145, "second approach");
            Assert.Zero(stage.Snow.Target);
            Assert.AreEqual(1, boosts);
            Assert.True(hud.Chase.Visible && !hud.Chase.HasGoal);
            Assert.False(game.Frame.Chase.Started);
            game.Fact -= Watch;
            Assert.False(print.activeSelf);
        }

        IEnumerator WaitForPhase(RunPhase expected) =>
            WaitForState(() => game.Frame.Phase == expected, expected.ToString());

        // A queue event must pass two independent stages before most phases change. Timeout diagnostics
        // separate missing game focus/device routing from a stalled fixed-step simulation.
        IEnumerator WaitForState(System.Func<bool> predicate, string expected)
        {
            float startFixed = Time.fixedTime, end = Time.realtimeSinceStartup + 12;
            while (!predicate() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(predicate(),
                $"Expected {expected}; phase={game.Frame.Phase} t={game.Frame.Time:F3}; fixed advanced " +
                $"{Time.fixedTime - startFixed:F3}s; active keyboard={Keyboard.current == keys}, enabled={keys.enabled}, " +
                $"Space={keys.spaceKey.isPressed}, A={keys.aKey.isPressed}, D={keys.dKey.isPressed}, focused={Application.isFocused}");
        }
    }
}
