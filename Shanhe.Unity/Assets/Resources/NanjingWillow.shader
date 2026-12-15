Shader "Shanhe/Nanjing Willow"
{
    Properties
    {
        _BaseMap("Willow twig opacity", 2D) = "white" {}
        _BaseColor("Seasonal leaf tint", Color) = (0.32, 0.41, 0.14, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off
        Pass
        {
            Name "Backlit willow foliage"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fog : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(positionOS);
                p.x += sin(_Time.y * 1.89 + p.z * 0.32 + p.y) * 0.063 * (1 - uv.y);
                p.z += cos(_Time.y * 1.27 + p.x * 0.38) * 0.043 * (1 - uv.y);
                o.positionCS = TransformWorldToHClip(p);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 twig = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(twig.a - 0.28);
                half facing = abs(dot(GetMainLight().direction, SafeNormalize(i.normalWS)));
                half3 color = _BaseColor.rgb * (0.43 + 0.54 * facing) * twig.rgb;
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
