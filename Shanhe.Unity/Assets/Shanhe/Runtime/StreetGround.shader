Shader "Shanhe/StreetGround"
{
    Properties
    {
        _StoneColor ("Paving albedo", 2D) = "white" {}
        [Normal] _StoneNormal ("Paving normal", 2D) = "bump" {}
        _StoneSurface ("Paving metallic, AO, smoothness", 2D) = "white" {}
        _MudColor ("Earth albedo", 2D) = "white" {}
        [Normal] _MudNormal ("Earth normal", 2D) = "bump" {}
        _MudSurface ("Earth metallic, AO, smoothness", 2D) = "white" {}
        [HideInInspector] _BaseMap ("Depth pass texture", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Depth pass color", Color) = (1,1,1,1)
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "StreetForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            TEXTURE2D(_StoneColor); SAMPLER(sampler_StoneColor);
            TEXTURE2D(_StoneNormal); SAMPLER(sampler_StoneNormal);
            TEXTURE2D(_StoneSurface); SAMPLER(sampler_StoneSurface);
            TEXTURE2D(_MudColor); SAMPLER(sampler_MudColor);
            TEXTURE2D(_MudNormal); SAMPLER(sampler_MudNormal);
            TEXTURE2D(_MudSurface); SAMPLER(sampler_MudSurface);
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                half mud : TEXCOORD3;
                half fog : TEXCOORD4;
                half wet : TEXCOORD5;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normal.normalWS;
                output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.mud = input.color.r;
                output.wet = input.color.g;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 stoneUV = input.positionWS.xz / 2.0;
                float2 mudUV = input.positionWS.xz / 1.3;
                half amount = smoothstep(0.1h, 0.9h, input.mud);
                half3 stone = SAMPLE_TEXTURE2D(_StoneColor, sampler_StoneColor, stoneUV).rgb;
                half3 earth = SAMPLE_TEXTURE2D(_MudColor, sampler_MudColor, mudUV).rgb;
                half4 stoneSurface = SAMPLE_TEXTURE2D(_StoneSurface, sampler_StoneSurface, stoneUV);
                half4 mudSurface = SAMPLE_TEXTURE2D(_MudSurface, sampler_MudSurface, mudUV);
                half3 stoneNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_StoneNormal, sampler_StoneNormal, stoneUV), 0.65h);
                half3 mudNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_MudNormal, sampler_MudNormal, mudUV), 0.6h);
                half wet = saturate(input.wet);
                half3 tangentNormal = normalize(lerp(lerp(stoneNormal, mudNormal, amount), half3(0,0,1), wet * 0.32h));
                half3 normal = normalize(input.normalWS);
                half3 tangent = normalize(input.tangentWS.xyz);
                half3 bitangent = input.tangentWS.w * cross(normal, tangent);
                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(tangentNormal, half3x3(tangent, bitangent, normal)));
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1,1,1,1);
                lighting.vertexLighting = VertexLighting(input.positionWS, lighting.normalWS);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(stone, earth, amount) * lerp(0.85h, 0.63h, wet);
                surface.metallic = lerp(stoneSurface.r, mudSurface.r, amount);
                surface.smoothness = lerp(lerp(stoneSurface.a, mudSurface.a, amount) * 0.7h, 0.44h, wet);
                surface.occlusion = lerp(stoneSurface.g, mudSurface.g, amount);
                surface.normalTS = tangentNormal;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
