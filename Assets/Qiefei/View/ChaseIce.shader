// Flow: FlightHud 提供同一插值帧的路线、尾挂点和计时。所有绘制都不读 _Time，不接触相机投影。
Shader "Qiefei/ChaseIce"
{
    Properties { _MainTex("追逐图集", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _Route, _MapState, _Burst, _Bird, _Trail, _Flag, _Partner, _HintTint;

        struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        Pixel vert(appdata_img v)
        {
            Pixel o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = float2(v.texcoord.x, 1.0 - v.texcoord.y);
            return o;
        }
        // IMGUI 的屏幕后备缓冲按显示颜色混合。图集先还原到 sRGB，避免再次压暗底色。
        half3 OutputColour(half3 rgb) { return saturate(rgb); }
        float Band(float d, float r)
        {
            float edge = max(.8, .54*fwidth(d));
            return 1.0 - smoothstep(r-edge, r+edge, abs(d));
        }
        // 与 ChaseRoute.Y() 同一条曲线。缩放以伙伴为锚点，先看全程再看最后一段。
        float TrailHeight(float x)
        {
            float a = 1.0 + (x - _Route.x) * _Route.z / 352.0;
            return 125.0 + 9.7*sin(a*12.7+.7) + 5.7*sin(a*23.48-1.2) - 5.5*sin(a*5.7-3.0);
        }
        half4 RoutePixel(Pixel i) : SV_Target
        {
            float2 p = i.uv * float2(500,257) - 40;
            float2 corner = max(abs(p-float2(210,88.5))-float2(190,68.5),0.0);
            float sd = length(corner)-19.0;
            float warm = _MapState.y, passed = _MapState.z, amount = _MapState.w;
            float t = _MapState.x;
            float3 gold = float3(1,.8,.31), ice = float3(.49,.94,1);
            float3 tone = lerp(lerp(float3(.48,.96,.83),gold,warm),ice,passed);
            float outside = max(0.0,sd);
            float fade = exp2(-outside*outside*.005);
            float halo = fade * amount * (.4 * warm + .43 * passed);
            if (sd>1.25) return half4(OutputColour(tone),halo);
            float2 uv = clamp(p,float2(.5,.5),float2(419.5,176.5)) / 512.0;
            half3 col = tex2D(_MainTex,float2(uv.x,1.0-uv.y)).rgb;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                col = LinearToGammaSpace(col);
            #endif
            // 上半区给主读数保留足够深的底色。
            float2 g = (p-float2(342,28))/float2(151,93);
            col += exp2(-dot(g,g)*1.3) * (gold*warm*.25 + float3(0,.65,1)*passed*.2);
            float trail = p.y-TrailHeight(p.x);
            col += .044 * (Band(trail-23,.65)+Band(trail-30,.65));
            float gx = _Route.x, bx = _Route.y;
            float from = max(-10.0, gx-352.0/_Route.z);
            float to = (passed > .5 || _Route.w < .5) ? 432 : gx;
            if (p.x>=from && p.x<=to)
            {
                col = lerp(col,float3(.03,.13,.21),.8*Band(trail,5.25));
                if (p.x <= bx)
                {
                    col = lerp(col,tone*.64,Band(trail,3.2));
                    col = lerp(col,tone,Band(trail,1.95));
                }
                else
                {
                    float2 q = float2(frac((p.x-bx)/12.5)*12.5-6.25,trail);
                    col = lerp(col,float3(.92,.98,1),Band(length(float2(max(0,abs(q.x)-2.0),q.y)),1.6));
                }
            }
            // 只有进入倒数后才有金光扫过小地图，不改变屏幕其余部分。
            float sweep = (p.x+.45*p.y+58-frac(t*.87)*573.0)/48.0;
            col += amount * warm * exp2(-sweep*sweep*2.0) * float3(.15,.13,.08);
            float dist = length(p-float2(gx,TrailHeight(gx)));
            col += gold*exp2(-dist*dist*.0026)*amount*.42*_Route.w;
            float border = lerp(.62,1.42,max(passed,warm));
            float3 edge = lerp(float3(.58,.78,.86),tone,max(warm,passed));
            col = lerp(col,edge,Band(sd+.65,border)*lerp(.57,1.0,max(warm,passed)));
            return half4(OutputColour(col),max(halo,.98*(1.0-smoothstep(-.55,1.2,sd))));
        }

        // 扇区索引固定。打散相邻粒子的速度，避免每轮出现整齐移动的一排横线。
        float Rand(float n)
        {
            float h = frac(n*.1031);
            h *= h+33.33;
            return frac(h*(h+h));
        }
        float Line(float d, float width, float aa)
        {
            return 1.0 - smoothstep(max(0.0,width-aa), width+aa, abs(d));
        }
        // 锥形速度线从画面前方发散。每个角扇区独立推进，线条不会扫过准星中心。
        float Rays(float2 p, float t, float rows, float salt)
        {
            float lane = atan2(p.y,p.x) * (rows/6.2831853) + salt;
            float k = floor(lane);
            float seed = Rand(k*23.78+salt);
            float phase = frac(seed*19.75 + t*(1.05 + .95*Rand(k+82.0)));
            float progress = .24 + 1.08*phase*phase;
            float v = length(p)-progress;
            float width = (.023+.20*seed*seed)*saturate(v*2.9+.09);
            float center = frac(lane)-.5+(Rand(k*5.4)-.5)*.52;
            return Line(center,width,.021) * smoothstep(0,.024,v) * (1-smoothstep(.32,.75,v))
                * (.2+.8*seed) * sin(phase*3.14159265);
        }
        // 水平掠过的冰粒，拖尾方向沿航向，长短、粗细和相位均可复现。
        float Ice(float2 uv, float t, float rows)
        {
            float h = uv.y*rows;
            float k = floor(h);
            float seed = Rand(k*13.12);
            float u = frac(uv.x*.73+t*(.79+seed)+Rand(k*41.33));
            float life = smoothstep(.61,.92,u)*(1.0-smoothstep(.91,.963,u));
            float w = .022+.096*seed*seed;
            float y = frac(h) - .25 - Rand(k*13.33)*.45 + (uv.x-.5)*(.5-uv.y)*.4;
            return Line(y,w*life,.032)*life*(.29+seed*.63);
        }
        // 先在透明效果层上合成，最后和游戏画面只混合一次，HUD 在这之后绘制。
        void Over(inout float4 result, float3 color, float gain)
        {
            float a = saturate(gain);
            result = result*(1.0-a)+float4(color,1.0)*a;
        }
        half4 BurstPixel(Pixel i) : SV_Target
        {
            float t = _Burst.x, strength = _Burst.y, flash = _Burst.z, pulse = _Burst.w;
            float2 uv = i.uv;
            float2 screen = float2(_Bird.w,1.0);
            float2 p = (uv - float2(.605,lerp(_Bird.y,.48,.72)));
            float2 hero = (uv-_Bird.xy)*screen;
            float aa = max(.00036,.85/_ScreenParams.y);
            float r = max(.024, _Bird.z*.84);
            float4 result = 0;
            float edge=smoothstep(.20,.83,length(p*screen));
            float band=smoothstep(.19,.54,abs(uv.y-.5));
            float3 blue = lerp(float3(.0,.73,.98),float3(.085,.345,.79),max(band,edge*.89));
            Over(result,blue,flash*(.038+.54*edge+.38*band));
            float rays = Rays(p,t,118,6.41);
            float rays2 = Rays(p,t,155,5.5);
            Over(result,float3(.1,.91,1),rays2*.83*flash);
            Over(result,float3(.84,1,1),rays*.89*flash);
            Over(result,float3(.75,.97,1),Ice(uv,t,44)*flash*.65);

            // 起始白光和周边速度线负责冲击感。尾流只用开放的羽状气丝，贴着真实尾挂点。
            Over(result,float3(.9,1,1),flash*pulse*(.17+.48*exp2(-dot(hero,hero)*6.2)));
            float2 tail = (uv-_Trail.xy)*screen;
            tail.y -= tail.x*_Trail.z;
            float b = saturate(-tail.x/max(.01,_Trail.x*_Bird.w));
            float jet = (1-smoothstep(-.16*r,.08*r,tail.x)) * (.62+.38*smoothstep(0,.13,t));
            float ridge = tail.y/r - b*(.21*sin(t*4.9-b*6.6)+.095*cos(t*7.8-b*9.1));
            float mist = ridge/(.27+.59*b);
            Over(result,float3(.11,.68,.98),jet*exp2(-mist*mist)*.6);
            Over(result,float3(.51,.96,1),jet*exp2(-mist*mist*3.2)*.48);
            Over(result,float3(.93,1,1),jet*exp2(-mist*mist*22)*(.92-.68*b));
            [unroll] for(int j=0;j<3;j++)
            {
                float k = (float)j;
                float gust = t*(5.7+.94*k)+k*2.19;
                float spread = b*(1.0-.65*b);
                float arc = spread*((k-1)*.84+.71*sin(gust-b*7.9)+.22*cos(gust*1.6-b*13.4));
                float thread = Line(r*(ridge-arc),r*(.022+.022*(1-b)),aa);
                Over(result,float3(.92,1,1),jet*thread*(.79-.51*b));
            }
            // 白色冰晶以相同时间源向外飞散，避免系统时间穿透暂停。
            float2 stars = hero + float2(.24*_Bird.w*t*t,0);
            float sector = atan2(stars.y,stars.x)*5.73;
            float k = floor(sector);
            float magnitude = length(stars);
            float starX = (frac(sector)-.5)*.1745*magnitude;
            float starY = magnitude-(.035+.08*Rand(k*2.72)+(.17+.78*Rand(k*19.42))*t);
            float flake = sqrt(abs(starX)) + sqrt(abs(starY));
            float crystal = 1.0-smoothstep(.093,.14,flake+.14*t+.036*Rand(k*3.05));
            Over(result,float3(.93,1,1),crystal*flash*saturate(1.0-t/.84));
            // 主角与刚救出的伙伴都需要保留轮廓。逐渐退去周边光，避免硬边暗圈。
            float hole = smoothstep(.61,1.76,length(hero)/r);
            float2 other = (uv-_Partner.xy)*screen;
            hole *= lerp(1,smoothstep(.51,1.78,length(other)/r),_Partner.z);
            return half4(OutputColour(result.rgb/max(result.a,.001)),saturate(result.a*strength)*hole);
        }
        // 旗杆侧固定，越靠外缘越自由。所有场合读取同一个本局时钟和同一张 RGBA 旗面。
        half4 FlagPixel(Pixel i) : SV_Target
        {
            float2 p = i.uv;
            float phase = _Flag.x * 5.6 + _Flag.y;
            p.y += p.x*(.038*sin(phase-5.4*p.x)+.012*sin(1.61*phase-8.0*p.x));
            p.x += p.x*p.x*.012*cos(phase-4*p.x);
            half4 ink = tex2D(_MainTex,float2(p.x,1-p.y));
            #if !defined(UNITY_COLORSPACE_GAMMA)
                ink.rgb = LinearToGammaSpace(ink.rgb);
            #endif
            ink.a *= _Flag.z * step(0,p.y)*step(p.y,1)*step(p.x,1);
            return ink;
        }

        // 142 × 60 的局部画布。先合并带圆角的矩形和朝右的尖角，再描一次连续的边。
        half4 HintPixel(Pixel i) : SV_Target
        {
            float2 p = i.uv * float2(142,60) - float2(4,30);
            float2 q = abs(p - float2(61,0)) - float2(45,8);
            float box = length(max(q,0)) + min(max(q.x,q.y),0.0) - 16;
            float tip = (abs(p.x-121) + 1.17*abs(p.y) - 10.5) * .65;
            float d = min(box,tip);
            float aa = max(.55, .65*fwidth(d));
            float face = 1 - smoothstep(-aa,aa,d);
            float rim = smoothstep(-1.45-aa,-1.45+aa,d);
            float3 ink = lerp(float3(.087,.222,.301),float3(.036,.123,.181),saturate(.5+p.y/48));
            float3 rgb = lerp(ink,_HintTint.rgb,.84*rim);
            float shadow = .18 * saturate(1-max(d,0)*.27);
            return half4(OutputColour(lerp(ink,rgb,face)), _HintTint.w*lerp(shadow,.96,face));
        }
        ENDCG
        Pass
        {
            Name "ChaseMap"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment RoutePixel
            ENDCG
        }
        Pass
        {
            Name "ChaseBlast"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment BurstPixel
            ENDCG
        }
        Pass
        {
            Name "NodeFlag"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment FlagPixel
            ENDCG
        }
        Pass
        {
            Name "NodeHint"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment HintPixel
            ENDCG
        }
    }
}
