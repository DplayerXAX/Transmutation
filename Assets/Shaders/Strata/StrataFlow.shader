Shader "Capstone/Strata/Flow"
{
    // Conduit body: pale grey, with slow swells of light travelling along the block's long axis (object Y).
    // Each swell also bulges the block outward a little as it passes (peristalsis), so a straight square pipe
    // looks like it is swallowing. Painted ring lines every few metres, burning edges like the other Strata shaders.
    // Made for unit cubes (Unity primitive) stretched along local Y.
    Properties
    {
        [MainColor] _Color("Body Color", Color) = (0.72, 0.73, 0.76, 1)
        _ShadowColor("Shadow Color", Color) = (0.28, 0.3, 0.36, 1)
        [HDR] _PulseColor("Pulse Color", Color) = (1.6, 1.6, 1.7, 1)
        _PulsePeriod("Pulse Spacing (m)", Float) = 70
        _PulseSpeed("Pulse Speed (m/s, negative = down)", Float) = 6
        _PulseLength("Pulse Length (0..1 of spacing)", Range(0.02, 0.8)) = 0.18
        _Swell("Swell (fraction of width)", Range(0, 0.4)) = 0.12
        _Phase("Phase Offset (m)", Float) = 0

        [Header(Lighting)]
        _MainLightAmount("Sun Amount", Range(0, 2)) = 1
        _FakeLightDir("Fill Light Direction", Vector) = (0.3, 1, 0.2, 0)
        _FakeLightAmount("Fill Light Amount", Range(0, 2)) = 0.3
        _ShadeLevels("Shade Levels", Range(1, 6)) = 3

        [Header(Rings and Edges)]
        _RingColor("Ring Color", Color) = (0.2, 0.21, 0.25, 1)
        _RingSpacing("Ring Spacing (m)", Float) = 5
        _RingWidth("Ring Width (pixels)", Range(0.3, 4)) = 1.5
        [HDR] _EdgeColor("Edge Color", Color) = (1.3, 1.3, 1.35, 1)
        _EdgeWidth("Edge Line Width (pixels)", Range(0.5, 4)) = 1.25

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
            half4 _PulseColor;
            float _PulsePeriod;
            float _PulseSpeed;
            half _PulseLength;
            half _Swell;
            float _Phase;
            half _MainLightAmount;
            float4 _FakeLightDir;
            half _FakeLightAmount;
            half _ShadeLevels;
            half4 _RingColor;
            float _RingSpacing;
            half _RingWidth;
            half4 _EdgeColor;
            half _EdgeWidth;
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
                float alongMetres : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            // 0..1 pulse strength at a distance along the pipe.
            half Pulse(float along)
            {
                float phase = frac((along - _Time.y * _PulseSpeed + _Phase) / max(_PulsePeriod, 1.0));
                float d = abs(phase - 0.5) * 2.0; // 0 at the pulse centre, 1 halfway to the next
                return (half)(1.0 - smoothstep(0.0, _PulseLength, d));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 scale = StrataObjectScale();
                float along = (input.positionOS.y + 0.5) * scale.y;
                float3 positionOS = input.positionOS.xyz;
                positionOS.xz *= 1.0 + Pulse(along) * _Swell;

                VertexPositionInputs v = GetVertexPositionInputs(positionOS);
                output.positionCS = v.positionCS;
                output.positionWS = v.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.alongMetres = along;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(v.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half ao;
                half light = LineWorldLight(input.positionWS, n, screenUV,
                    _MainLightAmount, _FakeLightDir.xyz, _FakeLightAmount, _ShadeLevels, ao);
                half3 color = lerp(_ShadowColor.rgb, _Color.rgb, light) * lerp(0.7h, 1.0h, ao);

                half detail = LineWorldDetail(input.positionWS);
                half rings = StrataStripe(input.alongMetres / max(_RingSpacing, 0.1), _RingWidth) * detail;
                color = lerp(color, _RingColor.rgb, rings);

                half pulse = Pulse(input.alongMetres);
                color = lerp(color, _PulseColor.rgb, pulse);

                float edge = StrataEdgeDistance(input.positionOS, StrataObjectScale());
                color = lerp(color, _EdgeColor.rgb, StrataLine(edge, _EdgeWidth));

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
