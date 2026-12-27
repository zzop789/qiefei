using System;
using UnityEngine;

namespace Qiefei
{
    // The lens is separate from the wake. Its only inputs are the committed motion and art direction.
    [Serializable]
    public sealed class FlightCameraSettings
    {
        [Range(0f, .12f), InspectorName("固定前瞻 / 全屏宽度")]
        [Tooltip("将企鹅在画面里的位置向左移，给下一个接力目标留空间。整局固定，不随速度左右摆动。")]
        public float LeadFraction = .025f;
        [Range(20f, 55f), InspectorName("静止垂直视场角（度）")]
        [Tooltip("待机时的垂直 FOV。镜头沿深度推拉，地平线和企鹅的横向位置保持稳定。")]
        public float RestFieldOfView = 38f;
        [Range(0f, .65f), InspectorName("低速放大比例")]
        [Tooltip("速度越慢，取景越近。设为 0 关闭速度变焦。速度和加速度曲线在 Qiefei → 数值工作台 → 镜头点位中配置。")]
        public float ZoomFraction = .55f;
        [Range(0f, 1f), InspectorName("前后景透视强度")]
        [Tooltip("加大机距随速度变化的幅度。高空旋转中心接近限高线时，冰层与远山仍会相对伸缩。")]
        public float DepthTravel = .78f;
        [Range(0f, 1.15f), InspectorName("挥棒特写额外放大比例")]
        [Tooltip("相对待机取景的放大量。只在棒子已经挥动后生效。设为 0 关闭特写。")]
        public float SwingCloseUp = .85f;
        [Range(.08f, .6f), InspectorName("击飞后转入速度变焦（秒）")]
        [Tooltip("触球后从挥棒特写平滑过渡到速度取景的时间。高空会自动留出空间。")]
        public float SwingReleaseSeconds = .22f;
        [InspectorName("显示前方 150 米的接力预览")]
        [Tooltip("控制左下接力尺与右侧节点旗提示。只提示位置，不改变接取。")]
        public bool ShowForecast = true;
        [Range(0f, 150f), InspectorName("节点旗气泡 · 提前距离（米）")]
        [Tooltip("距下一面旗多远时显示右侧气泡。设为 0 只关气泡，左下距离尺仍预告前方 150 米。")]
        public float NodeHintMetres = 150f;
        [Range(0f, .2f), InspectorName("可选模型和分数震动（米）")]
        [Tooltip("默认关闭。只影响受击、落地后的造型和计分牌，不改变相机。")]
        public float ImpactScale = 0f;

        public float EffectiveLead => FlightWakeSettings.Bounded(LeadFraction, 0f, .12f, .025f);
        public float EffectiveZoom => FlightWakeSettings.Bounded(ZoomFraction, 0f, .65f, .55f);
        public float EffectiveDepth => FlightWakeSettings.Bounded(DepthTravel, 0f, 1f, .78f);
        public float EffectiveCloseUp => FlightWakeSettings.Bounded(SwingCloseUp, 0f, 1.15f, .85f);
        public float EffectiveRelease => FlightWakeSettings.Bounded(SwingReleaseSeconds, .08f, .6f, .22f);
        public float EffectiveFieldOfView => FlightWakeSettings.Bounded(RestFieldOfView, 20f, 55f, 38f);
        public float EffectiveImpact => FlightWakeSettings.Bounded(ImpactScale, 0f, .2f, 0f);
    }
}
