using System;

namespace Qiefei
{
    // Flow: 已确认的最远航程 -> 五进制旗数。节点不参与运动、距离计分、目标判定或赛道随机数。
    public readonly struct NodeProgress
    {
        public const int Group = 5;
        public readonly int Count, TopRank, Pennants;
        public readonly float Spacing;

        public NodeProgress(float metres, float spacing)
        {
            Spacing = spacing >= 1 && spacing <= 100000 ? spacing : 500;
            Count = metres > 0 ? (int)Math.Min(int.MaxValue, Math.Floor((double)metres / Spacing)) : 0;
            int rank = 0, shown = 0;
            for (int n = Count; n > 0; n /= Group)
            {
                shown += n % Group;
                if (n >= Group) rank++;
            }
            TopRank = rank;
            Pennants = shown;
        }

        // 第 5、25、125 个地面节点分别对应合成后的第二、三、四级旗，节点 0 没有旗。
        public static int RankAt(int node)
        {
            int rank = 0;
            while (node > 0 && node % Group == 0) { rank++; node /= Group; }
            return rank;
        }

        public int AtRank(int rank)
        {
            if (rank < 0 || rank > TopRank) return 0;
            int n = Count;
            for (int i = 0; i < rank; i++) n /= Group;
            return n % Group;
        }
    }
}
