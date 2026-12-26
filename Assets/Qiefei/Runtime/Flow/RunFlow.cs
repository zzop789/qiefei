using System;
using System.Collections.Generic;

namespace Qiefei
{
    // Flow: keyboard and HUD intent -> round lifecycle -> exactly one Rules update per unpaused fixed tick.
    // This object owns the edge queue and previous committed frame; Rules owns the simulated penguin.
    internal sealed class RunFlow
    {
        readonly PenguinRun run;
        readonly Queue<bool> edges = new Queue<bool>();
        bool primaryDown;
        // Flight uses a single press edge, independent of the charge button's press/release queue.
        bool stuntRequested;
        internal RunFrame Frame => run.Frame;
        internal RunFrame Previous { get; private set; }
        internal bool Paused { get; private set; }
        internal IReadOnlyList<RunEvent> Events => run.Events;
        internal event Action PresentationReset;
        internal event Action StartingRound;
        // BeginLayout 在 Restart 时准备下一局目标。取消一次蓄力仍用同一局的目标。
        internal ChaseGoal NextGoal { private get; set; }

        internal RunFlow(ICourse course, FlightSettings settings, ChaseGoal goal = default)
        {
            NextGoal = goal;
            run = new PenguinRun(course, settings, goal);
            Previous = run.Frame;
        }

        internal void Press()
        {
            if (Paused) return;
            if (Frame.Phase == RunPhase.Miss || Frame.Phase == RunPhase.Finished) Restart();
            if (Frame.Phase != RunPhase.Ready && Frame.Phase != RunPhase.Charging)
            {
                // An edge while empty, falling or carried must never fire after a turn or release.
                stuntRequested = Frame.Stunts.Available != StuntAction.None;
                return;
            }
            primaryDown = true;
            edges.Enqueue(true);
        }

        internal void Release()
        {
            if (!primaryDown) return;
            primaryDown = false;
            if (!Paused) edges.Enqueue(false);
        }

        internal void Restart()
        {
            StartingRound?.Invoke();
            primaryDown = false;
            run.Reset(NextGoal);
            Paused = false;
            ResetInputAndPresentation();
        }

        internal void TogglePause()
        {
            if (Frame.Phase == RunPhase.Ready || Frame.Phase == RunPhase.Miss || Frame.Phase == RunPhase.Finished) return;
            Paused = !Paused;
            // A release during pause cancels only the charge. Keep the same seed and never queue a free swing.
            if (!Paused && Frame.Phase == RunPhase.Charging && !primaryDown)
            {
                run.Reset();
                ResetInputAndPresentation();
                return;
            }
            // Keep both committed poses until the first resumed physics step. Replacing Previous
            // here would skip one whole picture of fast flight on top of the normal frame advance.
            edges.Clear();
            stuntRequested = false;
            PresentationReset?.Invoke();
        }

        // Clearing transient input and presentation history prevents old releases or poses leaking across retries.
        void ResetInputAndPresentation()
        {
            edges.Clear();
            stuntRequested = false;
            Previous = run.Frame;
            PresentationReset?.Invoke();
        }

        internal bool Step(float dt, float tilt, out RunInput consumed)
        {
            consumed = default;
            if (Paused) return false;
            consumed.Tilt = Math.Max(-1f, Math.Min(1f, tilt));
            // Coalesce pointer and keyboard edges arriving before this tick. Holding Space cannot repeat.
            consumed.Pressed = stuntRequested;
            stuntRequested = false;
            // One press followed by its release fits in a single step. A release followed by a press spans two.
            if (edges.Count > 0)
            {
                if (edges.Dequeue())
                {
                    consumed.Pressed = true;
                    if (edges.Count > 0 && !edges.Peek())
                    {
                        edges.Dequeue();
                        consumed.Released = true;
                    }
                }
                else consumed.Released = true;
            }
            Previous = run.Frame;
            run.Step(dt, consumed);
            return true;
        }
    }
}
