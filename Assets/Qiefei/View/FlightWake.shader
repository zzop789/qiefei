Shader "Qiefei/Flight Wake"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 尾流共用一份无纹理材质。沿线宽做软边，窄丝在掠过亮天空时仍能看见。
            struct Vertex { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; half4 color : COLOR; float across : TEXCOORD0; };

            Varyings Vert(Vertex input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.color = input.color;
                output.across = 2.0 * input.uv.y - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half alpha = 1.0 - smoothstep(.36, 1.0, abs(input.across));
                return half4(input.color.rgb, input.color.a * alpha);
            }
            ENDHLSL
        }
    }
}
