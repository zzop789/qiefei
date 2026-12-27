Shader "Qiefei/Winter Light"
{
    Properties { _Sun("Screen centre and radius in viewport units", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-400" "RenderType"="Transparent" }
        Pass
        {
            // Opaque actors and the ice shelf already own their depth. Only blend behind them.
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Sun;
            CBUFFER_END
            struct In { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Out { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Out Vert(In v)
            {
                Out o;
                o.position = TransformObjectToHClip(v.position);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                if (_Sun.z <= 0) return i.color;

                // One projected centre for both the disc and its diffuse light, even during the dolly.
                float2 p = (i.uv - _Sun.xy) / _Sun.zw;
                float r2 = dot(p,p);
                half3 sky = lerp(half3(.96,.825,.725), half3(.68,.783,.819), smoothstep(.24,.69,i.uv.y));
                sky = lerp(sky, half3(.36,.565,.69), smoothstep(.53,1.12,i.uv.y));
                sky = lerp(sky, half3(1,.815,.65), .58*exp2(-.048*r2));
                sky = lerp(sky, half3(1,.89,.705), .72*exp2(-.45*r2));
                half3 disc = lerp(half3(1,.845,.636), half3(1,.956,.803), smoothstep(-1,1,p.y));
                sky = lerp(sky, disc, 1-smoothstep(.92,1.05,r2));
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky = SRGBToLinear(sky);
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
