using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 近侧手掌使用模板主挂点。远侧手从背后托住主角，只控制另一组骨骼。
    [DisallowMultipleComponent, RequireComponent(typeof(GripCurvePose))]
    public sealed class RunnerCarryPose : ActorPoseDriver
    {
        [Tooltip("远侧肩膀到手腕的同级控制骨，需与近侧手臂分开。")]
        public Transform[] support;
        [Tooltip("相对于主抓取点的托手偏移，使用模板局部坐标，单位米。")]
        public Vector3 palmOffset = new Vector3(.19f, -.112f, .765f);
        [Tooltip("远侧手臂的曲线控制柄，分别相对于肩部和手腕。")]
        public Vector3 fromShoulder = new Vector3(.04f, -.37f, .34f),
                       fromPalm = new Vector3(-.29f, -.10f, .071f);

        [Tooltip("专用的整体平移骨。高位接力时带动躯干与双腿跃起，不移动赛道锚点。")]
        public Transform body;
        [Tooltip("从这个高度起跳。低位和常态分别在胸前留出的水平距离，以米计。")]
        [Min(.1f)] public float jumpHeight = 1.57f;
        public Vector2 carryReach = new Vector2(.76f, 1.25f);

        [Tooltip("根据主角高度提前跨步，避免接住的第一帧瞬移。横轴为高度，纵轴为水平位移。")]
        public AnimationCurve stride = new AnimationCurve(new Keyframe(.4f, .10f),
            new Keyframe(1.45f, -.71f), new Keyframe(2.33f, -.5f), new Keyframe(3.16f, .48f));

        GripCurvePose primary;
        GripArc other;
        Vector3 neutral, carried;

        public override void ValidateRig()
        {
            var main = GetComponent<GripCurvePose>();
            if (!main || main.joints == null || main.joints.Length < 2 || !main.joints[0])
                throw new InvalidOperationException(name + " 缺少主手臂");
            GripArc.Validate(transform, support, main.bindSkin);
            if (!body || body == transform || !body.IsChildOf(transform) || !main.joints[0].IsChildOf(body)
                || !support[0].IsChildOf(body) || stride == null || stride.length < 2)
                throw new InvalidOperationException(name + " 跨步骨必须位于双臂的上层");
            foreach (var t in support)
                if (Array.IndexOf(main.joints, t) >= 0)
                    throw new InvalidOperationException(name + " 双臂不能共用同一根控制骨");
        }

        void Awake()
        {
            if (!body || support == null || support.Length < 2) return;
            primary = GetComponent<GripCurvePose>();
            neutral = transform.InverseTransformPoint(body.position);
            other = new GripArc(transform, support, primary.bindSkin);
        }

        public override void PrepareContact(in ActorContact contact)
        {
            if (other == null) Awake();
            if (other == null) return;
            if (contact.Holding)
            {
                // 接力期间用跨步维持胸前空间。高位先腾空，再顺着抱起动作前进。
                var target = contact.Target;
                float height = Mathf.Max(0, target.y - jumpHeight);
                float forward = Mathf.SmoothStep(carryReach.x, carryReach.y,
                    Mathf.InverseLerp(.31f, 1.30f, target.y));
                carried = new Vector3(target.x - forward, height, 0);
            }
            float weight = contact.Holding ? 1 : Mathf.Clamp01(contact.GripFade);
            var offset = carried * weight;
            if (contact.ApproachWeight > 0)
            {
                float y = contact.ApproachHeight;
                offset = new Vector3(stride.Evaluate(y), Mathf.Max(0, y - jumpHeight), 0) * contact.ApproachWeight;
            }
            body.position = transform.TransformPoint(neutral + offset);
        }

        public override void Apply(in ActorContact contact)
        {
            if (!contact.Holding)
            {
                other?.Recover(contact.GripFade);
                return;
            }
            if (other == null) Awake();
            if (other == null) return;
            Vector3 palm = contact.Target + palmOffset;
            palm.y = Mathf.Max(palm.y, primary.minimumHeight);
            other.Reach(transform.TransformPoint(palm), null, fromShoulder, fromPalm,
                        primary.minimumHeight, primary.fullReach, false);
        }

        public override void ResetPose()
        {
            other?.Reset();
            carried = Vector3.zero;
            if (other != null) body.position = transform.TransformPoint(neutral);
        }
    }
}
