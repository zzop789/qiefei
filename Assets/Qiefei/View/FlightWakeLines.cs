using UnityEngine;
using UnityEngine.Rendering;

namespace Qiefei
{
    // Flow: 尾挂点历史 -> 贴着航迹的柔光带和三条开放细丝。所有绘制对象随舞台创建和释放。
    internal sealed class FlightWakeLines
    {
        internal const int TrailPoints = 32;
        const int Keys = 8;
        static readonly Color Mist = new Color32(217, 248, 255, 255);
        static readonly Color Ice = new Color32(166, 235, 255, 255);
        readonly LineRenderer core, glow;
        readonly LineRenderer[] threads = new LineRenderer[3];
        readonly Vector3[] ribbon = new Vector3[TrailPoints], strand = new Vector3[TrailPoints];
        readonly Gradient gradient = new Gradient();
        readonly GradientColorKey[] colours = new GradientColorKey[Keys];
        readonly GradientAlphaKey[] alphas = new GradientAlphaKey[Keys];

        internal FlightWakeLines(Transform parent, Material material)
        {
            Transform root = ArcticStage.Group(parent, "Flight wake");
            glow = MakeLine(root, "Trail glow", material, 1, .26f);
            core = MakeLine(root, "Trail core", material, 2, .16f);
            for (int i = 0; i < threads.Length; i++)
                threads[i] = MakeLine(root, "Air filament " + (i+1), material, 3, .48f);
        }

        // 同一条材质利用宽度方向的 UV 淡出两侧。开放线段在尾端自然消失。
        static LineRenderer MakeLine(Transform parent, string name, Material material, int order, float endWidth)
        {
            var line = ArcticStage.Group(parent, name).gameObject.AddComponent<LineRenderer>();
            line.enabled = false;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.sortingOrder = order;
            line.positionCount = TrailPoints;
            line.widthCurve = AnimationCurve.Linear(0,1,1,endWidth);
            return line;
        }

        internal void Hide()
        {
            core.enabled = glow.enabled = false;
            foreach (var line in threads) line.enabled = false;
        }

        // 时间取自已显示的快照。反复绘制同一个暂停帧既不改变形状，也不消耗随机状态。
        internal void DrawTrail(Vector3[] path, float[] speeds, float time, in FlightWakeSettings.Values settings)
        {
            float t = time * settings.DriftRate;
            float span = Vector3.Distance(path[0], path[TrailPoints-1]);
            float gain = Mathf.SmoothStep(0,1,Mathf.Clamp01(speeds[0]*1.34f));
            float drift = settings.DriftMetres * gain * Mathf.Clamp01(span*.27f);
            float width = settings.CoreWidth * Mathf.Lerp(.74f, 1.55f, gain);

            // 低频中心线缓缓偏移，尾端延后。第一点始终锁在当前挂点，贴地掠过不往雪面下画。
            for (int i=0; i<TrailPoints; i++)
            {
                float p = i / (TrailPoints - 1f);
                float offset = .68f*p*Mathf.Sin(t*1.72f-4.9f*p) + .22f*p*Mathf.Sin(t*2.7f-7.5f*p);
                ribbon[i] = FloatAt(path[i], drift*offset);
            }
            Draw(glow,ribbon,width*settings.GlowWidthMultiplier,Ice,settings.GlowAlpha,speeds);
            Draw(core,ribbon,width,Mist,.62f,speeds);

            // 三条错相曲线沿运动历史向后展开。幅度与透明度分别衰减，避免等距脉冲。
            for (int k=0; k<threads.Length; k++)
            {
                float sign=k==0 ? 0 : k==1 ? 1 : -1;
                float phase=t*(1.63f+.32f*k)+k*2.05f;
                float first=sign*.82f + .41f*Mathf.Sin(phase);
                float second=1.16f*Mathf.Sin(phase-2.1f)+.16f*sign;
                float last=sign*.39f+Mathf.Sin(phase-4.2f);
                for (int i=0; i<TrailPoints; i++)
                {
                    float p=i/(TrailPoints-1f), q=1-p;
                    float spread=3*q*q*p*first+3*q*p*p*second+p*p*p*last;
                    float ripple=.21f*Mathf.Sin(2.2f*phase-10*p)*p;
                    strand[i]=FloatAt(ribbon[i],drift*(spread+ripple));
                }
                Draw(threads[k], strand, width*(k==0 ? .28f : .23f),Color.white,
                    settings.FilamentAlpha*(k==0 ? .98f : .78f),speeds);
            }
        }

        static Vector3 FloatAt(Vector3 point, float offset)
        {
            point.y += offset * Mathf.Clamp01((point.y-.05f)*2f);
            return point;
        }

        // Unity 曲线最多八个颜色键。几何按更密的 32 点绘制，颜色取同段的历史空速。
        void Draw(LineRenderer line, Vector3[] path, float width, Color tint, float opacity, float[] speeds)
        {
            line.enabled = opacity > 0 && speeds[0] > .01f;
            if (!line.enabled) return;
            for(int i=0;i<Keys;i++)
            {
                float p=i/(Keys-1f);
                float speed=speeds[Mathf.RoundToInt(p*(TrailPoints-1))];
                float flow=Mathf.SmoothStep(0,1,Mathf.Clamp01(speed*1.34f));
                colours[i]=new GradientColorKey(Color.Lerp(tint,Color.white,.29f*(1-p)),p);
                alphas[i]=new GradientAlphaKey(opacity*flow*(1-p*p*(3f-2f*p)),p);
            }
            gradient.SetKeys(colours,alphas);
            line.colorGradient=gradient;
            line.widthMultiplier=width;
            line.SetPositions(path);
        }
    }
}
