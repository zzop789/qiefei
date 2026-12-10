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
                yield return WaitForPhase(RunPhase.Drop);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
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
        public IEnumerator FlightReadsBothTiltDirectionsFromTheKeyboard()
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return WaitForPhase(RunPhase.Drop);
            // 0.96 seconds lies inside the authored hit window. Read the game clock rather than wall time.
            yield return WaitForState(() => game.Frame.PhaseTime >= 0.96f, "release point in drop");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return WaitForPhase(RunPhase.Flight);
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
                yield return WaitForPhase(RunPhase.Drop);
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
                yield return WaitForPhase(RunPhase.Miss);
                Assert.AreEqual(0, swings);
            }
            finally
            {
                game.Fact -= CountSwings;
            }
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
