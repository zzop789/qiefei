// Flow: 五位伙伴共享这份不透明材质。仅使用蒙皮后的法线、游戏主光和观察方向。
// 颜色图已烘焙短距离遮蔽，雪地反光和轮廓光在表面逐像素计算。无时间、速度或玩法输入。
Shader "Qiefei/AuroraSnowLight"
{
    Properties
    {
        [MainTexture] _BaseMap("角色图集", 2D) = "white" {}
        [MainColor] _BaseColor("基础颜色", Color) = (1, 1, 1, 1)
        _SnowColor("雪地反光", Color) = (.779, .82, .906, 1)
        _KeyWeight("主光强度", Range(0, 1)) = .712
        _EdgeTint("轮廓光颜色", Color) = (1, .796, .548, 1)
        _EdgeStrength("轮廓光强度", Range(0, 1)) = .94
        _EdgeFalloff("轮廓光收窄", Range(.8, 6)) = 2.55
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SnowColor;
            half4 _EdgeTint;
            half _KeyWeight;
            half _EdgeStrength;
            half _EdgeFalloff;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Aurora"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment SnowSurface
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Input
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Surface
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
            };

            Surface SurfaceVertex(Input input)
            {
                Surface o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.shadowCoord = GetShadowCoord(p);
                return o;
            }

            half4 SnowSurface(Surface i) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light key = GetMainLight(i.shadowCoord);
                half diffuse = saturate((dot(n, key.direction) + .16h) * .86207h);
                half3 snow = _SnowColor.rgb * (.83h + .138h * n.y + .234h * saturate(-n.y));
                half3 direct = _KeyWeight * key.color * key.shadowAttenuation * key.distanceAttenuation;
                half3 color = base * (snow + direct * diffuse);
                // 暖色只来自画面左上方，保留口鼻、眼眶和四肢的阴影层次。
                half across = saturate(dot(n, half3(-.7474h, .6644h, .01h)));
                half edge = pow(1.h - saturate(dot(n, v)), _EdgeFalloff);
                half wrap = across * across;
                half rim = edge * smoothstep(.12h, .89h, across) + .338h * wrap * wrap;
                color += _EdgeTint.rgb * _EdgeStrength * rim * (.416h + .584h * base);
                color += .014h * pow(saturate(dot(n, SafeNormalize(key.direction + v))), 24.h);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
