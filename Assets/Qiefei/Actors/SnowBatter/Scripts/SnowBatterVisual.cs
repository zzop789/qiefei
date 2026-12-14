using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The presenter publishes the launch arc. A template may use a prop driver or a fully authored clip.
    internal sealed class SnowBatterVisual
    {
        readonly ActorAnimator motion;

        internal SnowBatterVisual(Transform parent, ActorPrefabCatalog catalog)
        {
            motion = new ActorAnimator("SnowBatter", parent, catalog);
        }

        internal void Present(RunFrame frame)
        {
            Vector3 pivot = V(PenguinRun.BatPivotX, PenguinRun.BatPivotY, -.53f);
            motion.Root.localPosition = V(pivot.x, 0) + motion.Template.offset;
            if (frame.Phase == RunPhase.Ready) motion.Sample(ActorAction.Idle, 0);
            else if (frame.Phase == RunPhase.Drop && frame.Swing == 0) motion.Sample(ActorAction.Charge, frame.Charge);
            else if (frame.Swing < 1) motion.Sample(ActorAction.Swing, frame.Swing);
            else motion.Sample(frame.Phase == RunPhase.Miss ? ActorAction.Miss : ActorAction.Recover, frame.PhaseTime * 2);
            PenguinRun.BatTip(frame.Swing, out float x, out float y);
            motion.Contact(V(x, y, pivot.z), pivot, frame.Swing, false);
        }

        internal void Dispose() => motion.Dispose();
    }
}
