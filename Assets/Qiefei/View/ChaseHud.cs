using System.Globalization;
using UnityEngine;

namespace Qiefei
{
    // Flow: DemoGame.LateUpdate -> 插值快照 -> 追逐读数和图层。这里没有运动、存档或奖励逻辑。
    public sealed partial class FlightHud
    {
        static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;
        static readonly Color Gold = new Color32(255,207,103,255), Cyan = new Color32(131,240,255,255);
        static readonly Color Aqua = new Color32(127,246,215,255), Cloud = new Color32(241,253,255,255);
        readonly ChaseTuning defaults = new ChaseTuning();
        ChaseTuning tuning;
        SnowTuning snowStyle;
        ChasePainter painter;
        RunFrame display;
        ChaseProjection projection;
        public ChaseReading Chase { get; private set; }
        // 供独立播放器核对实际显示时间，不能将物理领先一步的坐标误当成镜头抖动。
        public RunFrame DisplayedFrame => display;

        // 切换新一局只换参数。关掉齿轮弹层时保留玩家选定音量。
        public void BeginChase(ChaseTuning chase, SnowTuning snow)
        {
            tuning = chase ?? defaults;
            snowStyle = snow ?? new SnowTuning();
            Chase = default;
            display = default;
            Nodes = new NodeProgress(0,tuning.NodeSpacing);
            pickupAt = -1;
            pickupHeight = 0;
            worldFlags?.Reset();
            CancelSlider();
            soundOpen = false;
        }

        // 使用同一次插值的分数、相机和模型。主动暂停不重复推进动效。
        public void ShowFlight(RunFrame pose, ChaseProjection view)
        {
            ReadNodes(pose, view);
            display = pose;
            projection = view;
            Chase = new ChaseReading(pose, Snow, tuning ?? defaults, snowStyle == null || snowStyle.TrackEnabled > 0);
        }

        // 右上角不动，原始完整地图即尺寸上限。齿轮和暂停只随左边界移动，点击区域不缩放。
        float MapLimit => Mathf.Clamp(width * .288f, width < 1020 ? 338 : 372, 464);
        float MapWidth => MapLimit * Chase.MapSize;
        float MapDetail => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.47f, .78f, Chase.MapSize));
        float MapLeft => width - 26 - MapWidth;
        float MapScale => MapWidth / 420f;
        bool HasMap => Chase.Visible && frame.LaunchSpeed > 0 && frame.Phase != RunPhase.Finished;

        // 局部坐标采用预演的 420 × 177 画布。光点可以溢出到边框外，不能挡住齿轮。
        Rect MapBox(float x, float y, float w, float h) =>
            Box(MapLeft + x*MapScale, 24 + y*MapScale, w*MapScale, h*MapScale);
        void MapText(float x, float y, float w, float h, string text, float size, Color c, bool bold = true, bool center = false)
            => Label(MapBox(x,y,w,h),text,Mathf.RoundToInt(size*MapScale),c,bold,center);

        static Color Opacity(Color colour, float alpha)
        {
            colour.a = Mathf.Clamp01(alpha);
            return colour;
        }

        const float DigitStagger = .83f;
        float CountdownPhase => 14.8f * display.Time;

        // 按字符独立抬起和拉伸，数值取整与百分号分开，个位、十位变化不会推走右侧单位。
        void Digits(string text, float right, float mid, float size, Color colour,
            float amplitude = 0, float phase = 0, bool map = false, float maxWidth = 999)
        {
            float cells = 0;
            foreach (char c in text) cells += Cell(c);
            size = Mathf.Min(size, maxWidth / Mathf.Max(.01f,cells));
            float x = right - size * cells;
            for (int n = 0; n < text.Length; n++)
            {
                char c = text[n];
                int index = c == '.' ? 10 : c == '+' ? 11 : c == ',' ? 12 : c == '%' ? 13 : c-'0';
                float w = Cell(c)*size;
                float angle = phase - DigitStagger*n;
                float wave = .5f+.5f*Mathf.Sin(angle);
                float lift = (wave*wave-.22f)*amplitude;
                float h = size * 1.28f * (1f+.009f*amplitude*Mathf.Sin(angle-.6f));
                float left = x+w*.5f-size*.41f, top = mid-lift-h*.5f;
                painter.Icon(map ? MapBox(left,top,size*.82f,h) : Box(left,top,size*.82f,h),
                    64*index,576,64,100,colour);
                x += w;
            }
        }

        static float Cell(char c) => c == '.' || c == ',' ? .257f : c == '%' ? .608f : .57f;
        static string Percentage(int tenths) => (tenths / 10).ToString(Numbers) + "." + (tenths % 10).ToString(Numbers);
        void Glow(float x, float y, float radius, Color color)
        {
            painter.Icon(MapBox(x-radius,y-radius,radius*2,radius*2),384,360,192,192,color);
        }

        // 地图与节点气泡共用数字切片、弹跳强度和柔和模式。时钟来自同一张显示快照。
        float DigitSpring => tuning.DigitBounce * (tuning.SoftFlash > 0 ? .68f : 1);

        // Flow: 小图只保留航线和主数字。右上角展开后再加入解释文字和越线动效。
        void DrawMap()
        {
            if (Event.current.type != EventType.Repaint || !HasMap) return;
            var c = Chase;
            var route = new ChaseRoute(c, Nodes.Spacing);
            painter.Map(MapBox(-40,-40,500,257), c, route, tuning);
            float detail = MapDetail;
            float gleam = (tuning.SoftFlash > 0 ? .44f : 1f) * detail;
            Color accent = c.Hot ? Gold : c.Passed ? Cyan : Aqua;
            DrawTrack(route);
            if (!c.HasGoal)
            {
                MapText(70,9,280,64,"飞行航线",47,Quiet,true,true);
                return;
            }
            if (detail > 0)
                RescueIcon(MapBox(12,9,27,27),detail);
            if (c.Tied)
            {
                MapText(20,34,190,36,"靠近伙伴",24,Cloud);
                Digits("100.0%",393,41,51,Aqua,map:true);
                return;
            }
            if (!c.Hot && !c.Passed)
            {
                ApproachText(c,detail,DigitSpring);
                return;
            }
            // 目标与百分比在展开后才有足够空间。收回时先淡出它们，保留主读数。
            if (detail > 0)
            {
                MapText(42,7,199,32,c.Hot ? "营救伙伴" : "伙伴获救",17,Opacity(c.Hot ? Paper : Cloud,detail));
                if (!c.Passed) Digits(Percentage(c.Tenths)+"%",104,54,28,Opacity(accent,detail),map:true,maxWidth:86);
                else if (c.Boosting)
                {
                    float remaining = Mathf.Ceil(display.Chase.Remaining(display.Time)*10f)/10f;
                    Digits(remaining.ToString("0.0",Numbers),91,52,27,Opacity(Cyan,detail),map:true);
                    MapText(96,37,58,29,"秒",17,Opacity(Cyan,detail));
                }
            }
            if (c.Hot)
            {
                string metres = c.Metres.ToString(Numbers);
                float size = Mathf.Min(55f, Mathf.Lerp(204,113,detail) / (.57f * metres.Length));
                float start = 365 - size*.57f*metres.Length;
                float bounce = 6f + 3.4f*Mathf.InverseLerp(tuning.CountdownPercent,100f,c.Ratio*100);
                Glow(.5f*(start+365),42,57,Opacity(Gold,.24f*gleam));
                MapText(start-89,22,85,44,"还差",Mathf.Lerp(36,22,detail),Paper,true,true);
                Digits(metres,365,42,size,Gold,bounce*DigitSpring,CountdownPhase,true);
                MapText(375,24,40,43,"米",Mathf.Lerp(36,23,detail),Paper);
                Sparkles(c.Clock,gleam,true);
            }
            else if (c.Boosting)
            {
                // 全速字样居中收回，边缘光点先退场。地图缩小不能提前结束实际推进。
                float q = (c.Clock-display.Chase.StartedAt-.113f)/.111f;
                float pop = Mathf.Exp(-q*q);
                painter.Icon(MapBox(Mathf.Lerp(72,171,detail),22,43,43),200,700,100,100,Cyan);
                Glow(293,43,75,Opacity(Cyan,.28f*gleam));
                MapText(Mathf.Lerp(106,205,detail),9,Mathf.Lerp(242,191,detail),64,
                    "救援冲刺",Mathf.Lerp(52,34,detail)+4*pop,Cloud,true,true);
                Sparkles(c.BurstAge,gleam*c.Glow,false);
            }
            else
            {
                if (c.PassedFor > snowStyle.PassSeconds && detail > 0)
                    MapText(137,26,75,36,"领先",18,Opacity(Quiet,detail),true,true);
                LeadMetres(c.Metres);
            }
        }

        static string TargetText(float v) => v.ToString(v>=100 ? "N0" : "0.#", Numbers);

        // 百分比从小图中央平移至大图右侧，未接近目标时没有闪动或节奏性装饰。
        void ApproachText(ChaseReading c, float detail, float spring)
        {
            if (detail > 0)
            {
                MapText(43,8,160,31,"营救伙伴",17,Opacity(Quiet,detail));
                MapText(20,34,195,36,TargetText(c.Target)+" 米",24,Opacity(Cloud,detail));
            }
            float lively = c.Approach*c.Expansion;
            Color tone = Color.Lerp(Color.Lerp(Cloud,Aqua,lively), new Color32(255,226,148,255),
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.99f,lively)));
            float size = Mathf.Lerp(61,42+10*c.Approach,detail);
            float pct = Mathf.Lerp(47,32,detail);
            string digits = Percentage(c.Tenths);
            float span = size*((digits.Length-1)*.57f+.257f);
            float end = Mathf.Lerp(210 + .5f*(span-4-pct*.608f),358,detail);
            float phase = 2*Mathf.PI*(c.Clock*1.15f + 2.2f*Mathf.Pow(Mathf.Max(0,c.Ratio-.56f),2));
            Digits(digits,end,43-2*detail,size,tone,lively*5.25f*spring,phase,true);
            Digits("%",Mathf.Lerp(end+4+.608f*pct,393,detail),46,pct,tone,map:true);
        }

        // 米数按宽度缩放。领先后小图只保留“+”和米数，不再重复显示几千个百分点。
        void LeadMetres(int metres)
        {
            float detail = MapDetail;
            string number = "+" + metres.ToString("N0",Numbers);
            float cells=0;
            foreach(char c in number) cells+=Cell(c);
            float size=Mathf.Min(Mathf.Lerp(58,42,detail), Mathf.Lerp(310,151,detail)/cells);
            float right=Mathf.Lerp(210f + .5f * (cells*size-49),359,detail);
            Digits(number,right,43,size,Cloud,map:true);
            MapText(right+6,17,48,52,"米",Mathf.Lerp(40,23,detail),Cyan,true,true);
        }

        void RescueIcon(Rect rect, float alpha)
        {
            GUI.DrawTexture(rect,GameAssets.RescueBadge,ScaleMode.ScaleToFit,true,0,Opacity(Color.white,alpha),0,0);
        }

        // 伙伴在路线下沿，节点旗立在上沿。重合时同一位置仍能分辨两件事。
        void DrawTrack(ChaseRoute route)
        {
            float bx = route.Bird, gx = route.Flag;
            float detail = MapDetail;
            MapFlags(route);
            if (Chase.HasGoal && gx > 0)
            {
                float gy = route.Y(gx);
                float a = Mathf.Clamp01(gx/22) * (1-Mathf.Clamp01(Chase.PassedFor*3));
                float icon = Mathf.Lerp(55,40,detail);
                float flagX = Mathf.Clamp(gx+7,icon*.5f+4,416-icon*.5f);
                float flagY = Mathf.Min(175-icon,gy+2);
                painter.Icon(MapBox(gx-6,gy-6,12,12),595,700,100,100,Opacity(Gold,a));
                RescueIcon(MapBox(flagX-icon*.5f,flagY,icon,icon),a);
            }
            float by = route.Y(bx)-1;
            if (Chase.HasGoal) by -= 10*Mathf.Clamp01(1-Mathf.Abs(bx-gx)/38);
            // 小图保持头像轮廓，去掉反复扩散的定位圆环。
            float half = Mathf.Lerp(40,32,detail);
            painter.Icon(MapBox(bx-half,by-half,2*half,2*half),0,360,152,152,Color.white);
        }

        // 只在地图边缘和文字上下打光，不让闪光盖住读数。
        void Sparkles(float time, float strength, bool countdown)
        {
            if (strength <= .01f) return;
            if (countdown)
            {
                for (int i=0;i<7;i++)
                {
                    float t = Mathf.Repeat(.643f*i+time*(1.23f+i*.036f),1);
                    float x = 188 + Mathf.Repeat(73.25f*i+19,193), y = i%2==0 ? 15 : 72;
                    float r = 5+6*Mathf.Sin(t*Mathf.PI);
                    painter.Icon(MapBox(x-r,y-r-6*t,r*2,r*2),264,360,120,120,Opacity(Paper,strength*(1-t)));
                }
            }
            for (int i=0;i<3;i++)
            {
                float t = Mathf.Repeat(time*.7f+i/3f,1);
                float x = i == 1 ? 1 : 420*Mathf.SmoothStep(0,1,t);
                float y = i == 1 ? 175*(1-t) : i==0 ? 1 : 176;
                float r = 18*Mathf.Sin(Mathf.PI*t);
                Glow(x,y,1.63f*r,Opacity(countdown ? Gold : Cyan,.9f*strength));
                painter.Icon(MapBox(x-r,y-r,r*2,r*2),264,360,120,120,Opacity(Color.white,strength));
            }
        }

        // 材质按场景释放，不能 Destroy 共享图集或字体。
        void OnDisable() => worldFlags?.Reset();

        void OnDestroy()
        {
            worldFlags?.Dispose();
            painter?.Dispose();
        }
    }
}
