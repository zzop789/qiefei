using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The lower penguin owns its shape and the visible slide endpoint of its current pooled instance.
    internal sealed class RelayPenguinVisual : RelayActorVisual
    {
        internal const string AssetKey = "actor.relay-penguin";

        internal RelayPenguinVisual(Transform parent) : base(parent, "RelayPenguin", AnimalKind.Penguin)
        {

        }

        internal override void Present(ActorSpec actor, RunFrame frame)
        {
            float x = IsHolding(actor, frame)
                ? Mathf.Lerp(actor.X, frame.X - .10f, Mathf.Clamp01(frame.PhaseTime / .13f))
                : actor.X;
            Root.localPosition = V(x, .27f, .10f);
        }

        internal static void Body(ArcticMesh m)
        {
            PenguinBody(m, 0x355869);
            m.Rod(V(.11f,.01f,0), V(.09f,.09f,0), .275f, .28f, Aqua, 10);
        }
    }
}
