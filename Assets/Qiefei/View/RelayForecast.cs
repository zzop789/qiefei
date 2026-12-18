using System;

namespace Qiefei
{
    // Flow: the displayed course sample -> an ordered strip of nearby anchors. This list predicts
    // neither catches nor trajectory. The same world anchors drive the animals and contact checks.
    public sealed class RelayForecast
    {
        public const float Range = 150f;
        readonly ActorSpec[] visible = new ActorSpec[10];
        public int Count { get; private set; }
        public ActorSpec this[int index] => visible[index];
        public float Origin { get; private set; }
        public bool Visible { get; private set; }

        // At cruise a target may cross the gameplay view in 0.3 s. Expose the next stretch early,
        // including the runner's current position and any parked carrier that has slid ahead.
        public void Sample(ICourse course, RunFrame frame, bool enabled)
        {
            Count = 0;
            Origin = frame.X;
            Visible = enabled && (frame.Phase == RunPhase.Flight || frame.Phase == RunPhase.Slide ||
                frame.Phase == RunPhase.Held || frame.Phase == RunPhase.Stacked);
            if (!Visible) return;
            int start = Math.Max(0, course.FirstNear(Origin));
            int end = course is ICourseBounds bounds ? bounds.EndNear(Origin + Range) : start + 40;
            for (int i = start; i < end; i++)
            {
                var actor = course.ActorAt(i, frame.Time);
                if (actor.Kind == AnimalKind.None) break;
                if (actor.X <= Origin || actor.X > Origin + Range || actor.Index == frame.HolderIndex) continue;
                int at = Count;
                while (at > 0 && actor.X < visible[at - 1].X)
                {
                    if (at < visible.Length) visible[at] = visible[at - 1];
                    at--;
                }
                if (at == visible.Length) continue;
                visible[at] = actor;
                Count = Math.Min(Count + 1, visible.Length);
            }
        }
    }
}
