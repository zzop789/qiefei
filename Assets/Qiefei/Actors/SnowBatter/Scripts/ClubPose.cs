using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 挥棒的触球解算是唯一的轨迹来源，控制器负责躯干与表情，手套跟随球棒。
    // 只将模板内的球棒从握点朝向规则棒尖，不写入游戏坐标或改变模型尺寸。
    [DisallowMultipleComponent]
    public sealed class ClubPose : ActorPoseDriver
    {
        public Transform handle, tip;

        public override void ValidateRig()
        {
            if (!handle || handle == transform || !handle.IsChildOf(transform) || !tip || !tip.IsChildOf(handle) ||
                (tip.position - handle.position).sqrMagnitude < .0001f)
                throw new InvalidOperationException(name + " 请指定模板内的握点和球棒末端，末端应位于握点下方的独立节点");
        }

        public override void Apply(in ActorContact contact)
        {
            handle.position = transform.TransformPoint(contact.Origin);
            Vector3 direction = transform.TransformPoint(contact.Target) - handle.position;
            if (direction.sqrMagnitude < .0001f) return;
            // 动作片段已经接近目标时也保留微小修正，避免 FromToRotation 的平行容差吞掉最后几帧。
            var current = tip.position - handle.position;
            var cross = Vector3.Cross(current, direction);
            float sin = cross.magnitude;
            float cos = Vector3.Dot(current, direction);
            if (sin > 1e-7f)
                handle.rotation = Quaternion.AngleAxis(Mathf.Atan2(sin, cos) * Mathf.Rad2Deg, cross / sin) * handle.rotation;
            else if (cos < 0)
                handle.rotation = Quaternion.FromToRotation(current, direction) * handle.rotation;
        }
    }
}
