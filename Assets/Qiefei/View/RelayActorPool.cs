using System;
using System.Collections.Generic;
using UnityEngine;

namespace Qiefei
{
    // Visible instances are keyed by the same course index as collision. A held actor can outlive its query window.
    internal sealed class RelayActorPool
    {
        readonly Dictionary<int, RelayActorVisual> active = new Dictionary<int, RelayActorVisual>();
        readonly Dictionary<AnimalKind, Stack<RelayActorVisual>> free = new Dictionary<AnimalKind, Stack<RelayActorVisual>>();
        readonly HashSet<int> visible = new HashSet<int>();
        readonly List<int> departing = new List<int>();
        readonly Transform parent;
        readonly ICourse course;
        readonly ActorPrefabCatalog catalog;
        readonly RoundTuning defaults = new RoundTuning();
        float previousTime = -1;
        RunPhase previousPhase;

        internal RelayActorPool(Transform parent, ICourse course, ActorPrefabCatalog catalog)
        {
            this.catalog = catalog;
            this.parent = parent;
            this.course = course;
        }

        // 可见范围和每只动物的朝向共用实际相机投影，换屏宽或回放不依赖额外时钟。
        internal void Present(RunFrame frame, in DollyLens lens, Vector3 contact)
        {
            float center = lens.FocusX + lens.ShiftX;
            float halfWidth = lens.HalfWidth * lens.ScaleAt(1.5f);
            visible.Clear();
            if (frame.Time < previousTime || (frame.Phase == RunPhase.Ready && previousPhase != RunPhase.Ready)) ReleaseInvisible();
            previousPhase = frame.Phase;
            previousTime = frame.Time;
            int first = Math.Max(0, course.FirstNear(center - halfWidth - 5));
            float right = center + halfWidth + 5;
            int end = course is ICourseBounds bounds ? bounds.EndNear(right) : int.MaxValue;
            for (int index = first; index < end; index++)
            {
                var spec = course.ActorAt(index, frame.Time);
                if (spec.Kind == AnimalKind.None || (end == int.MaxValue && spec.X > right + 16)) break;
                if (spec.X >= center - halfWidth - 5 && spec.X <= right) Show(spec, frame, contact, lens);
            }
            if ((frame.Phase == RunPhase.Held || frame.Phase == RunPhase.Stacked) && !visible.Contains(frame.HolderIndex))
                Show(course.ActorAt(frame.HolderIndex, frame.Time), frame, contact, lens);
            ReleaseInvisible();
        }

        void Show(ActorSpec spec, RunFrame frame, Vector3 contact, in DollyLens lens)
        {
            if (spec.Kind == AnimalKind.None) return;
            visible.Add(spec.Index);
            if (!active.TryGetValue(spec.Index, out var visual) || visual.Kind != spec.Kind)
            {
                if (visual != null) Release(visual);
                visual = free.TryGetValue(spec.Kind, out var pool) && pool.Count > 0 ? pool.Pop() : Create(spec.Kind);
                active[spec.Index] = visual;
                ArcticStage.Toggle(visual.Root, true);
            }
            var profile = course is IRelayCourse tuned ? tuned.Profile(spec.Kind) : defaults.Animal(spec.Kind);
            // Jump: RelayActorVisual 在采样手脚之前安放外层，模板内精确追踪挂点。
            visual.Sample(spec, frame, profile.HoldSeconds, contact, lens);
        }

        void ReleaseInvisible()
        {
            departing.Clear();
            foreach (var item in active)
                if (!visible.Contains(item.Key)) departing.Add(item.Key);
            foreach (int id in departing)
            {
                Release(active[id]);
                active.Remove(id);
            }
        }

        void Release(RelayActorVisual visual)
        {
            visual.Recycle();
            if (!free.TryGetValue(visual.Kind, out var pool)) free[visual.Kind] = pool = new Stack<RelayActorVisual>();
            pool.Push(visual);
        }

        RelayActorVisual Create(AnimalKind kind)
        {
            string role = kind switch
            {
                AnimalKind.Elephant => "Elephant",
                AnimalKind.Giraffe => "Giraffe",
                AnimalKind.Runner => "Runner",
                AnimalKind.Penguin => "RelayPenguin",
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            return new RelayActorVisual(parent, role, kind, catalog);
        }

        internal void Dispose()
        {
            foreach (var actor in active.Values) actor.Dispose();
            foreach (var pool in free.Values)
                foreach (var actor in pool) actor.Dispose();
        }
    }
}
