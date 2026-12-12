Shader "Shanhe/FirstPersonCartridgeMetal"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _MetallicGlossMap ("Metallic and smoothness", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0,1)) = 1
        _CloseupReflection ("Close-up reflection", Range(0,1)) = 1
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _EmissionColor ("Emission", Color) = (0,0,0,1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "CartridgeForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment CartridgeFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #define _METALLICSPECGLOSSMAP 1
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half _CloseupReflection;

            half4 CartridgeFragment(Varyings input) : SV_Target
            {
                half4 color;
                LitPassFragment(input, color);
                half3 normal = NormalizeNormalPerPixel(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 reflected = TransformWorldToViewDir(reflect(-view, normal));
                // A cartridge-only softbox reflection follows the curved surface as the wrist turns.
                half panel = saturate(dot(reflected, half3(-0.2h, 0.73h, 0.653h)));
                half glint = pow(panel, 22.0h) * _CloseupReflection;
                color.rgb += glint * half3(0.72h, 0.61h, 0.44h);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
