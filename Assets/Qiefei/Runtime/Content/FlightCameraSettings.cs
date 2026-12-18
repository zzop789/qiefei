using System;
using UnityEngine;

namespace Qiefei
{
    [Serializable]
    public sealed class FlightCameraSettings
    {
        [Range(0f, .12f), InspectorName("前后偏移 / 全屏宽度")]
        [Tooltip("相对中速构图，高速多看前方、低速多看来路。0.12 表示最多偏移屏宽的 12%。")]
        public float LeadFraction = .12f;
        [Range(0f, .55f), InspectorName("视野最大加宽比例")]
        [Tooltip("0 固定镜头大小。速度和加速度两组响应点在 Qiefei → 数值工作台中筛选 Camera。")]
        public float ZoomFraction = .38f;
        [Range(.01f, 3f), InspectorName("横向前瞻时间常数（秒）")]
        [Tooltip("目标速度固定时，经过一个时间常数，镜头完成约 63% 的调整。数值越大，反应越缓。")]
        public float ResponseSeconds = .3f;
        [Range(0f, .2f), InspectorName("撞击偏移系数（米）")]
        [Tooltip("位移上限为系数 × 冲击强度的平方。击中与着地强度均从 0.4 开始，0.30 秒后归零。")]
        public float ImpactScale = .18f;

        public float EffectiveLead => FlightWakeSettings.Bounded(LeadFraction, 0f, .12f, .12f);
        public float EffectiveZoom => FlightWakeSettings.Bounded(ZoomFraction, 0f, .55f, .38f);
        public float EffectiveResponse => FlightWakeSettings.Bounded(ResponseSeconds, .01f, 3f, .3f);
        public float EffectiveImpact => FlightWakeSettings.Bounded(ImpactScale, 0f, .2f, .18f);
    }
}
