using UnityEngine;

namespace Qiefei
{
    // Only the bundled controller rig needs this bone correction. Other penguin templates retain their clips.
    [DisallowMultipleComponent]
    public sealed class HeroWingPose : ActorPoseDriver
    {
        public Transform wing;

        SkinnedMeshRenderer skin;
        int left, right, far;
        bool ready;

        // 仅在雪坑中的副本调用。替换模型没有附加形变时仍可沿用正常扑翼与下落片段。
        public override void ApplyRescue(float time, float strength)
        {
            if (!ready)
            {
                ready = true;
                skin = GetComponentInChildren<SkinnedMeshRenderer>();
                if (!skin || !skin.sharedMesh) { skin = null; return; }
                left = skin.sharedMesh.GetBlendShapeIndex("KickLeft");
                right = skin.sharedMesh.GetBlendShapeIndex("KickRight");
                far = skin.sharedMesh.GetBlendShapeIndex("FarWing");
            }
            if (!skin) return;
            float kick = Mathf.Sin(time*10.3f+.4f*Mathf.Sin(time*3.47f));
            if (left >= 0) skin.SetBlendShapeWeight(left,(69+25*kick)*strength);
            if (right >= 0) skin.SetBlendShapeWeight(right,(89-11*kick)*strength);
            if (far >= 0) skin.SetBlendShapeWeight(far,(84+14*Mathf.Sin(7.7f*time))*strength);
        }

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
