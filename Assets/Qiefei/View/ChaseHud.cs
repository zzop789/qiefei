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
            CancelSlider();
            soundOpen = false;
        }

        // 使用同一次插值的分数、相机和模型。主动暂停不重复推进动效。
        public void ShowFlight(RunFrame pose, ChaseProjection view)
        {
            display = pose;
            projection = view;
            Chase = new ChaseReading(pose, Snow, tuning ?? defaults, snowStyle == null || snowStyle.TrackEnabled > 0);
        }

        float MapWidth => Mathf.Clamp(width * .288f, width < 1020 ? 338 : 372, 464);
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
                float angle = phase - .83f*n;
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

        // 大部分航程保持安静。95% 时由金色的剩余米数接棒，百分比缩至左侧。
        void DrawMap()
        {
            if (Event.current.type != EventType.Repaint || !HasMap) return;
            var c = Chase;
            var route = new ChaseRoute(c);
            painter.Map(MapBox(-40,-40,500,257), c, route, tuning);
            float time = c.Clock;
            float spring = tuning.DigitBounce * (tuning.SoftFlash > 0 ? .68f : 1);
            float gleam = tuning.SoftFlash > 0 ? .44f : 1f;
            Color accent = c.Hot ? Gold : c.Passed ? Cyan : Aqua;
            DrawTrack(route, accent);

            // 第一次还没有可比较的成绩。地图只展示当前里程和滑停含义，不冒充 0%。
            if (!c.HasGoal)
            {
                painter.Icon(MapBox(19,14,18,18),300,700,100,100,Quiet);
                MapText(43,8,157,31,"本局航线",17,Quiet);
                MapText(20,35,193,34,"滑停后留下雪痕",19,Cloud);
                Digits(c.Metres.ToString("N0",Numbers),360,42,44,Aqua,map:true,maxWidth:162);
                MapText(373,27,34,36,"米",23,Aqua);
                return;
            }

            painter.Icon(MapBox(18,13,19,19),300,700,100,100,c.Hot ? Gold : c.Passed ? Cyan : Quiet);
            string target = c.Target >= 100 ? c.Target.ToString("N0",Numbers) : c.Target.ToString("0.#",Numbers);
            if (c.Tied)
            {
                MapText(20,34,190,36,"追平上局",24,Cloud);
                Digits("100.0%",393,41,51,Aqua,map:true);
                return;
            }
            if (!c.Hot && !c.Passed)
            {
                MapText(43,8,160,31,"上局雪痕",17,Quiet);
                MapText(20,34,195,36,target+" 米",24,Cloud);
                Color tone = Color.Lerp(Color.Lerp(Cloud,Aqua,c.Approach), new Color32(255,226,148,255),
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.99f,c.Approach)));
                float size = 42 + 10*c.Approach;
                float phase = 2*Mathf.PI*(time*1.15f + 2.2f*Mathf.Pow(Mathf.Max(0,c.Ratio-.56f),2));
                Digits(Percentage(c.Tenths),358,41,size,tone,c.Approach*5.25f*spring,phase,true);
                Digits("%",393,46,32,tone,map:true);
                painter.Icon(MapBox(213,25,36,36),200,700,100,100,Opacity(tone,.45f+.55f*c.Approach));
                return;
            }

            MapText(42,7,199,32,c.Hot ? "上局 "+target+" 米" : "已超越上局",17,c.Hot ? Paper : Cloud);
            Digits(Percentage(c.Tenths)+"%",104,54,28,accent,map:true,maxWidth:86);
            if (c.Hot)
            {
                string metres = c.Metres.ToString(Numbers);
                float size = Mathf.Min(55f, 113f / (.57f * metres.Length));
                float start = 365 - size*.57f*metres.Length;
                float bounce = 6f + 3.4f*Mathf.InverseLerp(tuning.CountdownPercent,100f,c.Ratio*100);
                Glow(.5f*(start+365),42,57,Opacity(Gold,.24f*gleam));
                MapText(start-63,26,60,41,"还差",22,Paper,true,true);
                Digits(metres,365,42,size,Gold,bounce*spring,14.8f*time,true);
                MapText(377,27,38,40,"米",21,Paper);
                Sparkles(time,gleam,true);
            }
            else if (c.Boosting)
            {
                float q = (c.BurstAge-.113f)/.111f;
                float pop = Mathf.Exp(-q*q);
                painter.Icon(MapBox(171,22,43,43),200,700,100,100,Cyan);
                Glow(293,43,75,Opacity(Cyan,.28f*gleam));
                MapText(205,9,191,64,"全速冲刺",34 + 4*pop,Cloud,true,true);
                Sparkles(c.BurstAge,gleam*c.Glow,false);
            }
            else
            {
                // PassSeconds 控制越线提示的停留，持续领先米数不会消失。
                if (c.PassedFor > snowStyle.PassSeconds)
                    MapText(137,26,75,36,"领先",18,Quiet,true,true);
                Digits("+"+c.Metres.ToString("N0",Numbers),359,42,42,Cloud,c.Glow*4*spring,time*10,true,151);
                MapText(373,24,34,44,"米",23,Cyan);
            }
        }

        // 头像和旗共用 GPU 路线的 Y 坐标。快追上时头像从旗杆下掠过，不盖住旗面。
        void DrawTrack(ChaseRoute route, Color accent)
        {
            float bx = route.Bird, gx = route.Flag;
            if (Chase.HasGoal)
            {
                float step = 352f * .1f / route.Span;
                for (int n=1; n<=10; n++)
                {
                    if (n%5 != 0 && route.Span > .47f) continue;
                    float x = gx - n*step;
                    if (x<10 || x>400 || Mathf.Abs(x-bx)<24) continue;
                    float y = route.Y(x);
                    painter.Icon(MapBox(x-5,y-5,10,10),595,700,100,100,Ink);
                    painter.Icon(MapBox(x-3,y-3,6,6),595,700,100,100,x>bx ? Paper : accent);
                }
                if (gx > 0)
                {
                    float gy = route.Y(gx);
                    float a = Mathf.Clamp01(gx/22);
                    painter.Icon(MapBox(gx-4,gy-51,35,54),160,360,100,152,Opacity(Color.white,a));
                    painter.Icon(MapBox(gx-7,gy-7,14,14),595,700,100,100,Opacity(Ink,a));
                    painter.Icon(MapBox(gx-5,gy-5,10,10),595,700,100,100,Opacity(Gold,a));
                }
            }
            float by = route.Y(bx)-1+8*Mathf.Clamp01(1-Mathf.Abs(bx-gx)/38);
            float q = Mathf.Repeat(Chase.Clock*1.24f,1);
            float r = 21 + q * 12;
            painter.Icon(MapBox(bx-r,by-r,2*r,2*r),484,700,100,100,Opacity(Cloud,.62f*(1-q)));
            painter.Icon(MapBox(bx-32,by-32,64,64),0,360,152,152,Color.white);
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
        void OnDestroy() => painter?.Dispose();
    }
}
