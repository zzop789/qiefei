using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 普通飞行使用 FBX 动作。只有扑翼与雪坑副本会请求这四处局部姿态。
    // 按模板坐标记录旋转轴与位移，不要求 FBX 使用特定的骨名、轴向或导入比例。
    [DisallowMultipleComponent]
    public sealed class SnowcapWings : ActorPoseDriver
    {
        [Tooltip("按游戏侧视镜头区分近侧与远侧。")]
        public Transform nearWing, farWing, nearFoot, farFoot;
        [Range(0, 1.25f)] public float struggle = 1;

        struct Limb
        {
            readonly Transform bone;
            readonly Vector3 point, axis, right, up;
            readonly Quaternion rest;

            internal Limb(Transform source, Transform root)
            {
                bone = source;
                point = source.localPosition;
                rest = source.localRotation;
                axis = source.parent.InverseTransformDirection(root.forward);
                right = source.parent.InverseTransformVector(root.TransformVector(Vector3.right));
                up = source.parent.InverseTransformVector(root.TransformVector(Vector3.up));
            }

            // 每次从绑定姿势计算，即使游戏暂停并重复渲染相同帧也不会累积旋转。
            internal void Pose(float angle, float x = 0, float y = 0)
            {
                bone.localRotation = Quaternion.AngleAxis(angle, axis) * rest;
                bone.localPosition = point + x * right + y * up;
            }
        }

        Limb flap, other, kick, rear;
        bool ready;
        float stroke;

        public override void ValidateRig()
        {
            var limbs = new[] { nearWing, farWing, nearFoot, farFoot };
            for (int i = 0; i < limbs.Length; i++)
                if (!limbs[i] || limbs[i] == transform || !limbs[i].IsChildOf(transform) || Array.IndexOf(limbs, limbs[i]) != i)
                    throw new InvalidOperationException(name + " 需要模板内的两只鳍肢和两只脚掌，不能重复指定");
        }

        void Awake()
        {
            if (!nearWing || !farWing || !nearFoot || !farFoot) return;
            flap = new Limb(nearWing, transform);
            other = new Limb(farWing, transform);
            kick = new Limb(nearFoot, transform);
            rear = new Limb(farFoot, transform);
            ready = true;
        }

        public override void Apply(in ActorContact contact)
        {
            stroke = contact.WingStroke;
            if (!ready || stroke == 0) return;
            flap.Pose(12 - 64 * stroke);
            other.Pose(-12 + 62 * stroke);
        }

        public override void ApplyRescue(float clock, float buried)
        {
            if (!ready || buried <= 0 || struggle == 0) return;
            float s = Mathf.Clamp01(buried) * struggle;
            float wave = Mathf.Sin(clock * 10.3f + .4f * Mathf.Sin(3.47f * clock));
            float sweep = Mathf.Sin(8.6f * clock);
            float lift = 1 - Mathf.Clamp01(buried);
            flap.Pose((25 + 10 * sweep) * s + (12 - 64 * stroke) * lift, -.133f * s, -.061f * s);
            other.Pose((-74 - 14 * sweep) * s + (-12 + 62 * stroke) * lift, -.076f * s, .048f * s);
            kick.Pose((22 + 17 * wave) * s, -.048f * s, (-.059f - .028f * wave) * s);
            rear.Pose((-52 + 17 * wave) * s, -.055f * s, (.234f - .023f * wave) * s);
        }
    }
}
