using UnityEngine;

namespace Qiefei
{
    // Flow: 稳定航迹 -> 模板外层的偏航、侧倾和微小起伏。不能写入规则或控制摇杆。
    internal readonly struct GlideSway
    {
        internal readonly Quaternion Rotation;
        internal readonly Vector3 Offset;
        internal readonly float AirSize, Alignment;

        // 直接采样同一显示时钟，重复渲染、暂停和换帧率不会叠加位移。
        internal GlideSway(RunFrame f, ChaseTuning tuning)
        {
            Rotation = Quaternion.identity;
            Offset = Vector3.zero;
            AirSize = 1f;
            Alignment = 0f;
            if (tuning == null || f.Phase != RunPhase.Flight) return;

            // 默认全航程保持模板原寸，由透视镜头自然拉近。只有作者明确调高倍率才放大高空剪影。
            AirSize = Mathf.Lerp(1, tuning.AirSize, Ramp(4.5f, 9.8f, f.Y) * Ramp(.10f, .52f, f.PhaseTime));
            if (f.LockRemaining > 0) return;

            // 逐渐收掉翻转、贴地、失速或刚离开挂点时的装饰动作，避免穿地、跳手。
            float angle = Mathf.Abs(Mathf.DeltaAngle(f.Angle * Mathf.Rad2Deg, 0f));
            float weight = Ramp(37, 9, angle) * Ramp(2.2f, .45f, Mathf.Abs(f.Omega)) *
                Ramp(26, 74, f.Vx) * Ramp(.72f, 2.7f, f.Y) * Ramp(.12f, .7f, f.PhaseTime) *
                Ramp(.4f, .04f, f.Impact) * Ramp(.47f, .08f, Mathf.Abs(f.Vy) / Mathf.Max(f.Vx, 1));
            if (f.Stunts.SpentThisFlight) weight *= Ramp(.18f, .46f, f.Time - f.Stunts.UsedAt);
            // 喙尖和尾部的投影校准与摆幅独立。救援冲刺收小左右摆动时仍保持平飞。
            Alignment = weight;
            if (tuning.SwayAmount <= 0) return;
            if (f.Chase.Started)
                weight *= Mathf.Lerp(.38f, 1, Ramp(0, .52f, f.Chase.Tail(f.Time)));
            float t = f.Time * tuning.SwayRate, a = tuning.SwayAmount * weight;

            // 与认可的预演同相位组合，左右探头比侧倾更缓，翅膀仍由各自模板驱动。
            Rotation = Quaternion.Euler((5.2f * Mathf.Sin(3.2f * t) - 4.6f) * a,
                (9.2f + 4.7f * Mathf.Sin(1.52f * t)) * a,
                (2.7f + 1.85f * Mathf.Sin(1.11f * t) + .64f * Mathf.Sin(4.2f * t)) * a);
            Offset = new Vector3(.16f * Mathf.Sin(1.52f * t + .4f),
                // 工作台可单独调上下起伏，左右摆幅归零时整体回到模板动作。
                tuning.SwayHeight * (.31f * Mathf.Sin(1.05f * t) + .12f * Mathf.Sin(.34f * t + 1f)), 0) * a;
        }

        static float Ramp(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
    }
}
