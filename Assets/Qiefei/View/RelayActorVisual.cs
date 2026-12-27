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

        // 角色外层只读透视镜头，模板内部的录制姿态与接触动作仍可替换。
        internal void Sample(ActorSpec actor, RunFrame frame, float holdSeconds, Vector3 contact, in DollyLens lens)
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
            // 偏轴透视下相机位于主角正侧面。以每只动物自身的水平视线朝向镜头，不能俯仰脚底。
            Vector3 point = Root.localPosition;
            // 离轴水平投影宽度增加 1/cos(yaw)。用逆因子抵消，屏幕边缘也与正侧面同宽。
            var normal = new Vector3(point.x - lens.FocusX, 0, point.z - lens.CameraZ).normalized;
            Root.localRotation = Quaternion.LookRotation(normal);
            Root.localScale = new Vector3(normal.z, 1f, 1f);
            if (held)
            {
                if (progress < .2f) motion.Sample(ActorAction.Catch, progress / .2f);
                else motion.Sample(ActorAction.Hold, (progress - .2f) / .8f);
            }
            else if (sinceRelease < .18f) motion.Sample(ActorAction.Release, sinceRelease / .18f);
            else if (sinceRelease < .46f) motion.Sample(ActorAction.Recover, (sinceRelease - .18f) / .28f);
            else motion.Sample(ActorAction.Idle, Mathf.Repeat(frame.Time + actor.Index * .13f, 1));

            var target = held ? contact : V(actor.X, actor.Y, -.10f);
            float fade = held ? 0 : 1 - Mathf.SmoothStep(0, 1, sinceRelease / .18f);
            // 预备动作只读取当前来向。这里不查碰撞、不启动抓取，也不提前移动赛道锚点。
            float ready = 0;
            if (sinceRelease >= .46f && (frame.Phase == RunPhase.Flight || frame.Phase == RunPhase.Slide))
            {
                float lead = Mathf.Clamp(frame.Vx * .16f, 2, 16);
                float near = Mathf.Max(.6f, actor.Radius + .3f);
                float dx = actor.X - frame.X;
                float side = Mathf.InverseLerp(near + lead, near, dx) * Mathf.InverseLerp(-lead, 0, dx);
                float low = Mathf.InverseLerp(actor.Y + near + .85f, actor.Y + near, frame.Y);
                ready = Mathf.SmoothStep(0, 1, side * low);
            }
            motion.Contact(target, V(actor.X, actor.Y), progress, held, gripFade: fade,
                approachWeight: ready, approachHeight: frame.Y - point.y);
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
