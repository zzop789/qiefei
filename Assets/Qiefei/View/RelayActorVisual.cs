using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Flow: course index + phase -> common relay action -> optional prefab contact driver.
    internal sealed class RelayActorVisual
    {
        internal AnimalKind Kind { get; }
        internal Transform Root => motion.Root;
        readonly ActorAnimator motion;
        bool wasHeld;
        float releasedAt = float.NegativeInfinity;

        internal RelayActorVisual(Transform parent, string role, AnimalKind kind, ActorPrefabCatalog catalog)
        {
            Kind = kind;
            motion = new ActorAnimator(role, parent, catalog);
        }

        internal void Sample(ActorSpec actor, RunFrame frame, float holdSeconds, Vector3 contact)
        {
            bool held = frame.HolderIndex == actor.Index &&
                (frame.Phase == RunPhase.Held || frame.Phase == RunPhase.Stacked);
            float progress = held ? Mathf.Clamp01(frame.PhaseTime / Mathf.Max(.001f, holdSeconds)) : 0;
            if (wasHeld && !held) releasedAt = frame.Time;
            wasHeld = held;
            float sinceRelease = frame.Time - releasedAt;

            // Stacked transport follows the captured pivot. Other bodies stay at the course anchor.
            var position = V(actor.X, 0);
            if (held && Kind == AnimalKind.Penguin)
                position = Vector3.Lerp(position, V(frame.X, 0) + motion.Template.heldOffset, Mathf.Clamp01(frame.PhaseTime / .13f));
            Root.localPosition = position + motion.Template.offset;
            if (held)
            {
                if (progress < .2f) motion.Sample(ActorAction.Catch, progress / .2f);
                else motion.Sample(ActorAction.Hold, (progress - .2f) / .8f);
            }
            else if (sinceRelease < .18f) motion.Sample(ActorAction.Release, sinceRelease / .18f);
            else if (sinceRelease < .46f) motion.Sample(ActorAction.Recover, (sinceRelease - .18f) / .28f);
            else motion.Sample(ActorAction.Idle, Mathf.Repeat(frame.Time + actor.Index * .13f, 1));

            var target = held ? contact : V(actor.X, actor.Y, -.10f);
            motion.Contact(target, V(actor.X, actor.Y), progress, held);
        }

        internal void Recycle()
        {
            wasHeld = false;
            releasedAt = float.NegativeInfinity;
            motion.ResetPose();
            ArcticStage.Toggle(Root, false);
        }

        internal void Dispose() => motion.Dispose();
    }
}
