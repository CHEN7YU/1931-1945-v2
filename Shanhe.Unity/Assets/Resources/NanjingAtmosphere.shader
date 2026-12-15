Shader "Shanhe/Nanjing Atmosphere"
{
    Properties
    {
        _Noise("Cloud noise", 2D) = "gray" {}
        _Kind("Smoke, flame or ember", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Airborne particles"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                half _Kind;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fog : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.uv = uv;
                o.color = color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 q = i.uv * 2.0 - 1.0;
                half3 rgb;
                half alpha;
                if (_Kind < 0.5)
                {
                    float2 p = i.uv + float2(0.013, -0.024) * _Time.y;
                    half large = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 0.73 + i.color.r * 3.1).r;
                    half small = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 1.95 + i.color.g * 6.7).r;
                    half fine = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 4.1 + i.color.b * 4.3).r;
                    half clouds = large * 0.60 + small * 0.29 + fine * 0.11;
                    q.x += (large - 0.48) * 0.38;
                    q.y += (small - 0.49) * 0.24;
                    half falloff = saturate(1.0 - dot(q, q));
                    alpha = smoothstep(0.10, 0.89, falloff * (0.62 + clouds * 0.55) + (clouds - 0.50) * 1.2) *
                        smoothstep(0.0, 0.32, min(min(i.uv.x, 1.0 - i.uv.x), min(i.uv.y, 1.0 - i.uv.y))) * i.color.a;
                    rgb = i.color.rgb * lerp(0.49, 1.90, clouds);
                }
                else if (_Kind < 1.5)
                {
                    float2 p = i.uv * float2(1.2, 1.1) + float2(i.color.g * 5.3, -_Time.y * 0.98);
                    half curls = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p).r;
                    half tongues = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 2.75 + 0.39).r;
                    half falloff = sqrt(saturate(1.0 - i.uv.y));
                    half width = 0.82 * falloff * sqrt(falloff);
                    half flame = width - abs(q.x + (curls - 0.5) * (0.48 + i.uv.y * 0.88));
                    flame += (curls * 0.64 + tongues * 0.36 - 0.51) * (1.13 + i.uv.y * 0.53);
                    alpha = smoothstep(-0.06, 0.33, flame) * smoothstep(0.0, 0.19, i.uv.y) *
                        (1.0 - smoothstep(0.65, 0.98, i.uv.y)) * i.color.a;
                    half core = saturate(1.03 - i.uv.y * 1.24 - abs(q.x) * 0.45 + (tongues - 0.5) * 0.66);
                    rgb = lerp(half3(0.92, 0.09, 0.016), half3(3.35, 1.24, 0.24), core * core) * i.color.r;
                }
                else if (_Kind < 2.5)
                {
                    alpha = saturate(1.0 - dot(q, q)) * i.color.a;
                    rgb = half3(3.2, 0.76, 0.12) * i.color.rgb;
                }
                else
                {
                    half grain = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * 1.6).r;
                    half mottling = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * 4.3 + 0.41).r;
                    half edge = saturate(1.0 - dot(q, q) * 1.15);
                    alpha = smoothstep(0.08, 0.65, edge + (grain - 0.53) * 0.93 + (mottling - 0.5) * 0.42) *
                        smoothstep(0.0, 0.20, min(min(i.uv.x, 1.0 - i.uv.x), min(i.uv.y, 1.0 - i.uv.y))) * 0.90;
                    rgb = lerp(half3(0.019, 0.014, 0.011), half3(0.11, 0.072, 0.043), mottling);
                }
                return half4(MixFog(rgb, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
