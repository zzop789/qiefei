using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: QiefeiContent 的美术参数供普通尾流读取。只影响视觉，不改变受力或镜头响应。
    [Serializable]
    public sealed class FlightWakeSettings
    {
        public const float MaxHistorySeconds = 1f;

        [InspectorName("满格空速（米/秒）"), Range(.1f, 180f)]
        [Tooltip("拖尾和细丝的满格速度。镜头缩放单独使用数值表的 Camera 点位。")]
        public float FullSpeed = 115f;

        [Header("滑翔拖尾")]
        [InspectorName("拖尾历史（秒）"), Range(.02f, 1f)]
        public float TrailSeconds = .155f;
        [InspectorName("核心基础宽度（米）"), Range(.005f, .3f)]
        [Tooltip("满格空速下，线头宽度为基础宽度的 1.5 倍。")]
        public float CoreWidth = .15f;
        [InspectorName("光晕宽度倍率"), Range(1f, 8f)]
        public float GlowWidthMultiplier = 2.4f;
        [InspectorName("光晕相对透明度"), Range(0f, 1f)]
        public float GlowAlpha = .22f;

        [Header("自然气流")]
        [InspectorName("细丝波动幅度（米）"), Range(0f, .65f)]
        public float DriftMetres = .32f;
        [InspectorName("飘动频率倍率"), Range(.1f, 3f)]
        public float DriftRate = 1f;
        [InspectorName("细丝相对透明度"), Range(0f, 1f)]
        public float FilamentAlpha = .76f;

        public float EffectiveFullSpeed => Bounded(FullSpeed, .1f, 180f, 115f);

        // Range handles the Inspector. Render a bounded copy so preview and undo never edit the asset.
        public readonly struct Values
        {
            public readonly float FullSpeed, TrailSeconds, CoreWidth, GlowWidthMultiplier, GlowAlpha;
            public readonly float DriftMetres, DriftRate, FilamentAlpha;

            public Values(FlightWakeSettings source)
            {
                FullSpeed = source.EffectiveFullSpeed;
                TrailSeconds = Bounded(source.TrailSeconds, .02f, MaxHistorySeconds, .155f);
                CoreWidth = Bounded(source.CoreWidth, .005f, .3f, .15f);
                GlowWidthMultiplier = Bounded(source.GlowWidthMultiplier, 1f, 8f, 2.4f);
                GlowAlpha = Bounded(source.GlowAlpha, 0f, 1f, .22f);
                DriftMetres = Bounded(source.DriftMetres, 0f, .65f, .32f);
                DriftRate = Bounded(source.DriftRate, .1f, 3f, 1f);
                FilamentAlpha = Bounded(source.FilamentAlpha, 0f, 1f, .76f);
            }
        }

        internal static float Bounded(float value, float min, float max, float fallback)
        {
            return float.IsNaN(value) ? fallback : Mathf.Clamp(value, min, max);
        }
    }
}
