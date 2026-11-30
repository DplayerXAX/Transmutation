Shader "Capstone/Strata/Monolith"
{
    // Brutalist concrete that is not quite real. Pale board-formed mass: formwork panel joints and tie holes in the
    // block's own frame, dark rain streaks running down from the top of each block, stepped light with hatching in
    // the shade. Two impossible things: light runs through the panel joints in slow waves that cross the whole field
    // (seam glow), and soft bright bands climb through every block at once. Undersides glow faintly as if lit from
    // below by nothing.
    // Made for unit cubes (Unity primitive), scaled per block, upright (yaw only).
    Properties
    {
        [MainColor] _Color("Lit Concrete", Color) = (0.8, 0.79, 0.76, 1)
        _ShadowColor("Shadow Concrete", Color) = (0.36, 0.38, 0.43, 1)
        _UndersideColor("Underside", Color) = (0.2, 0.21, 0.25, 1)
        _UnderGlowColor("Underside Glow", Color) = (0.55, 0.57, 0.62, 1)
        _UnderGlow("Underside Glow Amount", Range(0, 1)) = 0.35

        [Header(Lighting)]
        _MainLightAmount("Sun Amount", Range(0, 2)) = 1
        _FakeLightDir("Fill Light Direction", Vector) = (0.3, 1, 0.2, 0)
        _FakeLightAmount("Fill Light Amount", Range(0, 2)) = 0.3
        _ShadeLevels("Shade Levels", Range(1, 6)) = 3
        _HatchColor("Hatch Color", Color) = (0.28, 0.29, 0.33, 1)
        _HatchStrength("Hatch Strength", Range(0, 1)) = 0.5
        _HatchScale("Hatch Lines Per Metre", Float) = 0.6

        [Header(Formwork)]
        _JointColor("Joint Color", Color) = (0.58, 0.58, 0.6, 1)
        _PanelSize("Panel Width, Height (m)", Vector) = (32, 16, 0, 0)
        _JointWidth("Joint Width (pixels)", Range(0.3, 3)) = 1
        _TieHoleRadius("Tie Hole Radius (m)", Float) = 0.6
        _TieHoleAmount("Tie Hole Darkness", Range(0, 1)) = 0.3

        [Header(Streaks)]
        _StreakAmount("Streak Darkness", Range(0, 1)) = 0.35
        _StreakLength("Streak Length Below Top (m)", Float) = 40
        _StreakScale("Streaks Per Metre", Float) = 0.4

        [Header(Impossible)]
        [HDR] _SeamGlowColor("Seam Glow", Color) = (1.5, 1.5, 1.55, 1)
        _SeamWavePeriod("Seam Wave Spacing (m)", Float) = 320
        _SeamWaveSpeed("Seam Wave Speed (m/s)", Float) = 9
        _SeamWaveWidth("Seam Wave Width (0..1)", Range(0.01, 0.5)) = 0.12
        [HDR] _BandColor("Rising Band", Color) = (1.05, 1.05, 1.08, 1)
        _BandPeriod("Band Period (m)", Float) = 140
        _BandSpeed("Band Speed (m/s)", Float) = 1.5
        _BandAmount("Band Amount", Range(0, 1)) = 0.14
        _EdgeColor("Edge Line", Color) = (0.95, 0.95, 0.96, 1)
        _EdgeWidth("Edge Line Width (pixels)", Range(0.5, 4)) = 1
        _EdgeAmount("Edge Line Amount", Range(0, 1)) = 0.45

        [Header(Haze)]
        _HazeColor("Haze Color (alpha = strength)", Color) = (0.06, 0.06, 0.075, 1)
        _HazeStart("Haze Start", Float) = 150
        _HazeEnd("Haze End", Float) = 950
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
            half4 _UnderGlowColor;
            half _UnderGlow;
            half _MainLightAmount;
            float4 _FakeLightDir;
            half _FakeLightAmount;
            half _ShadeLevels;
            half4 _HatchColor;
            half _HatchStrength;
            float _HatchScale;
            half4 _JointColor;
            float4 _PanelSize;
            half _JointWidth;
            float _TieHoleRadius;
            half _TieHoleAmount;
            half _StreakAmount;
            float _StreakLength;
            float _StreakScale;
            half4 _SeamGlowColor;
            float _SeamWavePeriod;
            float _SeamWaveSpeed;
            half _SeamWaveWidth;
            half4 _BandColor;
            float _BandPeriod;
            float _BandSpeed;
            half _BandAmount;
            half4 _EdgeColor;
            half _EdgeWidth;
            half _EdgeAmount;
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
                float3 normalOS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = v.positionCS;
                output.positionWS = v.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(v.positionCS.z);
                return output;
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = StrataHash31(float3(i, 0.0));
                float b = StrataHash31(float3(i + float2(1, 0), 0.0));
                float c = StrataHash31(float3(i + float2(0, 1), 0.0));
                float d = StrataHash31(float3(i + float2(1, 1), 0.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 scale = StrataObjectScale();
                float3 m = input.positionOS * scale;          // metres in the block's own frame
                float3 seedPos = StrataObjectOrigin();
                float seed = StrataHash31(floor(seedPos));
                half3 an = abs(input.normalOS);
                bool wall = an.y < 0.5h;

                // Face coordinates in metres: (horizontal, vertical) on walls, (x, z) on tops and undersides.
                float2 face = wall ? float2(an.x > an.z ? m.z : m.x, m.y) : m.xz;
                face += seed * 37.0; // panels do not line up between blocks

                half ao;
                half light = LineWorldLight(input.positionWS, n, screenUV,
                    _MainLightAmount, _FakeLightDir.xyz, _FakeLightAmount, _ShadeLevels, ao);
                half3 color = lerp(_ShadowColor.rgb, _Color.rgb, light) * lerp(0.7h, 1.0h, ao);
                half underside = saturate(-n.y * 1.5h - 0.4h);
                color = lerp(color, _UndersideColor.rgb, underside);

                half detail = LineWorldDetail(input.positionWS);

                // Rain streaks hanging from the top of each block, strongest just under the top edge.
                if (wall)
                {
                    float fromTop = (0.5 - input.positionOS.y) * scale.y;
                    float streak = ValueNoise(float2(face.x * _StreakScale, face.y * 0.012)) *
                                   ValueNoise(float2(face.x * _StreakScale * 2.7 + 13.0, face.y * 0.03));
                    float reach = exp(-fromTop / max(_StreakLength, 1.0)) * 0.75 + 0.25;
                    color *= 1.0h - (half)(saturate(streak * 1.6) * reach) * _StreakAmount;
                }

                half hatch = LineWorldHatch(input.positionWS, light, _HatchScale, 1.0h) * _HatchStrength * detail;
                color = lerp(color, _HatchColor.rgb, hatch);

                // Formwork: panel joints and tie holes.
                float2 panel = max(_PanelSize.xy, 0.5);
                half joints = max(StrataStripe(face.x / panel.x, _JointWidth), StrataStripe(face.y / panel.y, _JointWidth)) * detail;
                float2 holeCell = frac(face / (panel * 0.5)) - 0.5;
                float holeDist = length(holeCell * panel * 0.5);
                half holes = StrataLine(max(holeDist - _TieHoleRadius, 0.0), 1.0h) * _TieHoleAmount * detail;
                color = lerp(color, _JointColor.rgb, max(joints * 0.8h, holes));

                // Seam glow: light running through the joints in waves that cross the whole field.
                float wave = frac((dot(input.positionWS.xz, float2(0.8, 0.6)) + input.positionWS.y * 0.3 - _Time.y * _SeamWaveSpeed) / max(_SeamWavePeriod, 1.0));
                half waveMask = 1.0h - (half)smoothstep(0.0, _SeamWaveWidth, abs(wave - 0.5) * 2.0);
                color = lerp(color, _SeamGlowColor.rgb, joints * waveMask);

                // Undersides lit faintly from below by nothing.
                color = lerp(color, _UnderGlowColor.rgb, underside * _UnderGlow * (0.6h + 0.4h * sin(_Time.y * 0.4 + seed * 6.2831853)));

                // Bands of light climbing through every block at once.
                float bandPhase = frac((input.positionWS.y - _Time.y * _BandSpeed) / max(_BandPeriod, 1.0));
                half band = pow(saturate(1.0 - abs(bandPhase - 0.5) * 2.0), 12.0) * _BandAmount;
                color = lerp(color, _BandColor.rgb, band);

                float edge = StrataEdgeDistance(input.positionOS, scale);
                color = lerp(color, _EdgeColor.rgb, StrataLine(edge, _EdgeWidth) * _EdgeAmount * detail);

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
