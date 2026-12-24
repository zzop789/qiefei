using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Qiefei
{
    // A packaged acceptance trial never supplies poses or changes a seed, a gain or a course anchor.
    // Flow: -qiefei-check ... -qiefei-stunt <case> -> virtual keyboard -> DemoGame -> recorded evidence.
    public sealed partial class PlayerProof
    {
        readonly List<string> stuntSteps = new List<string>(1100);

        IEnumerator ExerciseStunt(string trial)
        {
            bool coast = trial == "coast", carry = trial == "carry", combo = trial == "combo";
            bool cut = trial == "cut", front = trial == "front", settle = trial == "settle";
            bool jump = trial == "hop" || combo || cut, flap = trial == "flap" || front;
            bool toEnd = Array.IndexOf(Environment.GetCommandLineArgs(), "-qiefei-to-end") >= 0;
            if (!coast && !carry && !jump && !flap && !settle && trial != "save")
            {
                Fail("Choose coast, save, settle, flap, front, hop, carry, combo or cut for -qiefei-stunt.");
                yield break;
            }
            Time.captureFramerate = 50;
            yield return null;
            if (!StartRecording()) yield break;
            // Optional diagnostic reads the same frames, without asking for an extra simulation step.
            var snow = TestStop(Environment.GetCommandLineArgs()) > 0 ? new SnowCapture(game) : null;
            int catches = 0, launches = 0, ready = 0, flaps = 0, hops = 0;
            int air = 0, slide = 0, tail = 0;
            bool retained = false;
            float partial = 0;
            int target = carry || combo || cut ? 2 : 1;
            void Observe(RunFrame frame, RunEvent fact)
            {
                if (fact.Kind == EventKind.Catch) catches++;
                if (fact.Kind == EventKind.Release)
                {
                    launches++;
                    if (launches == 1) retained = frame.Stunts.Points == StuntState.Cost;
                }
                if (fact.Kind == EventKind.StuntReady) ready++;
                if (fact.Kind == EventKind.WingFlap) flaps++;
                if (fact.Kind == EventKind.BellyHop) hops++;
            }
            void Next()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                var f = game.Frame;
                if (f.Phase == RunPhase.Ready || f.Phase == RunPhase.Charging && steps.Count - 1 < 52)
                    Keys(Key.Space);
                else if (coast || catches >= target)
                    Keys();
                else if (carry && launches == 0 && catches == 1)
                    Keys(Key.D); // Hold through the first catch to prove that steering and banking are independent.
                else if (f.Phase == RunPhase.Flight && f.LockRemaining <= 0 && !f.Stunts.SpentThisFlight)
                {
                    bool spendHere = flap || (combo || carry || cut) && launches == 1;
                    // Settle matches the flap trace exactly through the press, then simply coasts.
                    if (settle && f.Stunts.Points != 0) Keys();
                    else if (!spendHere || f.Stunts.Available != StuntAction.WingFlap) Keys(front ? Key.A : Key.D);
                    else if (carry && f.Vy >= -5f) Keys(Key.D);
                    else if (carry || air++ >= (combo ? 5 : 10)) Keys(Key.Space);
                    else Keys();
                }
                else if (jump && launches == 0 && f.Stunts.Available == StuntAction.BellyHop && slide++ == 22)
                    Keys(Key.Space);
                else Keys();
            }
            game.Fact += Observe;
            InputSystem.onBeforeUpdate += Next;
            var end = new WaitForEndOfFrame();
            try
            {
                // The safety limit only bounds the recorder. Nothing here ends or modifies a player's run.
                for (int i = 0; i < (toEnd ? 30000 : 1800) && !finished && !failed; i++)
                {
                    yield return end;
                    if (soundtrack != null) CaptureMedia();
                    var frame = game.Frame;
                    snow?.Sample(this, frame);
                    var s = frame.Stunts;
                    if (s.TurnFraction > .55f && s.Turns == 0) Still("turn");
                    if (launches == 1 && catches == 1) partial = Mathf.Max(partial, s.TurnFraction);
                    if (s.Available == StuntAction.WingFlap && frame.Time - s.FilledAt > .08f) Still("full");
                    if (s.Available == StuntAction.BellyHop) Still("slide");
                    if (s.SpentThisFlight && frame.Phase == RunPhase.Flight && frame.Time - s.UsedAt > .12f)
                        Still(s.LastUse == StuntAction.BellyHop ? "hop" : "flap");
                    if (catches <= target && frame.HolderIndex >= 0 && frame.PhaseTime > .12f) Still("caught-" + catches);
                    if (!toEnd && launches >= target && ++tail >= 42) break;
                    if (finished) Still("finish");
                }
            }
            finally
            {
                EndRecording();
                snow?.Save(directory);
                InputSystem.onBeforeUpdate -= Next;
                game.Fact -= Observe;
            }
            if (failed) yield break;
            var bank = game.Frame.Stunts;
            if (!hit || chargedTicks != 52 || launches < target || ready != (coast ? 0 : combo ? 2 : 1)
                || flaps != (flap || carry || combo ? 1 : 0) || hops != (jump ? 1 : 0)
                || flaps != bank.Flaps || hops != bank.Hops || (carry || trial == "save" || settle) && !retained
                || cut && partial < .9f || toEnd && !finished
                || bank.Points != (ready - flaps - hops) * StuntState.Cost)
            {
                Fail($"Stunt {trial} did not complete: ready={ready} flaps={flaps} hops={hops} releases={launches}");
                yield break;
            }
            facts.Add(FormattableString.Invariant(
                $"PASS stunt={trial} turns={bank.Turns} ready={ready} flaps={flaps} hops={hops} retained={retained} partial={partial:F3} finished={finished} frames={filmFrames}"));
            SaveEvidence();
            Debug.Log("QIEFEI_PLAYER_STUNT_PASSED " + trial);
            Application.Quit(0);
        }

        // Already called at end of frame. Captures do not introduce another input or simulation step.
        void Still(string label)
        {
            if (captures.Add(label)) SaveFrame(label);
        }
    }
}
