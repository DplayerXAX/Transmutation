Shader "Capstone/Strata/Pale"
{
    // Semi-white mass that never quite looks solid: a chalk body that does not darken past a pale blue-grey,
    // grazing angles flare towards white, edges burn as thin glowing lines, ribs are etched every few metres,
    // and soft bright bands crawl slowly up the whole structure in world space (so they pass from block to block).
    // Made for unit cubes (Unity primitive), scaled per block.
    Properties
    {
        [MainColor] _Color("Lit Color", Color) = (0.93, 0.93, 0.91, 1)
        _ShadowColor("Shadow Color", Color) = (0.6, 0.64, 0.7, 1)
        _UndersideColor("Underside Color", Color) = (0.32, 0.34, 0.4, 1)
        _FresnelColor("Grazing Color", Color) = (1, 1, 1, 1)
        _FresnelPower("Grazing Power", Range(0.5, 8)) = 3
        _FresnelAmount("Grazing Amount", Range(0, 1)) = 0.6

        [Header(Lighting)]
        _MainLightAmount("Sun Amount", Range(0, 2)) = 1
        _FakeLightDir("Fill Light Direction", Vector) = (0.3, 1, 0.2, 0)
        _FakeLightAmount("Fill Light Amount", Range(0, 2)) = 0.35
        _ShadeLevels("Shade Levels", Range(1, 6)) = 3

        [Header(Edges)]
        [HDR] _EdgeColor("Edge Color", Color) = (1.4, 1.4, 1.45, 1)
        _EdgeWidth("Edge Line Width (pixels)", Range(0.5, 4)) = 1.5
        _EdgeGlow("Edge Glow Width (m)", Float) = 1.2
        _EdgeGlowAmount("Edge Glow Amount", Range(0, 1)) = 0.35

        [Header(Ribs)]
        _RibColor("Rib Color", Color) = (0.55, 0.57, 0.62, 1)
        _RibSpacing("Rib Spacing (m)", Float) = 4
        _RibWidth("Rib Width (pixels)", Range(0.3, 3)) = 1

        [Header(Rising Bands)]
        [HDR] _BandColor("Band Color", Color) = (1.15, 1.15, 1.2, 1)
        _BandPeriod("Band Period (m)", Float) = 60
        _BandSpeed("Band Speed (m/s)", Float) = 2.5
        _BandSharpness("Band Sharpness", Range(1, 32)) = 10
        _BandAmount("Band Amount", Range(0, 1)) = 0.45

        [Header(Haze)]
        _HazeColor("Haze Color (alpha = strength)", Color) = (0.06, 0.06, 0.075, 0.75)
        _HazeStart("Haze Start", Float) = 260
        _HazeEnd("Haze End", Float) = 1300
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _ShadowColor;
            half4 _UndersideColor;
            half4 _FresnelColor;
            half _FresnelPower;
            half _FresnelAmount;
            half _MainLightAmount;
            float4 _FakeLightDir;
            half _FakeLightAmount;
            half _ShadeLevels;
            half4 _EdgeColor;
            half _EdgeWidth;
            float _EdgeGlow;
            half _EdgeGlowAmount;
            half4 _RibColor;
            float _RibSpacing;
            half _RibWidth;
            half4 _BandColor;
            float _BandPeriod;
            float _BandSpeed;
            half _BandSharpness;
            half _BandAmount;
            half4 _HazeColor;
            float _HazeStart;
            float _HazeEnd;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/World/LineWorldLighting.hlsl"
            #include "Assets/Shaders/Strata/StrataCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = v.positionCS;
                output.positionWS = v.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(v.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float seed = StrataHash31(floor(StrataObjectOrigin()));

                half ao;
                half light = LineWorldLight(input.positionWS, n, screenUV,
                    _MainLightAmount, _FakeLightDir.xyz, _FakeLightAmount, _ShadeLevels, ao);
                half3 color = lerp(_ShadowColor.rgb, _Color.rgb, light) * lerp(0.75h, 1.0h, ao);
                color = lerp(color, _UndersideColor.rgb, saturate(-n.y * 1.4h - 0.3h));

                half detail = LineWorldDetail(input.positionWS);
                half ribs = StrataRibs(input.positionWS, n, _RibSpacing, _RibWidth) * detail;
                color = lerp(color, _RibColor.rgb, ribs * 0.7h);

                // Grazing flare: the mass dissolves into white at its silhouette.
                half grazing = pow(1.0h - saturate(dot(n, view)), _FresnelPower) * _FresnelAmount;
                color = lerp(color, _FresnelColor.rgb, grazing);

                // Bands of light crawling up through every block at once.
                float bandPhase = frac((input.positionWS.y - _Time.y * _BandSpeed) / max(_BandPeriod, 1.0));
                half band = pow(saturate(1.0 - abs(bandPhase - 0.5) * 2.0), _BandSharpness) * _BandAmount;
                color = lerp(color, _BandColor.rgb, band);

                // Burning edges, the glow breathing slowly and out of step between blocks.
                float edge = StrataEdgeDistance(input.positionOS, StrataObjectScale());
                half breathe = 0.65h + 0.35h * sin(_Time.y * 0.7 + seed * 6.2831853);
                half glow = exp(-edge / max(_EdgeGlow, 0.01)) * _EdgeGlowAmount * breathe;
                half edgeLine = StrataLine(edge, _EdgeWidth);
                color = lerp(color, _EdgeColor.rgb, saturate(glow + edgeLine));

                color = LineWorldHaze(color, input.positionWS, _HazeColor, _HazeStart, _HazeEnd);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex StrataShadowVert
            #pragma fragment StrataShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define STRATA_SHADOW_PASS
            #include "Assets/Shaders/Strata/StrataPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex StrataDepthVert
            #pragma fragment StrataDepthFrag
            #define STRATA_DEPTH_PASS
            #include "Assets/Shaders/Strata/StrataPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex StrataDepthNormalsVert
            #pragma fragment StrataDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #define STRATA_DEPTH_NORMALS_PASS
            #include "Assets/Shaders/Strata/StrataPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
