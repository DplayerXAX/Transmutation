// Ray-marched water blobs over the crack (World/GravityWell). Clear look since 2026-11-29, cleaned 2026-11-30 (earlier
// versions in Backups/water-look-2026-11-29 and Backups/water-clean-2026-11-30).
// Each blob is a box mesh round a few soft spheres ("lobes"). The lobes of every blob sit in one structured buffer
// (_WaterLobes, world xyz + radius, filled by GravityWell each frame); a renderer reads its own range
// (_LobeStart, _LobeCount, at most MAX_LOBES). The fragment marches a signed distance field of its lobes, then walks
// through the water to the far side or to the rock behind it (scene depth), the exit refined by halving so the
// thickness is smooth (no steps or bands). Shading:
//   - clear: most of what is behind shows straight through (Clarity; the frame behind, so other water and creatures
//     stay); the rest is the refracted opaque picture, tinted towards Tint Colour only with depth (Tint Depth),
//   - no caustics (the golden nets were removed 2026-12-02, Daniel; Backups/water-round3-2026-12-02),
//   - small ripples, a faint sky glint at grazing angles, soft broad foam where it meets rock,
//   - Tyndall light shafts: soft beams through the volume, coming in against the blob's own gravity,
// Style: 1 = Toon (default; since 2026-12-03 the shader showcase's water: two-tone body lit from inside by light beads
//   (WaterLight.hlsl), glow cut into rings, stepped rim, one hard highlight; no shafts or foam), 0 = Clear
//   (the clean clear look: broad soft highlight, smooth jittered beams, rainbow-fringed caustics).
// Far blobs (_Lod = 1) skip caustics and ripples. Not fogged.
Shader "Capstone/World/GravityWater"
{
    Properties
    {
        _Style ("Style (0 Clear, 1 Toon)", Range(0, 1)) = 1
        [Header(Toon)]
        _Shallow ("Toon Shallow Colour", Color) = (0.32, 0.98, 1.0, 1)
        _Deep ("Toon Deep Colour", Color) = (0.0, 0.34, 0.48, 1)
        [HDR] _Glow ("Toon Rim And Beam Colour", Color) = (0.25, 1.6, 2.0, 1)
        _DepthRange ("Toon Depth Range (m)", Float) = 10
        _Bands ("Toon Depth Bands", Range(1, 6)) = 2
        _RimPower ("Toon Rim Power", Float) = 3
        [Header(Light)]
        _ShaftStrength ("Shaft Strength", Range(0, 3)) = 0.7
        _ShaftDensity ("Shaft Density", Range(0, 2)) = 0.35
        _HighlightSoftness ("Highlight Softness (clear)", Range(0, 1)) = 0.5
        _FoamAmount ("Foam Amount", Range(0, 2)) = 0.7
        [Header(Clear)]
        _Clarity ("Clarity", Range(0, 1)) = 0.8
        _TintColor ("Tint Colour", Color) = (0.62, 0.95, 0.86, 1)
        _TintDepth ("Tint Depth (m)", Float) = 14
        _Sky ("Reflected Sky", Color) = (0.72, 0.88, 0.92, 1)
        _Blend ("Lobe Blend (m)", Float) = 1.6
        _Ripple ("Shape Ripple (m)", Float) = 0.04
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
        _Reflect ("Reflection", Range(0, 1)) = 0.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        // The code is shared by two passes: UniversalForward (full resolution, in the transparent queue) and WaterHalfRes
        // (World/Water/WaterHalfRes draws the blobs into a half-size picture and lays it over the frame; it switches the
        // first pass off on the material while it is on).
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ClearWater.hlsl"

            StructuredBuffer<float4> _WaterLobes;
            float _LobeStart, _LobeCount;
            float4 _BlobDown;
            float _Lod, _DepthScale, _Project;
            #define MAX_LOBES 12
            // Necks: where a stream leaves or enters, the surface flares out along it (base / tip, radius in w).
            float4 _NeckA[4], _NeckB[4];
            float _NeckCount;
            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor, _Sky, _Shallow, _Deep, _Glow;
                float _Style, _DepthRange, _Bands, _RimPower, _ShaftStrength, _ShaftDensity, _HighlightSoftness, _FoamAmount;
                float _Clarity, _TintDepth, _Blend, _Ripple, _Refraction, _Reflect;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float SMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1 - h);
            }

            // Distance to the neck k; s = 0 at its base, 1 at its tip.
            float Neck(float3 p, int k, out float s)
            {
                float3 ab = _NeckB[k].xyz - _NeckA[k].xyz;
                s = saturate(dot(p - _NeckA[k].xyz, ab) / max(dot(ab, ab), 1e-4));
                return length(p - _NeckA[k].xyz - ab * s) - lerp(_NeckA[k].w, _NeckB[k].w, s);
            }

            // How much of a neck's tip this point belongs to (0 on the body, 1 at the tip, where the stream takes over).
            float NeckTip(float3 p)
            {
                float tip = 0;
                for (int k = 0; k < (int)_NeckCount; k++)
                {
                    float s;
                    float d = Neck(p, k, s);
                    tip = max(tip, smoothstep(0.65, 1.0, s) * smoothstep(0.6, 0.15, d));
                }
                return tip;
            }

            // Signed distance to the water (negative inside).
            float Map(float3 p)
            {
                int start = (int)_LobeStart, count = min((int)_LobeCount, MAX_LOBES);
                float d = 1e4;
                for (int k = 0; k < count; k++)
                {
                    float4 lobe = _WaterLobes[start + k];
                    d = SMin(d, length(p - lobe.xyz) - lobe.w, _Blend);
                }
                for (int j = 0; j < (int)_NeckCount; j++)
                {
                    float s;
                    float nd = Neck(p, j, s);
                    d = SMin(d, nd, 1.9);
                }
                float t = _Time.y;
                d += sin(p.x * 2.1 + t * 1.3) * sin(p.y * 1.7 - t * 1.1) * sin(p.z * 2.3 + t * 0.9) * _Ripple;
                return d;
            }

            float3 Normal(float3 p)
            {
                const float2 e = float2(0.04, -0.04);
                return normalize(e.xyy * Map(p + e.xyy) + e.yyx * Map(p + e.yyx) + e.yxy * Map(p + e.yxy) + e.xxx * Map(p + e.xxx));
            }

            half4 frag(V i) : SV_Target
            {
                if (_WaterMirrorPass > 0.5) discard;
                float3 ro = GetCameraPositionWS();
                float3 rd = normalize(i.positionWS - ro);
                float2 screen = i.screen.xy / i.screen.w;
                float t = _Time.y;

                // The box in object space (rd is not normalised there, so t stays in world metres).
                float3 oro = TransformWorldToObject(ro);
                float3 ord = mul((float3x3)GetWorldToObjectMatrix(), rd);
                float3 inv = 1.0 / ord;
                float3 t0 = (-0.5 - oro) * inv, t1 = (0.5 - oro) * inv;
                float3 tmin = min(t0, t1), tmax = max(t0, t1);
                float tNear = max(max(max(tmin.x, tmin.y), tmin.z), 0);
                float tFar = min(min(tmax.x, tmax.y), tmax.z);

                // Rock in front ends the ray; its world position comes back from the depth.
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float rawDepth = SampleSceneDepth(screen);
                float sceneT = LinearEyeDepth(rawDepth, _ZBufferParams) / max(dot(rd, forward), 0.05);
                float3 scenePos = ro + rd * sceneT;
                tFar = min(tFar, sceneT);

                bool cheap = _Lod > 0.5;
                float3 down = normalize(_BlobDown.xyz);
                float4 core = _WaterLobes[(int)_LobeStart];

                bool inside = Map(ro) < 0;
                float tm = tNear;
                bool hit = inside;
                if (!inside && tFar > tNear)
                {
                    int steps = cheap ? 24 : 48;
                    [loop]
                    for (int s = 0; s < steps; s++)
                    {
                        float d = Map(ro + rd * tm);
                        if (d < (cheap ? 0.05 : 0.01)) { hit = true; break; }
                        tm += max(d * 0.9, 0.03);
                        if (tm > tFar) break;
                    }
                }

                if (!hit) discard;
                float tHit = inside ? 0 : tm;

                // Through the water: to the far side or the rock behind. From inside the water fills the screen:
                // fewer, longer steps; bigger blobs take longer steps.
                float tExit = tHit, tIn = tHit;
                bool out_ = false;
                int exitSteps = cheap ? 6 : (inside ? 6 : 12);
                float minStep = (cheap ? 0.6 : (inside ? 1.0 : 0.3)) * max(_DepthScale, 1);
                [loop]
                for (int k = 0; k < exitSteps; k++)
                {
                    float d = Map(ro + rd * tExit);
                    if (d > 0.02 && k > 0) { out_ = true; break; }
                    tIn = tExit;
                    tExit += max(-d, minStep);
                    if (tExit > sceneT) { tExit = sceneT; break; }
                }
                // Halve the last step a few times: a smooth thickness, so the tint has no steps.
                if (out_ && !cheap)
                {
                    [unroll] for (int b = 0; b < 4; b++)
                    {
                        float mid = 0.5 * (tIn + tExit);
                        if (Map(ro + rd * mid) < 0) tIn = mid; else tExit = mid;
                    }
                }
                float thickness = max(tExit - tHit, 0);
                bool submerged = sceneT <= tExit + 0.01;

                float3 pHit = ro + rd * tHit;
                float3 nFlat = inside ? -rd : (cheap ? normalize(pHit - core.xyz) : Normal(pHit));
                float3 n = nFlat;
                if (!inside && !cheap) n = CwRipple(pHit, n, t, 0.022);
                half style = saturate(_Style);
                bool toon = style > 0.5;
                // Pure toon (the default): everything weighted by (1 - style) is zero, so it is not computed.
                bool anyClear = style < 0.999;
                // Each region colours its water a little (CwRegion), and water thinning out over rock lets the ground through.
                half4 region = CwRegion(core.xyz);
                half3 shallow = CwTint(_Shallow.rgb, region), deep = CwTint(_Deep.rgb, region), glow = CwTint(_Glow.rgb, region);
                half shore = submerged && !inside ? 1 - smoothstep(0.0, 1.4, thickness) : 0;
                shallow = lerp(shallow, CwWet(region), shore * 0.75);

                // The picture behind, bent by the surface (more in the toon look: wavy line shapes).
                float3 nView = mul((float3x3)UNITY_MATRIX_V, n);
                float bendAmount = _Refraction * lerp(1.0, 1.6, style) * saturate(thickness * 0.3);
                half3 behind = SampleSceneColor(screen - nView.xy * bendAmount);

                // Body. Clear: mostly the frame behind as it is, tinted only with depth. Toon: flat saturated teal,
                // two-tone depth bands; it covers a little less than fully, so water behind it never shows as a hole.
                half clearCover = 0;
                half3 clearBody = 0;
                if (anyClear) clearBody = CwClearBody(behind, thickness, _TintColor.rgb, _TintDepth, _Clarity, clearCover);
                float band = floor(saturate(thickness / (_DepthRange * max(_DepthScale, 1))) * _Bands) / max(_Bands, 1);
                // Toon = the showcase water: lit from inside by the light beads (WaterLight.hlsl), in clean rings.
                float3 toBead = normalize(-down + float3(0.2, 0.3, 0.1));
                float3 toGlow;
                half3 caveGlow = _CaveDarkness > 0.001 ? CwCaveLights(pHit, toGlow) : 0;
                half3 beadSurface = WgSurface(pHit, nFlat, toBead);
                half lit = WgLit(beadSurface, caveGlow, _CaveDarkness);
                half3 toonBody = WgBody(behind, shallow, deep, band, lit, WgGlow(ro, rd, tHit, tExit) * (inside ? 0.35 : 1));
                // Nearly full cover; a little less, so water behind it never shows as a hole.
                half toonCover = lerp(0.86 + 0.1 * band, 0.5, shore);
                half3 color = lerp(clearBody, toonBody, style);
                half cover = lerp(clearCover, toonCover, style);

                half3 light = 0;

                // Clear style only: Tyndall shafts, light coming in against the blob's own gravity.
                if (!cheap && !toon && _ShaftStrength > 0.001)
                {
                    half beams = CwShafts(ro, rd, tHit, tExit, down, _ShaftDensity, i.positionCS.xy, 10, !toon);
                    half3 beamColour = half3(0.85, 1.0, 0.95);
                    light += beamColour * beams * _ShaftStrength * (CwInCave() ? 0.25 : 1);
                }

                float3 toLight = float3(0, 1, 0);
                half3 lightColour = 0;
                if (anyClear) lightColour = CwLightAt(pHit, toLight);
                if (!inside)
                {
                    float facing = saturate(dot(nFlat, -rd));
                    float fresnel = 0.02 + 0.98 * pow(1 - facing, 5);
                    // Toon: stepped rim and one hard highlight from the strongest bead (fixed light when none is near).
                    light += WgRim(glow, nFlat, rd, toBead, lit) * style;
                    if (anyClear)
                    {
                        light += _Sky.rgb * fresnel * _Reflect * (CwInCave() ? 0.2 : 1) * (1 - style);
                        // Clear: a broad soft highlight with faint glints along the ripples (no point-like dots).
                        light += lightColour * CwSoftHighlight(n, nFlat, -rd, toLight, _HighlightSoftness) * (1 - style);
                        // Soft broad foam where the surface meets rock.
                        float gap = sceneT - tHit;
                        light += CwTint(half3(1, 1, 1), region) * CwSoftFoam(gap, 0.7, pHit, t) * 0.4 * _FoamAmount * (CwInCave() ? 0.3 : 1) * (1 - style);
                    }
                }

                // Soft where it meets rock; fades in over the first few centimetres of water.
                half fade = inside ? 1 : smoothstep(0, 0.35, sceneT - tHit) * saturate(thickness / 0.08) * (1 - NeckTip(pHit));
                return half4((color * cover + light) * fade, cover * fade);
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Back faces, so the blob still draws with the camera inside its box.
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "WaterHalfRes"
            Tags { "LightMode" = "WaterHalfRes" }
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
