// Surface of a lake (World/Water/WaterLake, the Lake shape of WaterBody). A flat disc at the water level; the bed is
// whatever the scene depth shows below it. Clean clear look (ClearWater.hlsl):
//   - most of the frame behind shows straight through (Clarity); the rest is the refracted picture, tinted towards
//     Tint Colour with the metres of water the view crosses (Tint Depth),
//   - golden caustic nets on the bed (world position rebuilt from the scene depth), weaker deeper down; in the dark
//     caves they come from the glow creatures' lights,
//   - small ripples, a broad soft highlight, a faint sky glint, soft foam along the shore, Tyndall shafts below,
// Style 1 = Toon (default: flat teal, two-tone bands, banded beams), 0 = Clear.
// Seen from below (camera under water) it is only a light tinted ceiling. _WaterSimple (Low preset): no ripples,
// caustics or sparkle. Not fogged.
Shader "Capstone/World/WaterSurface"
{
    Properties
    {
        _Style ("Style (0 Clear, 1 Toon)", Range(0, 1)) = 1
        _Shallow ("Toon Shallow Colour", Color) = (0.32, 0.98, 1.0, 1)
        _Deep ("Toon Deep Colour", Color) = (0.0, 0.34, 0.48, 1)
        [HDR] _Glow ("Toon Beam Colour", Color) = (0.25, 1.6, 2.0, 1)
        _DepthRange ("Toon Depth Range (m)", Float) = 4
        _Bands ("Toon Depth Bands", Range(1, 6)) = 2
        _ShaftStrength ("Shaft Strength", Range(0, 3)) = 0.6
        _ShaftDensity ("Shaft Density", Range(0, 2)) = 0.35
        _HighlightSoftness ("Highlight Softness (clear)", Range(0, 1)) = 0.6
        _FoamAmount ("Foam Amount", Range(0, 2)) = 0.8
        _Clarity ("Clarity", Range(0, 1)) = 0.8
        _TintColor ("Tint Colour", Color) = (0.62, 0.95, 0.86, 1)
        _TintDepth ("Tint Depth (m)", Float) = 8
        [HDR] _Gold ("Caustic Colour", Color) = (1.7, 1.3, 0.55, 1)
        _CausticStrength ("Caustic Strength", Range(0, 3)) = 1.2
        _CausticScale ("Caustic Cells Per Metre", Float) = 1.5
        _Sky ("Reflected Sky", Color) = (0.72, 0.88, 0.92, 1)
        _Reflect ("Reflection", Range(0, 1)) = 0.12
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ClearWater.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor, _Gold, _Sky, _Shallow, _Deep, _Glow;
                float _Style, _DepthRange, _Bands, _ShaftStrength, _ShaftDensity, _HighlightSoftness, _FoamAmount;
                float _Clarity, _TintDepth, _CausticStrength, _CausticScale, _Reflect, _Refraction;
            CBUFFER_END
            float _WaterSimple;

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; float rim : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float t = _Time.y;
                // Gentle swell, none at the rim.
                p.y += (sin(p.x * 0.7 + t * 0.8) * sin(p.z * 0.6 - t * 0.7)) * 0.03 * (1 - i.uv.x);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.screen = ComputeScreenPos(o.positionCS);
                o.rim = i.uv.x;
                return o;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (_WaterMirrorPass > 0.5) discard;
                float3 ro = GetCameraPositionWS();
                float3 rd = normalize(i.positionWS - ro);
                float2 screen = i.screen.xy / i.screen.w;
                float t = _Time.y;
                bool simple = _WaterSimple > 0.5;
                bool below = ro.y < i.positionWS.y;

                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float sceneT = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams) / max(dot(rd, forward), 0.05);
                float surfT = length(i.positionWS - ro);
                float thickness = max(sceneT - surfT, 0);
                float3 scenePos = ro + rd * sceneT;

                float3 n = float3(0, 1, 0);
                if (!simple) n = CwRipple(i.positionWS * 1.3, n, t, 0.03);
                if (below) n = -n;
                float3 nView = mul((float3x3)UNITY_MATRIX_V, n);
                half3 behind = SampleSceneColor(screen - nView.xy * _Refraction * saturate(thickness * 0.4));

                half style = saturate(_Style);
                bool toon = style > 0.5;
                half4 region = CwRegion(i.positionWS);
                half3 shallow = CwTint(_Shallow.rgb, region), deep = CwTint(_Deep.rgb, region), glow = CwTint(_Glow.rgb, region);
                // The shore: shallow water over wet ground, its width wandering a little, not a line of cyan.
                half wander = 0.7 + 0.6 * (sin(i.positionWS.x * 0.9) * sin(i.positionWS.z * 1.1) * 0.5 + 0.5);
                half shore = below ? 0 : 1 - smoothstep(0.0, 1.5 * wander, thickness);
                shallow = lerp(shallow, CwWet(region), shore * 0.8);
                half clearCover;
                half3 clearBody = CwClearBody(behind, below ? 4.0 : thickness, _TintColor.rgb, _TintDepth, _Clarity, clearCover);
                float band = floor(saturate(thickness / max(_DepthRange, 0.1)) * _Bands) / max(_Bands, 1);
                float3 toBead = normalize(GetMainLight().direction), toGlow;
                half3 caveGlow = _CaveDarkness > 0.001 ? CwCaveLights(i.positionWS, toGlow) : 0;
                half3 beadSurface = WgSurface(i.positionWS, n, toBead);
                half lit = WgLit(beadSurface, caveGlow, _CaveDarkness);
                // Seen from above the beads glow in the water under the surface; from below, in the water before it.
                half3 beads = WgGlow(ro, rd, below ? 0 : surfT, below ? surfT : min(sceneT, surfT + 40));
                half3 color = lerp(clearBody, WgBody(behind, shallow, deep, band, lit, beads), style);
                half cover = lerp(clearCover, lerp(0.84 + 0.12 * band, 0.4, shore), style);
                half3 light = 0;

                // Tyndall shafts through the water under the surface (sun direction; straight down in the caves).
                if (!simple && !toon && !below && _ShaftStrength > 0.001)
                {
                    float3 sunDir = CwInCave() ? float3(0, -1, 0) : -normalize(GetMainLight().direction);
                    half beams = CwShafts(ro, rd, surfT, sceneT, sunDir, _ShaftDensity, i.positionCS.xy, 8, !toon);
                    light += half3(0.85, 1.0, 0.95) * beams * _ShaftStrength * (CwInCave() ? 0.25 : 1);
                }

                float facing = saturate(abs(dot(n, -rd)));
                // Toon: the clear highlight is not drawn, so its light search is skipped.
                float3 toLight = float3(0, 1, 0);
                half3 lightColour = 0;
                if (!toon && !simple) lightColour = CwLightAt(i.positionWS, toLight);
                if (!below)
                {
                    float fresnel = 0.02 + 0.98 * pow(1 - facing, 5);
                    light += _Sky.rgb * fresnel * _Reflect * (CwInCave() ? 0.2 : 1);
                    if (toon) light += WgRim(glow * 0.5, n, rd, toBead, lit);
                    else if (!simple) light += lightColour * CwSoftHighlight(n, float3(0, 1, 0), -rd, toLight, _HighlightSoftness);
                }
                // Soft broad foam along the shore.
                if (style < 0.999) light += CwTint(half3(1, 1, 1), region) * CwSoftFoam(thickness, 0.6, i.positionWS, t) * 0.35 * _FoamAmount * (CwInCave() ? 0.3 : 1) * (1 - style);

                // Soft at the shore and at the disc's rim.
                half fade = smoothstep(0, 0.3, thickness) * (1 - smoothstep(0.8, 1.0, i.rim));
                return half4((color * cover + light) * fade, cover * fade);
            }
            ENDHLSL
        }
    }
}
