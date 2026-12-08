Shader "Capstone/Creatures/Membrane"
{
    // Opaque, wet skin around a creature skeleton. It hides the bones except where it tears:
    // slowly drifting holes cut through the skin, edged with a bright lip, and the raw inside
    // of the skin (back faces) shows as dark flesh around whatever bone lies beneath.
    // Uses mesh UVs from TentacleCreature: uv0 = stable surface position, uv1.x = limb id.
    // _GPU_SKIN (set on TentacleCreature's own copy of the material): the skin is shaped here instead of on the CPU.
    // uv2 says where a vertex sits (body direction, or tentacle/ring/angle, or a tentacle tip) and the script only
    // sends the body pose and each tentacle's ring centres and frames (per renderer, see TentacleCreature.UpdateMembrane).
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Face Culling", Float) = 0
        [MainColor] _BaseColor("Skin Color", Color) = (0.05, 0.05, 0.06, 1)
        _LineColor("Line Color", Color) = (1, 1, 1, 1)
        _InnerColor("Inner Flesh Color", Color) = (0.32, 0.02, 0.05, 1)
        _ShadeLevels("Shade Levels", Range(1, 6)) = 3
        _ShadeStrength("Shade Strength", Range(0, 1)) = 0.3

        [Header(Tears)]
        _TearAmount("Tear Amount", Range(0, 0.6)) = 0.16
        _TearScale("Tear Scale", Float) = 1.6
        _TearDrift("Tear Drift Speed", Float) = 0.04
        _TearLip("Tear Lip Width", Range(0, 0.2)) = 0.05

        [Header(Silhouette)]
        _RimPower("Rim Power", Range(0.5, 8)) = 3
        _RimBrightness("Rim Brightness", Range(0, 1)) = 0.3

        [Header(Wet Highlight)]
        _HighlightSize("Highlight Size", Range(0, 0.2)) = 0.04

        [Header(Contour Rings)]
        _RingFrequency("Rings Per Metre", Float) = 5
        _RingSpeed("Ring Travel Speed", Float) = 0.5
        _LineWidth("Line Width (pixels)", Range(0.3, 4)) = 1
        _RingKeep("Ring Keep (broken rings)", Range(0, 1)) = 0.45
        _LineOpacity("Line Opacity", Range(0, 1)) = 0.75

        [Header(Driven By Script)]
        _Center("Creature Centre (WS)", Vector) = (0, 0, 0, 0)
        _Activity("Activity", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _LineColor;
            half4 _InnerColor;
            half _ShadeLevels;
            half _ShadeStrength;
            half _TearAmount;
            float _TearScale;
            float _TearDrift;
            half _TearLip;
            half _RimPower;
            half _RimBrightness;
            half _HighlightSize;
            float _RingFrequency;
            float _RingSpeed;
            half _LineWidth;
            half _RingKeep;
            half _LineOpacity;
            float4 _Center;
            half _Activity;
        CBUFFER_END

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float ValueNoise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            float3 u = f * f * (3.0 - 2.0 * f);
            float n000 = Hash31(i), n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0)), n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1)), n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1)), n111 = Hash31(i + float3(1, 1, 1));
            return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                        lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
        }

        // 0..1; values above (1 - _TearAmount) are holes.
        float TearField(float3 surface, float limb)
        {
            float3 p = surface * _TearScale + float3(limb * 17.3, limb * 5.1, _Time.y * _TearDrift);
            return ValueNoise(p) * 0.65 + ValueNoise(p * 2.3 + 11.7) * 0.35;
        }

        // Discards torn skin; returns how close this point is to a tear edge (0..1).
        float ApplyTears(float3 surface, float limb)
        {
            float threshold = 1.0 - _TearAmount;
            float tear = TearField(surface, limb);
            clip(threshold - tear);
            return saturate(1.0 - (threshold - tear) / max(_TearLip, 1e-4));
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float3 surface : TEXCOORD0;
            float2 limb : TEXCOORD1;
            float4 skin : TEXCOORD2;
        };

        // ---- GPU skin (TentacleCreature). Everything is in the renderer's object space. ----
        #define SKIN_MAX_RINGS 256
        float4 _SkinCentre;      // xyz body centre, w body skin radius
        float4 _SkinRotation;    // body rotation (quaternion)
        float4 _SkinStretch;     // xyz body stretch, w breath
        float4 _SkinParams;      // x time, y irregularity, z tip skin radius, w rings per tentacle
        float4 _SkinCounts;      // x tentacles, y body bumps
        float4 _SkinBumps[6];    // xyz direction (body space), w size
        float4 _SkinBumpSharpness[2];
        float4 _SkinRoots[12];   // xyz root direction for the body swell, w arm phase
        float4 _SkinRings[SKIN_MAX_RINGS];   // xyz ring centre, w unlumped radius
        float4 _SkinFrames[SKIN_MAX_RINGS];  // xyz ring normal (parallel-transported)

        float3 SkinRotate(float4 q, float3 v)
        {
            float3 t = 2.0 * cross(q.xyz, v);
            return v + q.w * t + cross(q.xyz, t);
        }

        // Same shape as the CPU path in TentacleCreature.UpdateMembrane.
        float3 SkinBodyPoint(float3 local)
        {
            float time = _SkinParams.x, irregularity = _SkinParams.y;
            float3 direction = SkinRotate(_SkinRotation, local);
            float lopsided = 0.0;
            int bumps = (int)_SkinCounts.y;
            for (int b = 0; b < 6; b++)
            {
                if (b >= bumps) break;
                float sharp = _SkinBumpSharpness[b >> 2][b & 3];
                lopsided += _SkinBumps[b].w * pow(max(0.0, dot(local, _SkinBumps[b].xyz)), sharp);
            }
            float lump = sin(direction.x * 4.1 + time * 0.9) * 0.5 +
                         sin(direction.y * 5.3 - time * 1.3 + direction.z * 3.0) * 0.3 +
                         sin(direction.z * 6.7 + time * 0.7) * 0.2;
            float swell = 0.0;
            int arms = (int)_SkinCounts.x;
            for (int k = 0; k < 12; k++)
            {
                if (k >= arms) break;
                float d = max(0.0, dot(direction, _SkinRoots[k].xyz));
                float d3 = d * d * d;
                swell = max(swell, d3 * d3);
            }
            float breath = _SkinStretch.w;
            float radius = _SkinCentre.w * (1.0 + irregularity * lump + 0.18 * swell + lopsided);
            float3 offset = SkinRotate(_SkinRotation, local * _SkinStretch.xyz) * radius;
            offset.y *= direction.y > 0.0 ? 2.0 - breath : 0.85;
            offset.x *= breath;
            offset.z *= breath;
            return _SkinCentre.xyz + offset;
        }

        float3 SkinRingTangent(int arm, int ring, int rings)
        {
            int prev = arm * rings + max(ring - 1, 0), next = arm * rings + min(ring + 1, rings - 1);
            float3 tangent = _SkinRings[next].xyz - _SkinRings[prev].xyz;
            return dot(tangent, tangent) > 1e-10 ? normalize(tangent) : float3(0, 1, 0);
        }

        float3 SkinTubePoint(int arm, int ring, float angle, int rings, out float3 radial)
        {
            float time = _SkinParams.x, irregularity = _SkinParams.y;
            int i = arm * rings + ring;
            float3 tangent = SkinRingTangent(arm, ring, rings);
            float phase = _SkinRoots[arm].w;
            float t = ring / max(rings - 1.0, 1.0);
            float3 normal = _SkinFrames[i].xyz;
            float3 binormal = cross(tangent, normal);
            float pulse = 1.0 + 0.25 * max(0.0, sin(t * 9.0 - time * 2.4 + phase));
            float lump = sin(t * 9.0 + phase + time * 1.4) * 0.5 +
                         sin(angle * 3.0 + t * 13.0 - time + phase * 2.0) * 0.3 +
                         sin(angle * 2.0 - t * 5.0 + phase * 0.7) * 0.2;
            float radius = _SkinRings[i].w * pulse * (1.0 + irregularity * lump);
            radial = normal * cos(angle) + binormal * sin(angle);
            return _SkinRings[i].xyz + radial * radius;
        }

        // Positions as on the CPU; normals from neighbouring surface points, so the lumps shade as they did with
        // Mesh.RecalculateNormals.
        void SkinVertex(float4 skin, inout float3 positionOS, inout float3 normalOS)
        {
            int rings = (int)_SkinParams.w;
            if (skin.w < 0.5)
            {
                float3 local = skin.xyz;
                float3 side = normalize(cross(local, abs(local.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 up = cross(local, side);
                positionOS = SkinBodyPoint(local);
                float3 a = SkinBodyPoint(normalize(local + side * 0.12)) - SkinBodyPoint(normalize(local - side * 0.12));
                float3 b = SkinBodyPoint(normalize(local + up * 0.12)) - SkinBodyPoint(normalize(local - up * 0.12));
                float3 n = cross(a, b);
                float3 outward = positionOS - _SkinCentre.xyz;
                n = dot(n, n) > 1e-12 ? normalize(n) : normalize(outward + 1e-5);
                normalOS = dot(n, outward) < 0.0 ? -n : n;
                return;
            }
            int arm = (int)(skin.x + 0.5);
            int ring = (int)(skin.y + 0.5);
            if (skin.w > 1.5)
            {
                // Closed tip just beyond the last ring.
                float3 tangent = SkinRingTangent(arm, ring, rings);
                positionOS = _SkinRings[arm * rings + ring].xyz + tangent * _SkinParams.z;
                normalOS = tangent;
                return;
            }
            float3 radial, unused;
            positionOS = SkinTubePoint(arm, ring, skin.z, rings, radial);
            float3 around = SkinTubePoint(arm, ring, skin.z + 0.3, rings, unused) - SkinTubePoint(arm, ring, skin.z - 0.3, rings, unused);
            float3 along = SkinTubePoint(arm, min(ring + 1, rings - 1), skin.z, rings, unused) - SkinTubePoint(arm, max(ring - 1, 0), skin.z, rings, unused);
            float3 n = cross(along, around);
            n = dot(n, n) > 1e-12 ? normalize(n) : radial;
            normalOS = dot(n, radial) < 0.0 ? -n : n;
        }

        // Object-space position and normal of a vertex, shaped on the GPU when _GPU_SKIN is on.
        void MembraneVertex(Attributes input, out float3 positionOS, out float3 normalOS)
        {
            positionOS = input.positionOS.xyz;
            normalOS = input.normalOS;
        #if defined(_GPU_SKIN)
            SkinVertex(input.skin, positionOS, normalOS);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // Both sides: through a tear you see the raw inside of the skin.
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_local_vertex _ _GPU_SKIN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 surface : TEXCOORD2;
                float limb : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionOS, normalOS;
                MembraneVertex(input, positionOS, normalOS);
                VertexPositionInputs vertexInput = GetVertexPositionInputs(positionOS);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                output.surface = input.surface;
                output.limb = input.limb.x;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float lip = ApplyTears(input.surface, input.limb);

                float3 normalWS = normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                half ndotl = saturate(dot(normalWS, mainLight.direction)) * mainLight.shadowAttenuation;
                half levels = max(_ShadeLevels, 1.0);
                half stepped = floor(ndotl * levels + 0.5) / levels;
                half shade = lerp(1.0 - _ShadeStrength, 1.0 + _ShadeStrength, stepped);

                if (!isFrontFace)
                {
                    // Inside of the skin: flat dark flesh, darker away from the opening.
                    half3 inner = _InnerColor.rgb * lerp(0.45, 1.0, lip) * shade;
                    return half4(MixFog(inner, input.fogFactor), 1.0);
                }

                half3 color = _BaseColor.rgb * shade;

                half rim = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                color = lerp(color, _LineColor.rgb, rim * _RimBrightness);

                // Travelling contour rings from the body centre; faster when the creature is busy.
                float distanceToCentre = distance(input.positionWS, _Center.xyz);
                float speed = _RingSpeed * (1.0 + 2.5 * _Activity);
                float ringCoord = distanceToCentre * _RingFrequency - _Time.y * speed;
                float ringWave = abs(frac(ringCoord) - 0.5) * 2.0;
                float width = max(fwidth(ringCoord) * 2.0 * _LineWidth, 1e-4);
                float ring = 1.0 - smoothstep(0.0, width, 1.0 - ringWave);
                ring *= step(1.0 - _RingKeep, Hash11(floor(ringCoord + 0.5) + 3.0)) * _LineOpacity;
                color = lerp(color, _LineColor.rgb, ring);

                // Bright, hard lip around each tear.
                color = lerp(color, _LineColor.rgb, step(0.5, lip));

                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                half highlight = step(1.0 - _HighlightSize, saturate(dot(normalWS, halfDir))) * mainLight.shadowAttenuation;
                color = lerp(color, _LineColor.rgb, highlight);

                return half4(MixFog(color, input.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_local_vertex _ _GPU_SKIN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 surface : TEXCOORD0;
                float limb : TEXCOORD1;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 positionOS, normalOS;
                MembraneVertex(input, positionOS, normalOS);
                float3 positionWS = TransformObjectToWorld(positionOS);
                float3 normalWS = TransformObjectToWorldNormal(normalOS);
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
                output.positionCS = positionCS;
                output.surface = input.surface;
                output.limb = input.limb.x;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                ApplyTears(input.surface, input.limb);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma multi_compile_local_vertex _ _GPU_SKIN
            #pragma fragment DepthFrag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 surface : TEXCOORD0;
                float limb : TEXCOORD1;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                float3 positionOS, normalOS;
                MembraneVertex(input, positionOS, normalOS);
                output.positionCS = TransformObjectToHClip(positionOS);
                output.surface = input.surface;
                output.limb = input.limb.x;
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                ApplyTears(input.surface, input.limb);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma multi_compile_local_vertex _ _GPU_SKIN
            #pragma fragment NormalsFrag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 surface : TEXCOORD1;
                float limb : TEXCOORD2;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings output;
                float3 positionOS, normalOS;
                MembraneVertex(input, positionOS, normalOS);
                output.positionCS = TransformObjectToHClip(positionOS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                output.surface = input.surface;
                output.limb = input.limb.x;
                return output;
            }

            half4 NormalsFrag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                ApplyTears(input.surface, input.limb);
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
                return half4(normalWS, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
