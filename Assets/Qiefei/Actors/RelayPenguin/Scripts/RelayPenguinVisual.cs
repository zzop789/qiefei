using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The lower penguin owns its shape and the visible slide endpoint of its current pooled instance.
    internal sealed class RelayPenguinVisual : RelayActorVisual
    {
        internal const string AssetKey = "actor.relay-penguin";
        private readonly Transform body;
        private int previousIndex = -1;
        private float previousTime, stackEnd;
        private bool moved;

        internal RelayPenguinVisual(ArcticStage stage, Transform parent) : base(parent, AnimalKind.Penguin)
        {
            body = stage.Part(Root, "Relay penguin", Body, AssetKey);
        }

        internal override void Present(ActorSpec actor, RunFrame frame)
        {
            // Keep the lower penguin at its release position until this slot is recycled or play restarts.
            if (previousIndex != actor.Index || frame.Time < previousTime || frame.Phase == RunPhase.Ready)
                moved = false;
            previousIndex = actor.Index;
            previousTime = frame.Time;
            if (IsHolding(actor, frame))
            {
                stackEnd = Mathf.Lerp(actor.X, frame.X - .10f, Mathf.Clamp01(frame.PhaseTime / .13f));
                moved = true;
            }
            Root.localPosition = V(moved ? stackEnd : actor.X, .27f, .10f);
            body.localScale = V(1.08f, .87f, 1);
        }

        private static void Body(ArcticMesh m)
        {
            PenguinBody(m, 0x355869);
            m.Rod(V(.11f,.01f,0), V(.09f,.09f,0), .275f, .28f, Aqua, 10);
        }
    }
}
