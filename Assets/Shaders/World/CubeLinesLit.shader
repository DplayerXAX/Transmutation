Shader "Capstone/World/CubeLinesLit"
{
    // Terrain-style lighting with continuous 3D contours for separate blocks.
    Properties
    {
        [MainColor] _Color("Lit Base Color", Color) = (0.16, 0.17, 0.19, 1)
        _ShadowColor("Shadow Base Color", Color) = (0.02, 0.02, 0.03, 1)
        _LineColor("Line Color", Color) = (1, 1, 1, 1)
        _LineColor2("Line Sheen Color", Color) = (1, 1, 1, 1)
        _ShadowLineDim("Line Brightness In Shadow", Range(0, 1)) = 0.4

        [Header(Lighting)]
        _MainLightAmount("Sun Amount", Range(0, 2)) = 1
        _FakeLightDir("Fill Light Direction", Vector) = (0.3, 1, 0.2, 0)
        _FakeLightAmount("Fill Light Amount", Range(0, 2)) = 0.25
        _ShadeLevels("Shade Levels", Range(1, 6)) = 3

        [Header(Hatching)]
        _HatchColor("Hatch Color", Color) = (0.42, 0.42, 0.44, 1)
        _HatchStrength("Hatch Strength", Range(0, 1)) = 0.8
        _HatchScale("Hatch Lines Per Metre", Float) = 3
        _HatchWidth("Hatch Width (pixels)", Range(0.3, 4)) = 1

        [Header(Optical)]
        _SheenAmount("Line Sheen Amount", Range(0, 1)) = 0
        _HazeColor("Haze Color (alpha = strength)", Color) = (0, 0, 0, 0)
        _HazeStart("Haze Start", Float) = 10
        _HazeEnd("Haze End", Float) = 80

        [Header(Block Contours)]
        _LineDensity("Contour Lines Per Metre", Range(0.1, 8)) = 1.1
        _LineWidth("Contour Width (pixels)", Range(0.3, 4)) = 0.8
        _WarpScale("Contour Warp Frequency", Range(0.02, 3)) = 0.38
        _WarpAmount("Contour Warp (metres)", Range(0, 4)) = 0.65
        _ContourDirection("Contour Direction", Vector) = (0.71, 0.57, 0.41, 0)
        _ContourSpeed("Contour Travel (metres per second)", Range(-1, 1)) = 0
        [Header(Colourful Black)]
        _IridescentAmount("Ground Tint", Range(0, 0.3)) = 0
        _IridescentLines("Line Tint", Range(0, 1)) = 0
        _IridescentScale("Patch Frequency", Float) = 0.015
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _ShadowColor;
            half4 _LineColor;
            half4 _LineColor2;
            half _IridescentAmount;
            half _IridescentLines;
            float _IridescentScale;
            half _ShadowLineDim;
            half _MainLightAmount;
            float4 _FakeLightDir;
            half _FakeLightAmount;
            half _ShadeLevels;
            half4 _HatchColor;
            half _HatchStrength;
            float _HatchScale;
            half _HatchWidth;
            half _SheenAmount;
            half4 _HazeColor;
            float _HazeStart;
            float _HazeEnd;
            float _LineDensity;
            half _LineWidth;
            float _WarpScale;
            float _WarpAmount;
            float4 _ContourDirection;
            float _ContourSpeed;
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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/World/LineWorldLighting.hlsl"
            #include "Assets/Shaders/World/CaveReveal.hlsl"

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
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half BlockContours(float3 positionWS)
            {
                // A single 3D field keeps phase continuous around hard edges and
                // across touching blocks, without stretching on non-uniform scales.
                float3 p = positionWS * _WarpScale;
                float warp = sin(p.x * 1.7 + sin(p.z * 1.3))
                           + 0.5 * sin(p.y * 2.1 - p.z * 0.9 + sin(p.x));
                float3 direction = _ContourDirection.xyz;
                direction = dot(direction, direction) > 1e-5
                    ? normalize(direction) : normalize(float3(0.71, 0.57, 0.41));
                float coordinate = (dot(positionWS, direction) + warp * _WarpAmount
                                  - _Time.y * _ContourSpeed) * _LineDensity;
                return LineWorldStripe(coordinate, _LineWidth);
            }
            // Oil-slick hues drifting slowly over the world and shifting with the view angle ("colourful black").
            half3 Iridescence(float3 p, half3 n, half3 v)
            {
                float k = _IridescentScale;
                float s = sin(p.x * k + sin(p.z * k * 1.7) * 2.0) + sin(p.z * k * 1.31 + p.y * k * 3.0 + sin(p.x * k * 0.8));
                float phase = s * 0.45 + (1.0 - saturate(dot(n, v))) * 0.6;
                return (half3)(0.5 + 0.5 * cos(6.2832 * (phase + float3(0.0, 0.33, 0.67))));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half ao;
                half light = LineWorldLight(input.positionWS, normalWS, screenUV,
                    _MainLightAmount, _FakeLightDir.xyz, _FakeLightAmount, _ShadeLevels, ao);

                half3 baseColor = lerp(_ShadowColor.rgb, _Color.rgb, light) * lerp(0.6h, 1.0h, ao);
                half detail = LineWorldDetail(input.positionWS);
                half hatch = LineWorldHatch(input.positionWS, light, _HatchScale, _HatchWidth) * _HatchStrength * detail;
                half3 color = lerp(baseColor, _HatchColor.rgb, hatch);
                half3 irid = Iridescence(input.positionWS, normalWS, viewDirWS);
                color += irid * _IridescentAmount * (0.35h + 0.65h * light);

                half3 lineColor = LineWorldSheen(_LineColor.rgb, _LineColor2.rgb, normalWS, viewDirWS, input.positionWS, _SheenAmount);
                lineColor *= lerp(_ShadowLineDim, 1.0h, light);
                lineColor = lerp(lineColor, lineColor * (0.45h + irid * 0.95h), _IridescentLines);
                color = lerp(color, lineColor, BlockContours(input.positionWS) * detail);

                color = LineWorldHaze(color, input.positionWS, _HazeColor, _HazeStart, _HazeEnd);
                // Cave reveal lights uncover the rock round a glowing creature from the fog (CaveReveal.hlsl).
                half reveal; half3 revealTint;
                CaveReveal(input.positionWS, normalWS, reveal, revealTint);
                half3 fogged = MixFog(color, input.fogFactor);
                // Inside a reveal light the surface keeps its own look, cut out of the fog like a stencil.
                color = lerp(fogged, color * revealTint, reveal);
                // A trace of screen noise so the long dim gradient has no visible steps.
                // (Scaled with the colour, so it vanishes with the light and leaves no edge of its own.)
                color *= 1.0 + (frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5) * 0.06 * saturate(reveal * 4.0);
                return half4(color, 1.0);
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
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOct = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remappedOct), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}

