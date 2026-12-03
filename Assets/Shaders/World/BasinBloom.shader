Shader "Capstone/World/BasinBloom"
{
    // Scene_World mushroom basin: ink-dark fungal bodies drawn with the world's own pale ring and ray lines, lit from
    // inside (warm gills, a glow that gathers round the stem), and mycelium that carries slow pulses of light.
    // _Mode 0 = cap (pattern from object space: unit cap, radius 1 in xz), 1 = fibres (uv1.x around, uv1.y metres
    // along), 2 = plain body.
    Properties
    {
        _Top("Top", Color) = (0.95, 0.9, 0.84, 1)
        _Shade("Shade", Color) = (0.62, 0.52, 0.58, 1)
        _Under("Underside Glow", Color) = (1, 0.62, 0.78, 1)
        _Rim("Rim Glow", Color) = (0.85, 0.95, 1, 1)
        _GillCount("Gills Around", Float) = 36
        _SpotAmount("Spots", Range(0, 1)) = 0.35
        _Glow("Glow", Range(0, 2)) = 0.6
        [Enum(Cap,0,Fibre,1,Plain,2)] _Mode("Pattern", Float) = 0
        _Line("Line Colour", Color) = (0.85, 0.82, 0.92, 1)
        _LineAmount("Line Amount", Range(0, 1)) = 0.8
        _Rings("Rings", Float) = 7
        _Rays("Rays", Float) = 14
        _PatternRadius("Pattern Radius (object units)", Float) = 1
        _Pulse("Pulse Amount", Range(0, 2)) = 0
        [Header(Motion)]
        _Sway("Sway (metres at tip)", Float) = 0
        _SwaySpeed("Sway Speed", Float) = 0.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Top;
            half4 _Shade;
            half4 _Under;
            half4 _Rim;
            float _GillCount;
            half _SpotAmount;
            half _Glow;
            float _Mode;
            half4 _Line;
            half _LineAmount;
            float _Rings, _Rays, _PatternRadius;
            half _Pulse;
            float _Sway;
            float _SwaySpeed;
            float _Cull;
        CBUFFER_END

        // Gentle sway that grows towards the tip (uv.x).
        float3 RealmAnimate(float3 positionWS, float2 uv)
        {
            float t = uv.x;
            float phase = uv.y * 6.2831853 + dot(positionWS.xz, float2(0.13, 0.07));
            positionWS.xz += float2(sin(_Time.y * _SwaySpeed + phase), cos(_Time.y * _SwaySpeed * 0.8 + phase * 1.3)) * _Sway * t * t;
            return positionWS;
        }

        float RealmHash(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        // Smooth value noise 0..1 in 2D.
        float MarbleNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = RealmHash(float3(i, 0.0)), b = RealmHash(float3(i + float2(1, 0), 0.0));
            float c = RealmHash(float3(i + float2(0, 1), 0.0)), d = RealmHash(float3(i + float2(1, 1), 0.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/World/LineWorldLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 uv1 : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                float3 positionOS : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = RealmAnimate(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                output.positionWS = positionWS;
                output.positionOS = input.positionOS.xyz;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.uv1 = input.uv1;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Even-width line where v crosses zero; fades out where the lines get closer than the pixels.
            half InkLine(float v, float width)
            {
                float w = max(fwidth(v), 1e-5);
                return (half)((1.0 - smoothstep(width * w, (width + 1.0) * w, abs(v))) * saturate(1.5 - w * 1.4));
            }

            half3 Shade(Varyings input, half3 normalWS, half3 viewDirWS, float2 screenUV)
            {
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half wrap = saturate(dot(normalWS, mainLight.direction) * 0.5h + 0.5h) * lerp(0.6h, 1.0h, mainLight.shadowAttenuation);
                half3 color = lerp(_Shade.rgb, _Top.rgb, smoothstep(0.15h, 0.95h, wrap));
                half detail = LineWorldDetail(input.positionWS);
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), 3.0h);

                if (_Mode < 0.5)
                {
                    float2 p = input.positionOS.xz / max(_PatternRadius, 0.001);
                    float r = length(p), a = atan2(p.y, p.x);
                    half under = smoothstep(0.12h, -0.5h, normalWS.y);
                    // Growth rings, pushed about like tree rings, crossed by rays that only start part of the way out.
                    float bend = 0.75 * sin(a * 2.0 + r * 3.0) + 0.4 * sin(a * 5.0 - r * 6.0) + 0.15 * sin(a * 11.0 + r * 9.0);
                    half rings = InkLine(sin((r * _Rings + bend * r) * 3.14159), 0.35);
                    half rays = InkLine(sin(a * _Rays + 1.1 * sin(r * 6.0 + a * 3.0)), 0.2) * smoothstep(0.55, 0.95, r) * step(0.0, sin(a * _Rays * 0.5 + 2.0 * sin(a * 2.0)));
                    color = lerp(color, _Line.rgb * (0.45h + 0.55h * wrap), saturate(max(rings, rays * 0.6h)) * _LineAmount * (1.0h - under));
                    // Underside: gills, with warmth gathering round the stem and a thin bright lip.
                    half gills = 0.5h + 0.5h * sin(a * _GillCount);
                    half gather = exp(-r * 1.7);
                    half3 inside = _Under.rgb * (0.16h + gather * 1.15h * (0.6h + _Glow)) * lerp(1.0h, 0.4h + 0.75h * gills, saturate(r * 3.0) * detail);
                    color = lerp(color, inside, under);
                    half lip = smoothstep(0.93, 1.0, r) * (1.0h - under);
                    color += _Under.rgb * lip * 0.16h * _Glow;
                }
                else if (_Mode < 1.5)
                {
                    float a = input.uv1.x * 6.2831853;
                    half fibre = InkLine(sin(a * _Rays + sin(input.uv1.y * 0.5) * 1.2), 0.6);
                    half bands = InkLine(sin(input.uv1.y * _Rings + 0.8 * sin(a * 2.0)), 0.6);
                    color = lerp(color, _Line.rgb * (0.4h + 0.6h * wrap), max(fibre, bands * 0.6h) * _LineAmount);
                    // Pulses travelling along the mycelium.
                    float wave = frac(input.uv1.y * 0.045 - _Time.y * 0.09 + input.uv.y);
                    half pulse = smoothstep(0.8, 0.97, wave) * smoothstep(1.0, 0.97, wave);
                    color += _Under.rgb * pulse * _Pulse;
                }
                color += _Rim.rgb * fresnel * _Glow * 0.4h;
                if (_Mode > 1.5)
                {
                    // Plain glowing bodies: hot in the middle, deeper and cooler towards the edge (Spots = how hot).
                    half facing = saturate(dot(normalWS, viewDirWS));
                    color = lerp(color, color * _Under.rgb * 0.75h, (1.0h - facing) * _SpotAmount);
                    color = lerp(color, half3(1.0h, 0.9h, 0.62h), pow(facing, 2.5h) * _SpotAmount * 0.75h);
                    color += _Under.rgb * _Glow * 0.2h;
                }
                return color;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE isFront : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS) * IS_FRONT_VFACE(isFront, 1.0, -1.0);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 color = Shade(input, normalWS, viewDirWS, screenUV);
                color = MixFog(color, input.fogFactor);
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = RealmAnimate(TransformObjectToWorld(input.positionOS.xyz), input.uv);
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                return TransformWorldToHClip(RealmAnimate(TransformObjectToWorld(input.positionOS.xyz), input.uv));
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
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(RealmAnimate(TransformObjectToWorld(input.positionOS.xyz), input.uv));
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                return half4(PackFloat2To888(saturate(octNormalWS * 0.5 + 0.5)), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
