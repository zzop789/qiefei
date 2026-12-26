// Flow: FlightHud 提供同一插值帧的路线、尾挂点和计时。两遍绘制都不读 _Time，不接触相机投影。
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
        float4 _Route, _MapState, _Burst, _Bird, _Trail;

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
        float Band(float d, float r) { return 1.0 - smoothstep(r-.8, r+.8, abs(d)); }
        // 与 ChaseRoute.Y() 同一条曲线。缩放以旧旗子为锚点，先看全程再看最后一段。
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

            // 冲击环只前进一次。中心的白光收在企鹅周围，地平线与相机不抖动。
            float arc = saturate(t/.58);
            float2 q = hero+float2(_Bird.w*.06*arc,0);
            float radial = length(q/float2(.068+.32*arc,.08+.75*arc));
            float ring = Line(radial-1.0,(.001+.008*(1.0-arc))/(.093+.47*arc),aa*9);
            Over(result,float3(.9,1,1),flash*pulse*(.17+.48*exp2(-dot(hero,hero)*6.2)));
            Over(result,float3(.94,1,1),flash*ring*(1.0-arc)*(1.0-arc));
            // 由实际模型尾挂点出发，沿运动方向拉出三层有不同频率的气流。
            float2 tail = (uv-_Trail.xy)*screen;
            tail.y -= tail.x*_Trail.z;
            float back = saturate(-tail.x/max(.01,_Bird.x*_Bird.w));
            float wobble = .098*sin(t*11.6-back*16.0)*back+.028*cos(t*20.0-back*13.0);
            float w = r*(.25+.54*back)*(.94+.09*sin(t*10.4-back*15.0)+.04*sin(t*25.0-back*41.0));
            float across = abs(tail.y-r*wobble)/max(w,.001);
            float jet = saturate(.48-tail.x/(.59*r))*(.54+.46*smoothstep(0,.14,t));
            Over(result,float3(.1,.48,1),jet*(1-smoothstep(1.05,1.18,across))*.62);
            Over(result,float3(.03,.82,1),jet*(1-smoothstep(.79,.87,across))*.9);
            Over(result,float3(.49,1,1),jet*(1-smoothstep(.38,.46,across)));
            Over(result,float3(1,1,1),jet*(1-smoothstep(.18,.23,across)));
            // 弓形激波与连续的小尾环均使用当前模型尺寸，冲刺时绕过主体。
            float2 local = hero/r;
            local.y -= local.x*_Trail.z;
            float bow = local.x + local.y*local.y*.97 - 1.17;
            float mask = smoothstep(-3.1,-.92,local.x);
            Over(result,float3(.2,1,1),Line(bow-.16,.062,.065)*mask*.68);
            Over(result,float3(.95,1,1),Line(local.x+local.y*local.y*.68-1.24,.044,.073)*mask*.48);
            Over(result,float3(.92,1,1),Line(bow,.044,.044)*mask);
            for(int j=0;j<4;j++)
            {
                float age = (t-j*.16)/.83;
                float a = saturate(age);
                float2 origin = local - float2(.41-a*2.18,0);
                float radius = .28+1.89*(2*a-a*a);
                float rr = length(origin*float2(2.56,1))-radius;
                float e = (1.0-a)*(1.0-a)*step(0,age);
                Over(result,float3(.81,1,1),Line(rr,.056,.036)*e*flash);
            }
            // 白色冰晶以相同时间源向外飞散，避免系统时间穿透暂停。
            float2 stars = hero + float2(.24*_Bird.w*t*t,0);
            float sector = atan2(stars.y,stars.x)*5.73;
            float k = floor(sector);
            float magnitude = length(stars);
            float starX = (frac(sector)-.5)*.1745*magnitude;
            float starY = magnitude-(.047+(.21+.64*Rand(k*19.42))*t);
            float flake = sqrt(abs(starX)) + sqrt(abs(starY));
            float crystal = 1.0-smoothstep(.093,.14,flake+.14*t+.036*Rand(k*3.05));
            Over(result,float3(.93,1,1),crystal*flash*saturate(1.0-t/.84));
            float hole = smoothstep(.66,1.08,length(hero)/r);
            return half4(OutputColour(result.rgb/max(result.a,.001)),saturate(result.a*strength)*hole);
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
    }
}
