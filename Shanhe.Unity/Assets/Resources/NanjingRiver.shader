Shader "Shanhe/Nanjing River"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Name "River surface"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Wave(float2 p, float2 direction, float rate, float amp)
            {
                float theta = dot(p, direction) + _Time.y * rate;
                return cos(theta) * amp * saturate(1.0 - fwidth(theta) * 0.60);
            }

            float LatticeValue(int2 cell)
            {
                // Both sides of an edge must hash the same integer corner, even far from the origin.
                uint h = asuint(cell.x) * 0x9E3779B9u ^ asuint(cell.y) * 0x85EBCA6Bu;
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                return ((h ^ (h >> 16)) >> 8) * (1.0 / 16777216.0);
            }

            float ValueNoise(float2 p)
            {
                int2 cell = (int2)floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(LatticeValue(cell), LatticeValue(cell + int2(1, 0)), f.x),
                    lerp(LatticeValue(cell + int2(0, 1)), LatticeValue(cell + int2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float2 current = p + float2(_Time.y * 0.17, _Time.y * -0.074);
                float meander = ValueNoise(current * 0.16);
                float2 eddies = 2.2 * float2(ValueNoise(current * 0.91), ValueNoise(current * 0.67 + 29.7));
                float a = Wave(p + eddies, float2(0.90, 2.71), -0.75, 0.060);
                float b = Wave(p - eddies, float2(-1.3, 5.85), 1.53, 0.055);
                float c = Wave(p + eddies * 0.37, float2(3.92, 8.19), -2.22, 0.041);
                float d = Wave(p, float2(-7.23, 18.34), 2.15, 0.037);
                float3 n = normalize(float3(a * 0.3 - b * 0.29 + c + d * 0.34, 1, a + b + c + d));
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float horizon = pow(1 - saturate(dot(n, v)), 3.8);
                float3 murk = lerp(float3(0.034, 0.066, 0.057), float3(0.067, 0.107, 0.093), meander);
                float3 sky = lerp(float3(0.12, 0.20, 0.23), float3(0.29, 0.38, 0.41), saturate((1-v.y) * 0.90));
                float3 halfAngle = SafeNormalize(v + GetMainLight().direction);
                float sun = pow(saturate(dot(n, halfAngle)), 72) * 0.37;
                float broad = (a + b + c) * 0.10 + (meander - 0.5) * 0.032;
                float3 color = lerp(murk + broad, sky + broad * 1.28, 0.25 + 0.75 * horizon);
                color += sun * float3(0.88, 0.71, 0.48);
                half fog = ComputeFogFactorZ0ToFar(max(0, -TransformWorldToView(i.positionWS).z - _ProjectionParams.y));
                return half4(MixFog(max(color, 0.015), fog), 1);
            }
            ENDHLSL
        }
    }
}
