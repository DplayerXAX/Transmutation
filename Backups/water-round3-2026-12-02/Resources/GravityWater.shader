// Ray-marched water blobs over the crack (World/GravityWell). Clear look since 2026-11-29, cleaned 2026-11-30 (earlier
// versions in Backups/water-look-2026-11-29 and Backups/water-clean-2026-11-30).
// Each blob is a box mesh round a few soft spheres ("lobes"). The lobes of every blob sit in one structured buffer
// (_WaterLobes, world xyz + radius, filled by GravityWell each frame); a renderer reads its own range
// (_LobeStart, _LobeCount, at most MAX_LOBES). The fragment marches a signed distance field of its lobes, then walks
// through the water to the far side or to the rock behind it (scene depth), the exit refined by halving so the
// thickness is smooth (no steps or bands). Shading:
//   - clear: most of what is behind shows straight through (Clarity; the frame behind, so other water and creatures
//     stay); the rest is the refracted opaque picture, tinted towards Tint Colour only with depth (Tint Depth),
//   - golden caustic nets added on rock inside the water and on rock below the blob (along its own "down"), placed
//     with the scene depth; in the dark caves they come from the glow creatures / baton lights (CaveReveal) instead,
//   - small ripples, a faint sky glint at grazing angles, soft broad foam where it meets rock,
//   - Tyndall light shafts: soft beams through the volume, coming in against the blob's own gravity,
// Style (2026-11-30, Daniel): 1 = Toon (default; the look of 2026-11-24, Backups/water-look-2026-11-29/GravityWater:
//   flat saturated teal, two-tone depth bands, crisp cyan rim, one clean round highlight, banded beams), 0 = Clear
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
        [HDR] _Gold ("Caustic Colour", Color) = (1.7, 1.3, 0.55, 1)
        _Blend ("Lobe Blend (m)", Float) = 1.6
        _Ripple ("Shape Ripple (m)", Float) = 0.04
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
        _Reflect ("Reflection", Range(0, 1)) = 0.1
        _CausticScale ("Caustic Cells Per Metre", Float) = 1.5
        _CausticStrength ("Caustic Strength", Range(0, 3)) = 1.2
        _ProjectDepth ("Caustics Below (m)", Float) = 20
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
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
                half4 _TintColor, _Sky, _Gold, _Shallow, _Deep, _Glow;
                float _Style, _DepthRange, _Bands, _RimPower, _ShaftStrength, _ShaftDensity, _HighlightSoftness, _FoamAmount;
                float _Clarity, _TintDepth, _Blend, _Ripple, _Refraction, _Reflect, _CausticScale, _CausticStrength, _ProjectDepth;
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
                    tip = max(tip, smoothstep(0.65, 1.0, s) * smoothstep(0.35, 0.1, d));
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
                    d = SMin(d, nd, 1.1);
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

            // Plane coordinates across the blob's gravity (caustics are laid on these).
            float2 Across(float3 p, float3 down)
            {
                float3 u = normalize(abs(down.y) < 0.9 ? cross(down, float3(0, 1, 0)) : cross(down, float3(1, 0, 0)));
                float3 v = cross(down, u);
                return float2(dot(p, u), dot(p, v)) * _CausticScale;
            }

            half4 frag(V i) : SV_Target
            {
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

                // Rock under the blob (along its own down) catches the light through it.
                half under = 0;
                if (!cheap && _Project > 0.5)
                {
                    float h = dot(scenePos - core.xyz, down);
                    if (h > 0 && h < _ProjectDepth)
                    {
                        float m = Map(scenePos - down * h);
                        under = saturate(-m / 1.5) * exp(-h * 0.08) * (1 - h / _ProjectDepth);
                    }
                }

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

                half3 gold = _Gold.rgb * _CausticStrength;
                if (!hit)
                {
                    if (under < 0.002) discard;
                    // Only light added on the rock below.
                    return half4(CwCausticLight(scenePos, gold) * CwCaustics(Across(scenePos, down), t) * under * 0.6, 0);
                }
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
                half clearCover;
                half3 clearBody = CwClearBody(behind, thickness, _TintColor.rgb, _TintDepth, _Clarity, clearCover);
                float band = floor(saturate(thickness / (_DepthRange * max(_DepthScale, 1))) * _Bands) / max(_Bands, 1);
                half3 toonBody = lerp(behind * shallow, deep, band * 0.8);
                half toonCover = lerp(0.72 + 0.25 * band, 0.5, shore);
                half3 color = lerp(clearBody, toonBody, style);
                half cover = lerp(clearCover, toonCover, style);

                // Caustics on rock inside the water (weaker deeper down) and below the blob, with soft rainbow edges.
                half3 light = 0;
                if (!cheap)
                {
                    half amount = under * 0.6;
                    if (submerged) amount += 0.8 * exp(-max(dot(scenePos - core.xyz, down) + core.w, 0) * 0.04);
                    if (amount > 0.01)
                    {
                        float2 q = Across(scenePos, down);
                        half3 net = CwCaustics(q, t);
                        light += (CwCausticLight(scenePos, gold) * net + CwCausticFringe(net, q, t)) * amount;
                        light += CwRainbowDapple(scenePos, t) * under * 0.5;
                    }
                }

                // Tyndall shafts: light coming in against the blob's own gravity, beams through the water volume.
                if (!cheap && _ShaftStrength > 0.001)
                {
                    half beams = CwShafts(ro, rd, tHit, tExit, down, _ShaftDensity, i.positionCS.xy, 10, !toon);
                    half3 beamColour = lerp(lerp(half3(0.85, 1.0, 0.95), gold * 0.6, 0.3), glow * 0.5, style);
                    if (toon) beams = floor(saturate(beams * 0.8) * 3) / 3;
                    light += beamColour * beams * _ShaftStrength * (CwInCave() ? 0.25 : 1);
                }

                float3 toLight;
                half3 lightColour = CwLightAt(pHit, toLight);
                if (!inside)
                {
                    float facing = saturate(dot(nFlat, -rd));
                    float fresnel = 0.02 + 0.98 * pow(1 - facing, 5);
                    light += _Sky.rgb * fresnel * _Reflect * (CwInCave() ? 0.2 : 1) * (1 - style * 0.5);
                    // Toon: a crisp cyan rim line and one clean round highlight per blob (flat normal, fixed light).
                    float rim = pow(1 - facing, _RimPower);
                    light += glow * (step(0.55, rim) * 0.35 + rim * 0.15) * style;
                    float3 halfway = normalize(-rd + normalize(-down + float3(0.2, 0.3, 0.1)));
                    light += step(0.985, dot(nFlat, halfway)) * 0.9 * style;
                    // Clear: a broad soft highlight with faint glints along the ripples (no point-like dots).
                    light += lightColour * CwSoftHighlight(n, nFlat, -rd, toLight, _HighlightSoftness) * (1 - style);
                    // Soft broad foam where the surface meets rock.
                    float gap = sceneT - tHit;
                    light += CwTint(half3(1, 1, 1), region) * CwSoftFoam(gap, 0.7, pHit, t) * 0.4 * _FoamAmount * (CwInCave() ? 0.3 : 1);
                }

                // Soft where it meets rock; fades in over the first few centimetres of water.
                half fade = inside ? 1 : smoothstep(0, 0.35, sceneT - tHit) * saturate(thickness / 0.08) * (1 - NeckTip(pHit));
                return half4((color * cover + light) * fade, cover * fade);
            }
            ENDHLSL
        }
    }
}
