Shader "Qiefei/World Flag"
{
    Properties
    {
        _MainTex ("Pennant", 2D) = "white" {}
        _Gust ("Phase, gust, opacity, pole extension", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Gust;
            CBUFFER_END
            struct Vertex { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Vertex v)
            {
                Varyings o;
                float3 p = v.position;
                p.y += _Gust.w * (v.uv.x < 0 ? v.uv.y : 1);
                if (v.uv.x >= 0)
                {
                    // Use the paused display clock. Wind propagates from the seam to the loose tip.
                    float u = v.uv.x;
                    float phase = 7.3 * u + .62 * v.uv.y - _Gust.x;
                    float wave = sin(phase);
                    float bend = (.055 + .11 * _Gust.y) * u;
                    p.y += bend * (.74 * wave + .26 * sin(phase * 1.65));
                    p.z += bend * 1.34 * cos(phase);
                    p.x -= (.026 + .16 * _Gust.y) * u * u * (.65 - .35 * wave);
                    v.color.rgb *= 1 + (.09 + .11 * _Gust.y) * u * cos(phase + .6);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    if (v.uv.x < 0) v.color.rgb = SRGBToLinear(v.color.rgb);
                #endif
                o.color = half4(v.color.rgb, v.color.a * _Gust.z);
                o.position = TransformObjectToHClip(p);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 cloth = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return i.uv.x < 0 ? i.color : cloth * i.color;
            }
            ENDHLSL
        }
    }
}
