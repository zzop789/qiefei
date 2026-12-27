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
        // 仅用于接近时的预备动作。来自当前画面的距离和高度，擦肩而过时也能平滑收回。
        public readonly float ApproachWeight, ApproachHeight;

        public ActorContact(Vector3 target, Vector3 origin, float progress, bool holding, float wingStroke = 0,
                            float gripFade = 0, float approachWeight = 0, float approachHeight = 0)
        {
            Target = target;
            Origin = origin;
            Progress = progress;
            Holding = holding;
            WingStroke = wingStroke;
            GripFade = gripFade;
            ApproachWeight = approachWeight;
            ApproachHeight = approachHeight;
        }
    }

    // Optional extension point for a particular rig. Implementations only write their own visual controls.
    public abstract class ActorPoseDriver : MonoBehaviour
    {
        // 先摆放承重躯干，再由 Apply 对准四肢。模板无需依赖 Inspector 的组件顺序。
        public virtual void PrepareContact(in ActorContact contact) { }
        public abstract void Apply(in ActorContact contact);
        // 可选的救援动作。模板决定控制骨骼、形变或保留现有片段。
        public virtual void ApplyRescue(float clock, float buried) { }
        public virtual void ResetPose() { }
        public virtual void ValidateRig() { }
    }
}
