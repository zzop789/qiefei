using System;
using UnityEngine;

namespace Qiefei
{
    [Serializable]
    public sealed class FlightWakeSettings
    {
        public const float MaxHistorySeconds = 3f;

        [InspectorName("满格空速（米/秒）"), Range(.1f, 100f)]
        [Tooltip("拖尾、尾流环与横向前瞻的满格速度。镜头缩放单独使用数值表的 Camera 点位。")]
        public float FullSpeed = 34f;

        [Header("滑翔拖尾")]
        [InspectorName("拖尾历史（秒）"), Range(.02f, 1f)]
        public float TrailSeconds = .13f;
        [InspectorName("核心基础宽度（米）"), Range(.005f, .3f)]
        [Tooltip("满格空速下，线头宽度为基础宽度的 1.5 倍。")]
        public float CoreWidth = .064f;
        [InspectorName("光晕宽度倍率"), Range(1f, 8f)]
        public float GlowWidthMultiplier = 4f;
        [InspectorName("光晕相对透明度"), Range(0f, 1f)]
        public float GlowAlpha = .37f;

        [Header("尾流环")]
        [InspectorName("尾流历史（秒）"), Range(.1f, MaxHistorySeconds)]
        public float RingHistorySeconds = 1.4f;
        [InspectorName("历史高度差比例"), Range(0f, 1f)]
        [Tooltip("满格空速下环心采用的历史高度差比例。设为 0 时环心与企鹅同高。")]
        public float RingHeightRatio = .5f;
        [InspectorName("首飞出环延迟（秒）"), Range(0f, 5f)]
        [Tooltip("从普通离棒开始计时，动物接力后的飞行可立即出环。")]
        public float RingDelay = .6f;
        [InspectorName("循环周期（秒）"), Range(.1f, 4f)]
        public float RingPeriod = 1.1f;

        public float EffectiveFullSpeed => Bounded(FullSpeed, .1f, 100f, 34f);

        // Range handles the Inspector. Render a bounded copy so preview and undo never edit the asset.
        public readonly struct Values
        {
            public readonly float FullSpeed, TrailSeconds, CoreWidth, GlowWidthMultiplier, GlowAlpha;
            public readonly float RingHistorySeconds, RingHeightRatio, RingDelay, RingPeriod;

            public Values(FlightWakeSettings source)
            {
                FullSpeed = source.EffectiveFullSpeed;
                TrailSeconds = Bounded(source.TrailSeconds, .02f, 1f, .13f);
                CoreWidth = Bounded(source.CoreWidth, .005f, .3f, .064f);
                GlowWidthMultiplier = Bounded(source.GlowWidthMultiplier, 1f, 8f, 4f);
                GlowAlpha = Bounded(source.GlowAlpha, 0f, 1f, .37f);
                RingHistorySeconds = Bounded(source.RingHistorySeconds, .1f, MaxHistorySeconds, 1.4f);
                RingHeightRatio = Bounded(source.RingHeightRatio, 0f, 1f, .5f);
                RingDelay = Bounded(source.RingDelay, 0f, 5f, .6f);
                RingPeriod = Bounded(source.RingPeriod, .1f, 4f, 1.1f);
            }
        }

        internal static float Bounded(float value, float min, float max, float fallback)
        {
            return float.IsNaN(value) ? fallback : Mathf.Clamp(value, min, max);
        }
    }
}
