using UnityEngine;

namespace Qiefei
{
    // Coordinates are local to the template root, after sampling its animation. No access to mutable rule state.
    public readonly struct ActorContact
    {
        public readonly Vector3 Target, Origin;
        public readonly float Progress;
        public readonly bool Holding;
        // Optional wing movement for a hero rig, sampled on the same display clock as the contact pose.
        public readonly float WingStroke;
        // 甩出时从最后的接触姿态退回动画，禁止继续追随已经飞走的主角。
        public readonly float GripFade;

        public ActorContact(Vector3 target, Vector3 origin, float progress, bool holding, float wingStroke = 0, float gripFade = 0)
        {
            Target = target;
            Origin = origin;
            Progress = progress;
            Holding = holding;
            WingStroke = wingStroke;
            GripFade = gripFade;
        }
    }

    // Optional extension point for a particular rig. Implementations only write their own visual controls.
    public abstract class ActorPoseDriver : MonoBehaviour
    {
        public abstract void Apply(in ActorContact contact);
        // 可选的救援动作。模板决定控制骨骼、形变或保留现有片段。
        public virtual void ApplyRescue(float clock, float buried) { }
        public virtual void ResetPose() { }
        public virtual void ValidateRig() { }
    }
}
