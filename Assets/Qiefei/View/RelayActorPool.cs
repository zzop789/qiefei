using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: stage -> visible course interval -> pooled species visuals. Destroying the stage owns the pool roots.
    internal sealed class RelayActorPool
    {
        private const int Capacity = 16;
        private readonly RelayActorVisual[] actors = new RelayActorVisual[Capacity];
        private readonly bool[] visible = new bool[Capacity];
        private readonly ArcticStage stage;
        private readonly Transform parent;
        private readonly ICourse course;

        internal RelayActorPool(ArcticStage stage, Transform parent, ICourse course)
        {
            this.stage = stage;
            this.parent = parent;
            this.course = course;
        }

        internal void Present(RunFrame frame, float center, float halfWidth)
        {
            Array.Clear(visible, 0, visible.Length);
            int first = course.FirstNear(center - halfWidth - 5);
            for (int i = 0; i < Capacity; i++)
            {
                ActorSpec actor = course.ActorAt(first + i, frame.Time);
                if (actor.Kind == AnimalKind.None) continue;
                if (actor.X > center + halfWidth + 10 && actor.Index != frame.HolderIndex) break;
                if (actor.X < center - halfWidth - 16 && actor.Index != frame.HolderIndex) continue;
                int slot = actor.Index % Capacity;
                var visual = actors[slot];
                if (visual == null || visual.Kind != actor.Kind)
                {
                    if (visual != null) UnityEngine.Object.Destroy(visual.Root.gameObject);
                    visual = actors[slot] = CreateVisual(actor.Kind);
                }
                visible[slot] = true;
                ArcticStage.Toggle(visual.Root, true);
                visual.Present(actor, frame);
            }
            for (int i = 0; i < Capacity; i++)
                if (!visible[i] && actors[i] != null) ArcticStage.Toggle(actors[i].Root, false);
        }

        // Jump: the six actor entry points live under Actors/<actor>/Scripts; opening actors are owned by Stage.
        private RelayActorVisual CreateVisual(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Elephant: return new ElephantVisual(stage, parent);
                case AnimalKind.Giraffe: return new GiraffeVisual(stage, parent);
                case AnimalKind.Runner: return new RunnerVisual(stage, parent);
                case AnimalKind.Penguin: return new RelayPenguinVisual(stage, parent);
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "No visual for this course actor.");
            }
        }
    }
}
