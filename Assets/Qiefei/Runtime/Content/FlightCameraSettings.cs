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
        [Tooltip("镜头待机时的垂直 FOV。加速时镜头推进并扩大视场角，地面与运动平面的比例不变。")]
        public float RestFieldOfView = 38f;
        [Range(0f, .65f), InspectorName("最大焦距缩短比例")]
        [Tooltip("0 关闭推拉变焦。速度和加速度的响应点在 Qiefei → 数值工作台 → 镜头点位中配置。")]
        public float ZoomFraction = .55f;
        [InspectorName("显示前方 150 米的接力预览")]
        [Tooltip("只提示位置与物种，不会吸附或改变接取。")]
        public bool ShowForecast = true;
        [Range(0f, .2f), InspectorName("可选模型和分数震动（米）")]
        [Tooltip("默认关闭。只影响受击、落地后的造型和计分牌，不改变相机。")]
        public float ImpactScale = 0f;

        public float EffectiveLead => FlightWakeSettings.Bounded(LeadFraction, 0f, .12f, .025f);
        public float EffectiveZoom => FlightWakeSettings.Bounded(ZoomFraction, 0f, .65f, .55f);
        public float EffectiveFieldOfView => FlightWakeSettings.Bounded(RestFieldOfView, 20f, 55f, 38f);
        public float EffectiveImpact => FlightWakeSettings.Bounded(ImpactScale, 0f, .2f, 0f);
    }
}
