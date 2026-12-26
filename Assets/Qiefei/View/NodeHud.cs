using UnityEngine;

namespace Qiefei
{
    // Flow: FlightHud.ShowFlight 每帧只采一次。地面投影、地图和仪表共用当前进位、资源与时钟。
    public sealed partial class FlightHud
    {
        public NodeProgress Nodes { get; private set; }
        float pickupAt;
        const float PickupSeconds = .58f;
        public float PickupAge => Nodes.Count > 0 ? display.Time - pickupAt : -1f;
        public int PickupRank => NodeProgress.RankAt(Nodes.Count);

        // 到达节点即收旗。若一帧越过多个密集节点，数字全部入账，卷起最近一面。
        void ReadNodes(RunFrame pose)
        {
            var next = new NodeProgress(pose.Distance, tuning.NodeSpacing);
            if (next.Count > Nodes.Count)
            {
                float fraction = Mathf.InverseLerp(display.Distance, pose.Distance, next.Count * next.Spacing);
                pickupAt = Mathf.Lerp(display.Time,pose.Time,fraction);
            }
            Nodes = next;
        }

        // 接受物理像素坐标，旗杆和旗布在地面、面板、小地图三处等比例缩放。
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

        // 只枚举镜头内尚未拾取的旗。缩放由本帧飞行平面决定，角色回退不会重复捡旗。
        void DrawGroundFlags()
        {
            if (projection.Span <= 0 || Nodes.Spacing <= 0) return;
            float px = Screen.width / projection.Span;
            float ground = projection.Ground * Screen.height;
            float size = Mathf.Clamp(.9f*px,25*scale,48*scale);
            int last = Mathf.FloorToInt((projection.Travel + (1-projection.Pivot)*projection.Span) / Nodes.Spacing);
            // 新旗靠近伙伴时保留同一个旗脚，提高旗面，给雪坑和伙伴留空。
            for (int n=Nodes.Count+1; n>0 && n<=last; n++)
            {
                float metres = n * Nodes.Spacing;
                float x = projection.NodeX(metres)*Screen.width;
                float near = Mathf.Abs(x - projection.Body.x*Screen.width);
                float clear = Mathf.Max(Mathf.InverseLerp(size*.5f,size*1.6f,near),
                    Mathf.InverseLerp(size,size*2.5f,ground-(1-projection.Body.y)*Screen.height));
                float delta = Mathf.Abs(metres-Snow.Target);
                bool partner = !Snow.Passed && Snow.Target>0 && delta<1.6f;
                float mast = partner ? 2.56f : 1.70f;
                // 旗脚仍落在节点，挡在它前面的是伙伴和雪堆。避免把杆投在伙伴的背上。
                float behind = partner ? (delta<.87f ? 1.27f : .33f)*px : 0;
                float alpha = Mathf.Lerp(.34f,1,clear);
                if (!partner) Panel(new Rect(x-size*.29f,ground-size*.058f,size*.65f,size*.108f),Opacity(Ink,alpha*.34f),2);
                FlagAt(x,ground,size,NodeProgress.RankAt(n),alpha,mast,behind);
            }
            // 过线后的旗沿尾流向后卷起。角色的速度不改变可读时间，暂停不漂移。
            float u = PickupAge / PickupSeconds;
            if (u < 0 || u >= 1) return;
            float rise = 1-(1-u)*(1-u)*(1-u);
            bool together = Snow.Target>0 && Mathf.Abs(Nodes.Count*Nodes.Spacing-Snow.Target)<15;
            float left = projection.Pivot*Screen.width - ((together ? 5.2f : 2.1f)*rise + u*u*3.2f)*px;
            float lift = Mathf.Min(height*.25f*scale,((together ? 1.8f : 2.9f)*rise + .52f*Mathf.Sin(5*u))*px);
            float angle = -38*Mathf.Sin(3.4f*u) - 44*u;
            var saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle,new Vector2(left,ground-lift));
            FlagAt(left,ground-lift,size*(1-.39f*u),PickupRank,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,1,u)),
                Mathf.Lerp(1.70f,1.0f,rise));
            GUI.matrix = saved;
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
