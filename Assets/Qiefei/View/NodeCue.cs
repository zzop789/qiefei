using UnityEngine;

namespace Qiefei
{
    // Flow: 节点进位决定哪面旗还没收。沿地面的实际位置决定它离企鹅还有多远。
    // 接力可向后带一段，不能拿历史最高分当作距离尺的原点。
    internal readonly struct NodeCue
    {
        internal readonly int Next;
        internal readonly float Remaining, Spacing, HintRange;
        internal bool InStrip => Next > 0;
        internal bool InBubble => InStrip && Remaining <= HintRange;
        internal int Metres => InBubble ? Mathf.Max(1, Mathf.CeilToInt(Remaining)) : 0;
        internal int Rank => NodeProgress.RankAt(Next);

        internal NodeCue(NodeProgress nodes, float travel, float hintRange)
        {
            Spacing = nodes.Spacing;
            HintRange = float.IsNaN(hintRange) ? RelayForecast.Range : Mathf.Clamp(hintRange, 0, RelayForecast.Range);
            // 与 NodeProgress 的双精度除法配对，避免小数间距在长航程中先被取整成零。
            Remaining = (float)(((double)nodes.Count + 1) * Spacing - travel);
            Next = Spacing > 0 && nodes.Count < int.MaxValue && Remaining > 0 && Remaining <= RelayForecast.Range
                ? nodes.Count + 1 : 0;
        }

        // 仅对图形抽稀。间距极短时，先放最近一面，再按五进制选不重叠的高阶旗。
        internal int NextMark(int node, float minGap)
        {
            if (node < Next || !InStrip || node == int.MaxValue) return 0;
            int stride = 1;
            while (stride * Spacing < minGap && stride < 125) stride *= NodeProgress.Group;
            long n = ((long)node / stride + 1) * stride;
            if ((n - node) * Spacing < minGap) n += stride;
            return n <= int.MaxValue && Offset((int)n) <= RelayForecast.Range ? (int)n : 0;
        }

        internal float Offset(int node) => Remaining + (node - Next) * Spacing;

        internal bool Matches(float target) => InStrip && Mathf.Abs(Next * Spacing - target) < .001f;

        // 过线直接撤下或交给下一面。短间距连续有旗时不反复淡入。
        internal float Reveal => !InBubble ? 0 : Spacing <= HintRange ? 1 :
            Mathf.SmoothStep(.12f, 1, Mathf.Clamp01((HintRange - Remaining) / Mathf.Min(14, HintRange * .22f)));
        internal float Approach => InBubble ? 1 - Remaining / HintRange : 0;
        internal float Warmth => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.40f, .95f, Approach));
        internal float Bounce => Mathf.Lerp(.45f, 5.8f, Mathf.SmoothStep(0, 1, Approach));
        // 相位随游戏时钟匀速走，接近时再叠加一周。避免用总时长乘变化频率造成后期乱跳。
        internal float Phase(float clock) => 10f * clock + 2 * Mathf.PI * Approach * Approach;
    }
}
