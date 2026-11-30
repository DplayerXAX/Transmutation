Shader "Capstone/Strata/Void"
{
    // A block that is a hole: the faces show no surface, only a deep dark field behind them.
    // Several layers of pale motes sit far inside the block (parallax by view direction, so they slide as you move)
    // and drift slowly upward, slower the deeper they are. Faint level lines hang in the depth. Only the edges,
    // drawn as thin white lines, say where the block ends. An optional oil-slick tint exists but is off: post-processing turns even a trace into loud rainbow bands.
    // Made for unit cubes (Unity primitive), scaled per block.
    Properties
    {
        [MainColor] _Color("Surface Black", Color) = (0.015, 0.016, 0.022, 1)
        _DepthColor("Depth Tint", Color) = (0.05, 0.05, 0.09, 1)
        _MoteColor("Mote Color", Color) = (0.92, 0.94, 1, 1)
        _MoteDensity("Mote Density", Range(0, 1)) = 0.18
        _MoteSize("Mote Size", Range(0.02, 0.4)) = 0.12
        _MoteCell("Nearest Layer Cell (m)", Float) = 3
        _LayerDepth("Nearest Layer Depth (m)", Float) = 6
        _DriftSpeed("Drift Speed (m/s)", Float) = 0.6
        _LevelLineSpacing("Depth Line Spacing (m)", Float) = 9
        _LevelLineAmount("Depth Line Amount", Range(0, 1)) = 0.25
        _SurfaceLight("Surface Light", Range(0, 1)) = 0.12
        _Iridescence("Oil Tint (keep tiny: post-processing exaggerates it)", Range(0, 0.3)) = 0

        [Header(Edges)]
        [HDR] _EdgeColor("Edge Color", Color) = (1, 1, 1, 1)
        _EdgeWidth("Edge Line Width (pixels)", Range(0.5, 4)) = 1.25
        _EdgeGlow("Edge Glow Width (m)", Float) = 0.6
        _EdgeGlowAmount("Edge Glow Amount", Range(0, 1)) = 0.2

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
            half4 _DepthColor;
            half4 _MoteColor;
            half _MoteDensity;
            half _MoteSize;
            float _MoteCell;
            float _LayerDepth;
            float _DriftSpeed;
            float _LevelLineSpacing;
            half _LevelLineAmount;
            half _SurfaceLight;
            half _Iridescence;
            half4 _EdgeColor;
            half _EdgeWidth;
            float _EdgeGlow;
            half _EdgeGlowAmount;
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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

            // One layer of motes, depth metres behind the surface along the view ray.
            half MoteLayer(float3 positionWS, float3 rayIn, float depth, float cell, float drift)
            {
                float3 p = positionWS + rayIn * depth;
                p.y -= drift;
                float3 id = floor(p / cell);
                float3 local = frac(p / cell) - 0.5;
                float3 jitter = StrataHash33(id) - 0.5;
                float keep = step(1.0 - _MoteDensity, StrataHash31(id + 11.7));
                float d = length(local - jitter * 0.6);
                half twinkle = 0.6h + 0.4h * sin(_Time.y * (0.8 + jitter.x * 2.0) + jitter.y * 40.0);
                return (half)(keep * smoothstep(_MoteSize, _MoteSize * 0.25, d)) * twinkle;
            }

            half3 OilTint(float3 p, half3 n, half3 v)
            {
                float s = sin(p.x * 0.02 + sin(p.z * 0.034) * 2.0) + sin(p.z * 0.026 + p.y * 0.06);
                float phase = s * 0.45 + (1.0 - saturate(dot(n, v))) * 0.6 + _Time.y * 0.02;
                return (half3)(0.5 + 0.5 * cos(6.2831853 * (phase + float3(0.0, 0.33, 0.67))));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 rayIn = -(float3)view;

                // A sliver of real light on the face so the block still sits in the world.
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half lit = saturate(dot(n, sun.direction)) * sun.shadowAttenuation * _SurfaceLight;

                half3 color = _Color.rgb + _DepthColor.rgb * (1.0h - saturate(dot(n, view))) + lit;
                color += OilTint(input.positionWS, n, view) * _Iridescence;

                half detail = LineWorldDetail(input.positionWS);
                float t = _Time.y * _DriftSpeed;
                half motes = 0.0h;
                motes += MoteLayer(input.positionWS, rayIn, _LayerDepth, _MoteCell, t) * 1.0h;
                motes += MoteLayer(input.positionWS, rayIn, _LayerDepth * 3.0, _MoteCell * 2.6, t * 0.55) * 0.7h;
                motes += MoteLayer(input.positionWS, rayIn, _LayerDepth * 8.0, _MoteCell * 6.5, t * 0.3) * 0.45h;
                motes += MoteLayer(input.positionWS, rayIn, _LayerDepth * 20.0, _MoteCell * 15.0, t * 0.15) * 0.3h;
                color = lerp(color, _MoteColor.rgb, saturate(motes) * detail);

                // Level lines hanging deep inside, sliding against the surface as the view moves.
                float3 deep = input.positionWS + rayIn * (_LayerDepth * 4.0);
                half levels = StrataStripe(deep.y / max(_LevelLineSpacing, 0.1) + _Time.y * 0.03, 1.0h);
                color = lerp(color, _MoteColor.rgb * 0.5h, levels * _LevelLineAmount * detail);

                float edge = StrataEdgeDistance(input.positionOS, StrataObjectScale());
                half glow = exp(-edge / max(_EdgeGlow, 0.01)) * _EdgeGlowAmount;
                color = lerp(color, _EdgeColor.rgb, saturate(glow + StrataLine(edge, _EdgeWidth)));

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
