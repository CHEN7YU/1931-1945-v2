Shader "Shanhe/FirstPersonHandSkin"
{
    Properties
    {
        _BaseMap ("Skin color atlas", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Skin normal atlas", 2D) = "bump" {}
        _BumpScale ("Crease relief", Range(0,2)) = 1
        _Smoothness ("Skin smoothness", Range(0,1)) = 0.42
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _EmissionColor ("Emission", Color) = (0,0,0,1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "HandsForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment HandsFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #define _NORMALMAP 1
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float Crease(float2 p, float center, float bend, float width)
            {
                float d = (p.y - center - bend * p.x * p.x) / width;
                return exp2(-d * d);
            }

            float PalmRelief(float2 p)
            {
                // Both hands share mirrored islands at the bottom of the character atlas.
                float across = (p.x - 104.0) / 68.0;
                float fade = 1.0 - smoothstep(0.55, 1.0, abs(across));
                float2 palm = float2(across, p.y);
                float folds = Crease(palm, 129.0, 27.0, 2.8)
                            + 0.65 * Crease(palm, 149.0, 19.0, 2.0)
                            + 0.37 * Crease(palm, 162.0, -14.0, 2.4);
                return folds * fade;
            }

            half4 HandsFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                float side = input.uv.x < 0.5 ? 1.0 : -1.0;
                float2 atlas = float2(min(input.uv.x, 1.0 - input.uv.x), 1.0 - input.uv.y) * 2048.0;
                atlas.y -= 1728.0;
                float folds = PalmRelief(atlas);
                float2 creaseSlope = float2(PalmRelief(atlas + float2(side, 0.0)) - folds,
                                            folds - PalmRelief(atlas + float2(0.0, 1.0)));
                float ripple = sin(atlas.x * 2.4 + sin(atlas.y * 1.6)) * sin(atlas.y * 3.1 + atlas.x * 0.4);
                half detailFade = 1.0h - smoothstep(0.75h, 2.6h, length(fwidth(atlas)));
                surface.normalTS = normalize(half3(surface.normalTS.xy + detailFade *
                    (creaseSlope * 0.72h + half2(ripple, -ripple) * 0.035h), surface.normalTS.z));
                surface.albedo *= 1.0h - (folds * 0.17h + ripple * 0.034h) * detailFade;
                half pad = smoothstep(0.08h, 0.30h, surface.albedo.g);
                surface.smoothness = saturate(_Smoothness + 0.13h * pad -
                    0.19h * length(surface.normalTS.xy) - 0.09h * folds * detailFade);

                InputData lighting;
                InitializeInputData(input, surface.normalTS, lighting);
                InitializeBakedGIData(input, lighting);
                half4 color = UniversalFragmentPBR(lighting, surface);
                half3 normal = TransformWorldToViewDir(lighting.normalWS);
                half3 reflected = TransformWorldToViewDir(reflect(-lighting.viewDirectionWS, lighting.normalWS));
                half3 key = half3(-0.25h, 0.69h, 0.68h);
                half fill = saturate(0.45h + dot(normal, key) * 0.55h);
                half sheen = pow(saturate(dot(reflected, key)), lerp(4.0h, 13.0h, surface.smoothness));
                color.rgb += surface.albedo * (0.32h * fill + 0.11h) +
                    sheen * (0.072h + 0.09h * surface.smoothness) * half3(1.0h, 0.87h, 0.73h);
                return half4(MixFog(color.rgb, lighting.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
