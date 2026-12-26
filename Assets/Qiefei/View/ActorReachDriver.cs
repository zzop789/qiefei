using System;
using UnityEngine;

namespace Qiefei
{
    // Optional adapters for independent prop controls. A skeletal character can provide its own ActorPoseDriver.
    [DisallowMultipleComponent]
    public sealed class ActorReachDriver : ActorPoseDriver
    {
        public enum Constraint { Pin, Aim, TwoLinks, Neck }
        public Constraint constraint;
        [Tooltip("接力时才对齐挂点。未接住、抛出和恢复阶段由模板动画摆放末端。需要模板的非接触动作包含末端曲线。")]
        public bool onlyWhileHolding;
        [Tooltip("末端控制对象。Pin 可用任意嵌套层级，其余模式为沿 +X 制作的平级控制对象。")]
        public Transform tip;
        public Transform first;
        [Tooltip("Pin 可选。指定末端下面的接触挂点，保留末端自身的旋转和缩放。")]
        public Transform pinSocket;
        public Vector3 shoulder, bend, curl, joint;
        [Tooltip("抓住时双段关节的额外偏移，按接住进度渐入，单位为米。")]
        public Vector3 heldBend;
        [Min(.001f)] public float linkLength = 1f;

        public override void ValidateRig()
        {
            bool Direct(Transform t) => t && t.parent == transform;
            if (!tip || tip == transform || !tip.IsChildOf(transform))
                throw new InvalidOperationException(name + " 需要模板内部的末端控制对象");
            if (constraint == Constraint.Pin && pinSocket && !pinSocket.IsChildOf(tip))
                throw new InvalidOperationException(name + " 的 Pin 挂点必须位于受控末端内部");
            if (constraint != Constraint.Pin && !Direct(tip))
                throw new InvalidOperationException(name + " 的 +X 控制对象应直接位于模板根下");
            if ((constraint == Constraint.TwoLinks || constraint == Constraint.Neck) &&
                (!Direct(first) || first == tip || !(linkLength > 0)))
                throw new InvalidOperationException(name + " 需要两个独立控制对象和有效的原长");
        }

        public override void Apply(in ActorContact c)
        {
            // 有待机曲线的象鼻、长颈和手臂只在接住时求解。球棒和原有自定义控制器依旧独立。
            if (onlyWhileHolding && !c.Holding) return;
            switch (constraint)
            {
                case Constraint.Pin:
                    var offset = pinSocket ? pinSocket.position - tip.position : Vector3.zero;
                    tip.position = transform.TransformPoint(c.Target) - offset;
                    break;
                case Constraint.Aim:
                    tip.localPosition = c.Origin;
                    var d = c.Target - c.Origin;
                    tip.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    break;
                case Constraint.TwoLinks:
                    var elbow = (shoulder + c.Target) * .5f + bend + curl * Mathf.Sin(Mathf.PI * c.Progress);
                    if (c.Holding) elbow += heldBend * Mathf.SmoothStep(0, 1, c.Progress * 6);
                    Stretch(first, shoulder, elbow);
                    Stretch(tip, elbow, c.Target);
                    break;
                case Constraint.Neck:
                    tip.localPosition = c.Target;
                    Stretch(first, shoulder, c.Target + tip.localRotation * joint);
                    break;
            }
        }

        void Stretch(Transform link, Vector3 from, Vector3 to)
        {
            var direction = to - from;
            link.localPosition = from;
            link.localRotation = Quaternion.FromToRotation(Vector3.right, direction.normalized);
            link.localScale = new Vector3(direction.magnitude / linkLength, 1, 1);
        }
    }
}
