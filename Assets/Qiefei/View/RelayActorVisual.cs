using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Shared coordinate conversion for the four course actors. Each species owns its geometry and pose.
    internal abstract class RelayActorVisual
    {
        internal AnimalKind Kind { get; }
        internal Transform Root { get; }

        readonly ActorAnimator animation;
        bool wasHeld;
        float releasedAt = float.NegativeInfinity;
        protected float HoldProgress { get; private set; }

        protected RelayActorVisual(Transform parent, string role, AnimalKind kind)
        {
            Kind = kind;
            animation = new ActorAnimator(role, parent);
            Root = animation.Root;
        }

        // Sync the authored torso and recovery pose first. Species then align their limbs to the rule anchor.
        internal void Sample(ActorSpec actor, RunFrame frame, float holdSeconds)
        {
            bool held = IsHolding(actor, frame);
            HoldProgress = held ? Mathf.Clamp01(frame.PhaseTime / Mathf.Max(.001f, holdSeconds)) : 0;
            if (wasHeld && !held) releasedAt = frame.Time;
            wasHeld = held;
            if (held)
            {
                float t = HoldProgress;
                string carry = Kind == AnimalKind.Elephant ? "Coil" : Kind == AnimalKind.Giraffe ? "Sweep" :
                    Kind == AnimalKind.Runner ? "Carry" : "Stack";
                if (t < .2f) animation.Sample("Catch", t / .2f);
                else animation.Sample(carry, (t - .2f) / .8f);
            }
            else if (frame.Time - releasedAt < .18f) animation.Sample("Release", (frame.Time - releasedAt) / .18f);
            else if (frame.Time - releasedAt < .46f) animation.Sample("Recover", (frame.Time - releasedAt - .18f) / .28f);
            else animation.Sample(Kind == AnimalKind.Runner ? "Run" : "Idle", Mathf.Repeat(frame.Time + actor.Index * .13f, 1));
            Present(actor, frame);
        }

        internal void Recycle()
        {
            wasHeld = false;
            releasedAt = float.NegativeInfinity;
            animation.ResetPose();
            ArcticStage.Toggle(Root, false);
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
