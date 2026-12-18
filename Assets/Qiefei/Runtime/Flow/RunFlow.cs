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
        internal RunFrame Frame => run.Frame;
        internal RunFrame Previous { get; private set; }
        internal bool Paused { get; private set; }
        internal IReadOnlyList<RunEvent> Events => run.Events;
        internal event Action PresentationReset;
        internal event Action StartingRound;

        internal RunFlow(ICourse course, FlightSettings settings)
        {
            run = new PenguinRun(course, settings);
            Previous = run.Frame;
        }

        internal void Press()
        {
            if (Paused) return;
            if (Frame.Phase == RunPhase.Miss || Frame.Phase == RunPhase.Finished) Restart();
            primaryDown = true;
            edges.Enqueue(true);
        }

        internal void Release()
        {
            primaryDown = false;
            if (!Paused) edges.Enqueue(false);
        }

        internal void Restart()
        {
            StartingRound?.Invoke();
            primaryDown = false;
            run.Reset();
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
            PresentationReset?.Invoke();
        }

        // Clearing transient input and presentation history prevents old releases or poses leaking across retries.
        void ResetInputAndPresentation()
        {
            edges.Clear();
            Previous = run.Frame;
            PresentationReset?.Invoke();
        }

        internal bool Step(float dt, float tilt, out RunInput consumed)
        {
            consumed = default;
            if (Paused) return false;
            consumed.Tilt = Math.Max(-1f, Math.Min(1f, tilt));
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
