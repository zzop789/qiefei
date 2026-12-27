using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 先让动画控制身体和表情，接住时再将同级蒙皮控制骨沿曲线摆放。
    // 模板指定挂点、控制骨和弯曲方向。这里只读取目标，不写入主角或规则层。
    [DisallowMultipleComponent]
    public sealed class GripCurvePose : ActorPoseDriver
    {
        [Tooltip("按从根到末端的顺序指定同级控制骨，绑定姿势决定骨节长度比例。")]
        public Transform[] joints;
        [Tooltip("嘴、手掌或鼻尖的接触挂点，位于头骨或末节下。")]
        public Transform grip;
        [Tooltip("使用独立头部时指定头骨和颈部连接点，头部保留动作片段的朝向。")]
        public Transform head, headJoint;
        [Tooltip("两端的贝塞尔控制柄，分别相对根部和末节，采用模板局部坐标，单位米。")]
        public Vector3 fromRoot, fromTip;
        [Tooltip("接住期间额外弯曲，动作中段达到最大值，单位米。")]
        public Vector3 curl;
        [Tooltip("两根控制柄的最低位置，避免低位接住时把手或鼻子折进雪地。")]
        public float minimumHeight = .09f;

        [Tooltip("可选。以蒙皮绑定姿势决定关节朝向和间距。留空时读取模型初始姿势。")]
        public SkinnedMeshRenderer bindSkin;
        [Tooltip("勾选后让末节随曲线方向翻转，适合带开口的象鼻。手掌可保留绑定朝向。")]
        public bool followTip;
        [Tooltip("比这个距离更近时收短控制柄，单位米。填 0 保留固定柄长。")]
        [Min(0)] public float fullReach;

        [Tooltip("局部高度从 x 升到 y 时换用上方弯曲方向。两值均为 0 时关闭。")]
        public Vector2 overheadHeights;
        [Tooltip("接住高处目标时的控制柄，给头部和眼睛留出空间，单位米。")]
        public Vector3 highFromRoot, highFromTip;

        GripArc chain;
        Vector3 lastHead;

        public override void ValidateRig()
        {
            GripArc.Validate(transform, joints, bindSkin);
            bool Local(Transform t) => t && t != transform && t.IsChildOf(transform);
            if (!Local(grip)) throw new InvalidOperationException(name + " 缺少接触点");
            if (head)
            {
                if (!Local(head) || Array.IndexOf(joints, head) >= 0 || !headJoint ||
                    !headJoint.IsChildOf(head) || !grip.IsChildOf(head))
                    throw new InvalidOperationException(name + " 接触点和连接点必须位于独立头骨下");
            }
            else if (!grip.IsChildOf(joints[joints.Length - 1]))
                throw new InvalidOperationException(name + " 接触点必须位于末节下");
        }

        void Awake()
        {
            if (joints != null && joints.Length > 1) chain = new GripArc(transform, joints, bindSkin);
        }

        public override void Apply(in ActorContact contact)
        {
            if (!contact.Holding)
            {
                if (chain != null && chain.Recover(contact.GripFade) && head)
                    head.localPosition = Vector3.Lerp(head.localPosition, lastHead, contact.GripFade);
                return;
            }
            if (chain == null) Awake();
            Vector3 goal = transform.TransformPoint(contact.Target);
            if (head)
            {
                // 嘴部叼住企鹅，颈部只追踪头骨接点。头部朝向继续由动画控制。
                head.position += goal - grip.position;
                lastHead = head.localPosition;
                goal = headJoint.position;
            }
            var extra = curl * Mathf.Sin(Mathf.PI * Mathf.Clamp01(contact.Progress));
            float high = overheadHeights.y <= overheadHeights.x ? 0 : Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(overheadHeights.x, overheadHeights.y, contact.Target.y));
            chain.Reach(goal, head ? null : grip,
                Vector3.Lerp(fromRoot, highFromRoot, high) + extra,
                Vector3.Lerp(fromTip, highFromTip, high) + extra,
                minimumHeight, fullReach, head || followTip);
        }

        public override void ResetPose() => chain?.Reset();
    }
}
