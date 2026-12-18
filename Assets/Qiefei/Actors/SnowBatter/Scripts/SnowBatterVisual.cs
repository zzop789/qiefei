using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The presenter publishes the launch arc. A template may use a prop driver or a fully authored clip.
    internal sealed class SnowBatterVisual
    {
        readonly ActorAnimator motion;
        // The overlay follows the wrapper placement and does not require a particular bone or mesh.
        internal Vector3 MeterAnchor => V(PenguinRun.BatPivotX, 2.72f) + motion.Template.offset;

        internal SnowBatterVisual(Transform parent, ActorPrefabCatalog catalog)
        {
            motion = new ActorAnimator("SnowBatter", parent, catalog);
        }

        internal void Present(RunFrame frame)
        {
            Vector3 pivot = V(PenguinRun.BatPivotX, PenguinRun.BatPivotY, -.53f);
            motion.Root.localPosition = V(pivot.x, 0) + motion.Template.offset;
            if (frame.Phase == RunPhase.Ready) motion.Sample(ActorAction.Idle, 0);
            else if (frame.Phase == RunPhase.Charging || frame.Phase == RunPhase.Drop && frame.Swing == 0)
                motion.Sample(ActorAction.Charge, frame.Charge);
            else if (frame.Phase == RunPhase.Miss) motion.Sample(ActorAction.Miss, 1);
            else if (frame.Swing < 1) motion.Sample(ActorAction.Swing, frame.Swing);
            else motion.Sample(ActorAction.Recover, frame.PhaseTime * 2);
            PenguinRun.BatTip(frame.Swing, out float x, out float y);
            // Wind back the optional prop while aiming. Rejoin the rule arc before the tip can reach the bird.
            // A template with authored animation and no contact driver is untouched.
            if (frame.Charge > 0 && frame.Swing < .28f && frame.Phase != RunPhase.Miss)
            {
                float windup = frame.Charge * (1f - Mathf.SmoothStep(0, 1, frame.Swing / .28f));
                Vector3 tip = Quaternion.Euler(0, 0, -107f * windup) * V(x - pivot.x, y - pivot.y);
                x = pivot.x + tip.x;
                y = pivot.y + tip.y;
            }
            motion.Contact(V(x, y, pivot.z), pivot, frame.Swing, false);
        }

        internal void Dispose() => motion.Dispose();
    }
}
