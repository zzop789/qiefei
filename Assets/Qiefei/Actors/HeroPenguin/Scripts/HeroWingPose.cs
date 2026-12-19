using UnityEngine;

namespace Qiefei
{
    // Only the bundled controller rig needs this bone correction. Other penguin templates retain their clips.
    [DisallowMultipleComponent]
    public sealed class HeroWingPose : ActorPoseDriver
    {
        public Transform wing;

        // Apply an absolute pose, never accumulating rotations on a paused or repeated display frame.
        public override void Apply(in ActorContact contact)
        {
            if (wing && contact.WingStroke != 0)
                wing.localRotation = Quaternion.Euler(16 - 24 * contact.WingStroke, 0, 4 - 59 * contact.WingStroke);
        }

        // Jump: ActorAssetBuilder checks optional drivers alongside the template before a Windows build.
        public override void ValidateRig()
        {
            if (!wing || wing == transform || !wing.IsChildOf(transform))
                throw new System.InvalidOperationException("扑翼控制需要模板内部的翅膀骨骼。");
        }
    }
}
