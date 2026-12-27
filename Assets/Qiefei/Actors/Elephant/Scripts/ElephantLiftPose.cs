using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 前腿、头和胸一起抬起，两只后脚留在原处。象鼻控制器随后对准主角。
    // 绑定专用的姿势骨，不改变动物的规则锚点、接住高度或发射时刻。
    [DisallowMultipleComponent, RequireComponent(typeof(GripCurvePose))]
    public sealed class ElephantLiftPose : ActorPoseDriver
    {
        [Tooltip("躯干支撑骨和两根落地骨，均位于模板内部。")]
        public Transform body, nearFoot, farFoot;
        [Tooltip("模板中的髋部支点，单位米。")]
        public Vector3 hip = new Vector3(-.68f, .72f, 0);
        [Tooltip("横轴是抓取挂点的高度，纵轴是象身上扬的角度。")]
        public AnimationCurve lift = new AnimationCurve(new Keyframe(.83f, 0), new Keyframe(1.7f, 10),
            new Keyframe(2.84f, 21), new Keyframe(4.12f, 28));

        [Tooltip("鼻尖贴近面颊时把头让到企鹅身后。横轴是挂点在模板中的横坐标，纵轴是后仰角度。")]
        public AnimationCurve giveRoom = new AnimationCurve(new Keyframe(1.2f, 41),
            new Keyframe(1.57f, 28), new Keyframe(2.12f, 0));

        [Tooltip("企鹅接近时的预备后仰角。横轴为企鹅高度，纵轴为角度。")]
        public AnimationCurve ready = new AnimationCurve(new Keyframe(.45f, 0),
            new Keyframe(1.15f, 19), new Keyframe(2.14f, 36), new Keyframe(3.72f, 27));

        struct Anchor
        {
            readonly Transform node;
            readonly Vector3 position;
            readonly Quaternion rotation;

            internal Anchor(Transform root, Transform node)
            {
                this.node = node;
                position = root.InverseTransformPoint(node.position);
                rotation = Quaternion.Inverse(root.rotation) * node.rotation;
            }

            internal void Restore(Transform root) => Set(root, Vector3.zero, Quaternion.identity);

            internal void Set(Transform root, Vector3 pivot, Quaternion turn)
            {
                node.SetPositionAndRotation(root.TransformPoint(pivot + turn * (position - pivot)),
                    root.rotation * turn * rotation);
            }
        }

        Anchor spine, near, far;
        float tilt;
        bool initialized;

        public override void ValidateRig()
        {
            var grip = GetComponent<GripCurvePose>();
            if (!body || body == transform || !body.IsChildOf(transform) || !nearFoot || !farFoot ||
                nearFoot == farFoot || nearFoot == body || farFoot == body || !nearFoot.IsChildOf(body) ||
                !farFoot.IsChildOf(body) || !grip || grip.joints == null || grip.joints.Length == 0 ||
                !grip.joints[0] || !grip.joints[0].IsChildOf(body) ||
                lift == null || lift.length < 2 || giveRoom == null || giveRoom.length < 2 || ready == null || ready.length < 2)
                throw new InvalidOperationException(name + " 请指定躯干、两根独立后脚骨和抬身曲线");
        }

        void Awake()
        {
            if (!body || !nearFoot || !farFoot) return;
            spine = new Anchor(transform, body);
            near = new Anchor(transform, nearFoot);
            far = new Anchor(transform, farFoot);
            initialized = true;
        }

        void Lean(float angle)
        {
            spine.Set(transform, hip, Quaternion.AngleAxis(angle, Vector3.forward));
            near.Restore(transform);
            far.Restore(transform);
        }

        public override void PrepareContact(in ActorContact contact)
        {
            if (!initialized) Awake();
            if (!initialized) return;
            if (contact.Holding)
            {
                float close = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.33f, 1.22f, contact.Target.y));
                tilt = Mathf.Max(lift.Evaluate(contact.Target.y), giveRoom.Evaluate(contact.Target.x) * close);
            }
            float angle = tilt * (contact.Holding ? 1 : Mathf.Clamp01(contact.GripFade));
            if (contact.ApproachWeight > 0)
                angle = ready.Evaluate(contact.ApproachHeight) * contact.ApproachWeight;
            Lean(angle);
        }

        public override void Apply(in ActorContact contact) { }

        public override void ResetPose()
        {
            tilt = 0;
            if (initialized) Lean(0);
        }
    }
}
