Shader "Capstone/World/Rest Stone"
{
    // The resting creature's stone. Keeps its flat, unlit base colour but carves it with marks drawn in
    // a darker shade of that same colour, so the seat reads against paper of nearly the same tone
    // (the reflection space floor):
    //   - ink edges that stay at least a pixel or two wide at any distance (the silhouette carries far);
    //   - slow drifting contour lines and fine grain (a slightly shifting pattern).
    // The gold glyph droplets on and around the seat are real ones (a DropletChoir in the prefab), not drawn here.
    // Patterns are measured in metres of the part's own box (object space times its scale), so the
    // Model's base and slab, two scaled unit cubes, look alike. Works in Edit mode (uses _Time).
    Properties
    {
        _BaseColor("Base Color", Color) = (0.88, 0.87, 0.84, 1)
        _InkShade("Ink Shade (fraction of base)", Range(0, 1)) = 0.32
        _EdgeWidth("Edge Width (m)", Range(0, 0.1)) = 0.018
        _EdgeMinPixels("Edge Minimum Width (pixels)", Range(0, 4)) = 1.6
        _EdgeShadow("Edge Darkening", Range(0, 1)) = 0.22
        _ContourAmount("Contour Lines", Range(0, 1)) = 0.35
        _ContourScale("Contour Scale", Float) = 2.6
        _ContourSpeed("Contour Drift", Float) = 0.12
        _GrainAmount("Grain", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/Shaders/Meditation/MeditationNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _InkShade;
            float _EdgeWidth;
            half _EdgeMinPixels;
            half _EdgeShadow;
            half _ContourAmount;
            float _ContourScale;
            float _ContourSpeed;
            half _GrainAmount;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.fog = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            float3 ObjectScale()
            {
                return float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21),
                    length(UNITY_MATRIX_M._m02_m12_m22));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 scale = ObjectScale();
                float3 p = input.positionOS;
                float3 m = p * scale;                       // metres in the part's own frame
                float3 n = abs(input.normalOS);
                float t = _Time.y;

                // Distance to the face's edges, in metres. The axis the face looks along is ignored.
                float3 toFace = (0.5 - abs(p)) * scale;
                float3 faceMask = step(max(n.x, max(n.y, n.z)) - 0.001, n);
                toFace += faceMask * 1000.0;
                float edgeDistance = min(toFace.x, min(toFace.y, toFace.z));
                float pixel = max(fwidth(edgeDistance), 1e-5);
                float width = max(_EdgeWidth, pixel * _EdgeMinPixels);
                float edgeLine = 1.0 - smoothstep(width - pixel, width + pixel, edgeDistance);
                float edgeShade = (1.0 - smoothstep(0.0, 0.14, edgeDistance)) * _EdgeShadow;

                // Slow contour lines, like grain in stone that is quietly moving.
                float contourField = MedFbm3(m * _ContourScale + float3(0.0, t * _ContourSpeed, 0.0)) * 7.0;
                float contour = MedLine(contourField, 1.1) * _ContourAmount;

                // Fine speckle; fades out before it aliases.
                float grainFade = saturate(1.0 - fwidth(m.x + m.y + m.z) * 60.0);
                float grain = step(0.8, MedNoise3(m * 55.0)) * _GrainAmount * grainFade;
                float mottle = (MedFbm3(m * 6.0) - 0.5) * 0.08;

                float3 baseColor = _BaseColor.rgb * (1.0 + mottle);
                float3 inkColor = _BaseColor.rgb * _InkShade;
                float ink = saturate(max(max(edgeLine, contour), grain));
                float3 color = baseColor * (1.0 - edgeShade);
                color = lerp(color, inkColor, ink);
                color = MixFog(color, input.fog);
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
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment NullFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half NullFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                return TransformObjectToHClip(input.positionOS.xyz);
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
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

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
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
