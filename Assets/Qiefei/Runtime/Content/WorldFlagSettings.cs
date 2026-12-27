using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: QiefeiContent 只控制场景中的旗杆、旗布和卷飞。节点计数仍按数值表的 NodeSpacing。
    [Serializable]
    public sealed class WorldFlagSettings
    {
        [InspectorName("旗面宽度（米）"), Range(.6f, 2.5f)]
        [Tooltip("按比例改变整面场景旗，面板、气泡和地图保持原尺寸。")]
        public float Width = 1.5f;

        [InspectorName("卷飞时长（秒）"), Range(.4f, 2f)]
        public float Duration = 1.08f;

        [InspectorName("向前飞出（米）"), Range(2f, 16f)]
        [Tooltip("相对企鹅的最远距离。窄画面自动收短，避免卷出屏幕。")]
        public float Lead = 8f;

        [InspectorName("最低扬起高度（米）"), Range(1.5f, 7f)]
        [Tooltip("贴地过旗时的弧高。高空过旗会随通过时的飞行高度增加。")]
        public float Lift = 3.8f;
    }
}
