Shader "Capstone/World/StylizedRim"
{
    // Shared stylised look for decorations (art-style preview, 2026-11-30).
    // Two flat saturated tones with a hard light/dark cut, a facet rim, one clean highlight dot, and a bright
    // silhouette line of even pixel width (inverted hull pushed out in screen space).
    // Colours come from World/StylizedPalette (one theme per material).
    // Mesh data used: uv0.y = random value per piece (WorldDecor meshes), only for the iridescent phase.
    Properties
    {
        _LitColor("Lit Tone", Color) = (0.82, 0.86, 0.9, 1)
        _ShadowColor("Shadow Tone", Color) = (0.1, 0.12, 0.16, 1)
        _Cut("Light Cut (N.L)", Range(-1, 1)) = 0.05

        [Header(Rim)]
        _RimColor("Rim Colour", Color) = (0.6, 0.95, 1, 1)
        _RimWidth("Rim Width", Range(0, 0.8)) = 0.22
        _RimShadow("Rim Strength On The Dark Side", Range(0, 1)) = 0.6
        _Iridescence("Iridescent Rim", Range(0, 1)) = 0
        _BodyIridescence("Iridescent Body", Range(0, 1)) = 0

        [Header(Highlight)]
        _HighlightColor("Highlight Colour", Color) = (1, 1, 1, 1)
        _SpecSize("Highlight Dot Size", Range(0, 0.1)) = 0.012

        [Header(Outline)]
        _OutlineColor("Outline Colour", Color) = (0.02, 0.02, 0.03, 1)
        _OutlineWidth("Silhouette Line Width (pixels)", Range(0, 8)) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _LitColor;
            half4 _ShadowColor;
            half _Cut;
            half4 _RimColor;
            half _RimWidth;
            half _RimShadow;
            half _Iridescence;
            half _BodyIridescence;
            half4 _HighlightColor;
            half _SpecSize;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END

        // Thin-film style colour ramp for iridescence.
        half3 Rainbow(half t)
        {
            return 0.5h + 0.5h * cos(6.2832h * (t + half3(0.0h, 0.33h, 0.67h)));
        }

        // Hard step with a one-pixel soft edge, so the cut stays crisp without stair steps.
        half CleanStep(half edge, half value)
        {
            half aa = max(fwidth(value), 1e-4h);
            return saturate((value - edge) / aa + 0.5h);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                // Two tones: lit or shadow, nothing in between.
                half ndl = dot(n, sun.direction);
                half lit = CleanStep(_Cut, ndl) * step(0.5h, sun.shadowAttenuation);
                half fresnel = 1.0h - saturate(dot(n, v));
                half3 litTone = _LitColor.rgb, shadowTone = _ShadowColor.rgb;
                if (_BodyIridescence > 0.001h)
                {
                    // Each facet takes a hue from its angle to the eye, stepped so faces stay flat.
                    half hue = floor((fresnel * 2.0h + input.uv.y + dot(n, half3(0.3h, 0.5h, 0.2h))) * 5.0h) / 5.0h;
                    half3 film = Rainbow(hue);
                    litTone = lerp(litTone, saturate(film * 0.6h + 0.45h), _BodyIridescence);
                    shadowTone = lerp(shadowTone, film * 0.35h + shadowTone * 0.5h, _BodyIridescence);
                }
                half3 color = lerp(shadowTone, litTone, lit);

                // Facet rim: faces turned away from the eye take the rim colour.
                half rim = CleanStep(1.0h - _RimWidth, fresnel) * lerp(_RimShadow, 1.0h, lit);
                half3 rimColor = _RimColor.rgb;
                if (_Iridescence > 0.001h)
                {
                    half phase = fresnel * 1.6h + input.uv.y + dot(input.positionWS, 0.05h);
                    rimColor = lerp(rimColor, lerp(rimColor, Rainbow(phase), 0.85h), _Iridescence);
                }
                color = lerp(color, rimColor, rim);

                // One clean highlight dot, from a light just above-right of the camera so it always shows.
                half3 keyDir = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(0.45, 0.6, 0.66)));
                half3 h = normalize(keyDir + v);
                half spec = CleanStep(1.0h - _SpecSize, dot(n, h));
                color = lerp(color, _HighlightColor.rgb, spec);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half fogFactor : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                // Push out along the normal, blended with the direction from the piece's axis so split
                // normals at hard edges do not open gaps, then by a fixed number of pixels on screen.
                float3 radial = input.positionOS.xyz * float3(1, 0, 1);
                float3 dirOS = normalize(input.normalOS + (dot(radial, radial) > 1e-6 ? normalize(radial) : 0));
                float3 dirWS = TransformObjectToWorldDir(dirOS);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                float2 dirCS = mul((float3x3)UNITY_MATRIX_VP, dirWS).xy;
                if (dot(dirCS, dirCS) > 1e-8) dirCS = normalize(dirCS);
                o.positionCS.xy += dirCS * _OutlineWidth * 2.0 / _ScreenParams.xy * o.positionCS.w;
                // Width 0 = no line.
                if (_OutlineWidth <= 0.001) o.positionCS = float4(0, 0, -1, 1);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1);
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings o;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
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
}
