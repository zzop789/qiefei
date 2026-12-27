using UnityEngine;

namespace Qiefei
{
    // Flow: FlightHud.ShowFlight 每帧只采一次。地面投影、地图和仪表共用当前进位、资源与时钟。
    public sealed partial class FlightHud
    {
        public NodeProgress Nodes { get; private set; }
        float pickupAt, pickupHeight;
        WorldFlagField worldFlags;
        public float PickupAge => Nodes.Count > 0 ? display.Time - pickupAt : -1f;
        public int PickupRank => NodeProgress.RankAt(Nodes.Count);

        // 到达节点即收旗。若一帧越过多个密集节点，数字全部入账，卷起最近一面。
        void ReadNodes(RunFrame pose, ChaseProjection view)
        {
            var next = new NodeProgress(pose.Distance, tuning.NodeSpacing);
            bool crossed = next.Count > Nodes.Count;
            if (crossed)
            {
                float fraction = Mathf.InverseLerp(display.Distance, pose.Distance, next.Count * next.Spacing);
                pickupAt = Mathf.Lerp(display.Time, pose.Time, fraction);
                pickupHeight = Mathf.Lerp(display.Y, pose.Y, fraction);
            }
            Nodes = next;
            worldFlags.Present(pose, view, Snow, Nodes, crossed, pickupAt, pickupHeight);
        }

        // 接受物理像素坐标。面板和小地图各按界面尺寸缩放，场景旗独立使用米制模型。
        void FlagAt(float x, float y, float size, int rank, float alpha, float mast = 1.12f, float behind = 0)
        {
            if (alpha <= .001f || size <= 0) return;
            float pole = Mathf.Max(1,size*.078f);
            float top = y-size*mast;
            y = Mathf.Max(top,y-behind);
            Fill(new Rect(x-pole*.5f,top,pole,y-top), Opacity(Ink,alpha));
            Fill(new Rect(x-pole*.25f,top,Mathf.Max(.75f,pole*.5f),y-top),Opacity(Cloud,alpha));
            painter.Pennant(new Rect(x-size*.01f,top-size*.032f,size,size*.75f),rank,display.Time,alpha);
            Panel(new Rect(x-pole,top-pole,pole*2,pole*2),Opacity(Gold,alpha),pole/scale);
        }

        // 先画高阶旗，再画余数。极长航程允许两排，旁边的读数始终是原始节点数。
        void DrawNodePanel()
        {
            Label(Box(41,114,52,18),"节点",12,Quiet,true);
            string count = Nodes.Count.ToString(Numbers);
            Digits(count,42+Mathf.Min(47,count.Length*11.4f),
                142,20,Aqua,maxWidth:47);
            if (Nodes.Count == 0)
            {
                FlagAt(97*scale,146*scale,22*scale,0,.18f);
                return;
            }
            int columns = Nodes.Pennants <= 6 ? Nodes.Pennants : (Nodes.Pennants+1)/2;
            float step = Mathf.Min(27f,119f / columns);
            float w = Mathf.Min(Nodes.Pennants <= 6 ? 22 : 15,step*.92f);
            int index = 0;
            for (int tier = Nodes.TopRank; tier >= 0; tier--)
            {
                int total = Nodes.AtRank(tier);
                for(int j=0; j<total; j++,index++)
                {
                    float pop = index == Nodes.Pennants-1 ? Mathf.Clamp01(1-PickupAge/.48f) : 0;
                    float pulse = Mathf.Sin(Mathf.PI*pop)*pop;
                    float y = Nodes.Pennants <= 6 ? 146 : 132 + index/columns*20;
                    FlagAt((97+step*(index%columns))*scale, (y-2*pulse)*scale, w*(1+.23f*pulse)*scale,tier,1);
                }
            }
        }

        // 缩略图太密时按整级抽稀。只展示真实存在的节点，伙伴永远独立于节点。
        void MapFlags(ChaseRoute route)
        {
            float step = Nodes.Spacing / route.MetresPerUnit;
            if (step<=0 || Nodes.Spacing<=0) return;
            float size = Mathf.Lerp(32,22,MapDetail);
            int stride = 1;
            while (step*stride < size+7 && stride < 100000000) stride *= NodeProgress.Group;
            float cursor = display.Distance/Nodes.Spacing;
            int first = Mathf.Max(1,Mathf.CeilToInt((cursor-route.Bird/step)/stride));
            for (int i=0; i<24; i++)
            {
                int node = (first+i)*stride;
                float x = route.Bird+(node*Nodes.Spacing-display.Distance)/route.MetresPerUnit;
                if (x>415-size || node<1) break;
                if (x<6) continue;
                float y = route.Y(x);
                float alpha = Mathf.Lerp(.61f,1,Mathf.InverseLerp(10,42,Mathf.Abs(x+size*.4f-route.Bird)));
                var pos = MapBox(x,y,0,0);
                FlagAt(pos.x,pos.y,size*MapScale*scale,NodeProgress.RankAt(node),alpha,1.31f);
            }
        }
    }
}
