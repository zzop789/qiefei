using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Shared coordinate conversion for the four course actors. Each species owns its geometry and pose.
    internal abstract class RelayActorVisual
    {
        internal AnimalKind Kind { get; }
        internal Transform Root { get; }

        protected RelayActorVisual(Transform parent, AnimalKind kind)
        {
            Kind = kind;
            Root = ArcticStage.Group(parent, kind.ToString());
        }

        internal abstract void Present(ActorSpec actor, RunFrame frame);

        protected static bool IsHolding(ActorSpec actor, RunFrame frame)
        {
            return frame.HolderIndex == actor.Index &&
                   (frame.Phase == RunPhase.Held || frame.Phase == RunPhase.Stacked);
        }

        // Feet stay on the ground. World owns the waiting anchor and Flight owns the captured pivot.
        protected Vector3 PositionAtAnchor(ActorSpec actor, RunFrame frame, float bodyOffset, out bool held)
        {
            held = IsHolding(actor, frame);
            Root.localPosition = V(actor.X - bodyOffset, 0, .1f);
            Vector3 target = held ? V(frame.X, frame.Y, -.25f) : V(actor.X, actor.Y, -.10f);
            return target - Root.localPosition;
        }

        // All extendable mesh links are authored with length one along local +X.
        protected static void Stretch(Transform link, Vector3 start, Vector3 end)
        {
            Vector3 direction = end - start;
            link.localPosition = start;
            link.localRotation = Quaternion.FromToRotation(Vector3.right, direction.normalized);
            link.localScale = V(direction.magnitude, 1, 1);
        }
    }
}
