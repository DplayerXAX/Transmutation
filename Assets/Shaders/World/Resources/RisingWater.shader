// The reverse waterfall (World/ReverseWaterfall): a tube mesh round a curve, water flowing UP it. Clear look since
// 2026-11-29 (earlier banded version in Backups/water-look-2026-11-29).
// Mesh: uv.x = 0..1 round the tube, uv.y = metres along it (from the pool), uv2.x = tube radius, tangent.xyz = the
// curve's direction. Each fragment intersects the view ray with the local round column (centre = vertex - normal *
// radius, axis = tangent) to know how much water it crosses and where the near surface is (camera inside works too),
// then: a clear glassy column (most of the frame behind shows through; a light teal tint only with depth), bright white streaks
// running upwards, fine white spray where the swells are fast, a crisp sun sparkle, a faint sky edge, and a soft fade
// where it meets rock (scene depth). Not fogged.
// Also draws the flowing water columns between blobs (World/WaterStream): there _Coverage < 1, so the column only
// partly replaces what is behind it (the refracted picture has rock only, not the water blobs drawn before it).
// _WaterSimple (global, set by GraphicsQuality on Low): no ripples, spray, foam or highlight.
// Style (2026-11-30): 1 = Toon (default; the 2026-11-24 look: flat teal, cyan rim and streaks), 0 = Clear.
Shader "Capstone/World/RisingWater"
{
    Properties
    {
        _Style ("Style (0 Clear, 1 Toon)", Range(0, 1)) = 1
        _Shallow ("Toon Shallow Colour", Color) = (0.3, 0.98, 1.0, 1)
        _Deep ("Toon Deep Colour", Color) = (0.0, 0.2, 0.34, 1)
        [HDR] _Glow ("Toon Glow", Color) = (0.3, 1.8, 2.2, 1)
        _Bands ("Toon Depth Bands", Range(1, 6)) = 2
        _HighlightSoftness ("Highlight Softness (clear)", Range(0, 1)) = 0.5
        _FoamAmount ("Foam Amount", Range(0, 2)) = 0.7
        _Clarity ("Clarity", Range(0, 1)) = 0.75
        _TintColor ("Tint Colour", Color) = (0.62, 0.95, 0.86, 1)
        _TintDepth ("Tint Depth (m)", Float) = 6
        _Sky ("Reflected Sky", Color) = (0.72, 0.88, 0.92, 1)
        _Streaks ("Streak Strength", Range(0, 2)) = 0.9
        _Coverage ("Coverage", Range(0, 1)) = 1
        _Speed ("Flow Speed (m/s)", Float) = 6
        _Refraction ("Refraction", Range(0, 0.2)) = 0.06
        _Wobble ("Wobble", Range(0, 0.5)) = 0.16
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ClearWater.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor, _Sky, _Shallow, _Deep, _Glow;
                float _Style, _Bands, _HighlightSoftness, _FoamAmount;
                float _Clarity, _TintDepth, _Streaks, _Speed, _Refraction, _Wobble, _Coverage;
            CBUFFER_END
            float _WaterSimple;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 centreWS : TEXCOORD1;
                float3 axisWS : TEXCOORD2;
                float4 uv : TEXCOORD3;      // round, along, radius, swell
                float4 screen : TEXCOORD4;
            };

            // Swells that climb the column: the radius breathes as they pass.
            float Swell(float along, float round)
            {
                float t = _Time.y;
                return sin(along * 0.55 - t * _Speed * 0.55 + round * 6.283) * 0.5 + sin(along * 1.7 - t * _Speed * 1.7 + 1.3) * 0.35;
            }

            V vert(A i)
            {
                V o;
                float radius = i.uv2.x;
                float3 centre = i.positionOS.xyz - i.normalOS * radius;
                float swell = Swell(i.uv.y, i.uv.x);
                float r = radius * (1 + _Wobble * swell);
                float3 p = centre + i.normalOS * r;
                o.positionWS = TransformObjectToWorld(p);
                o.centreWS = TransformObjectToWorld(centre);
                o.axisWS = normalize(TransformObjectToWorldDir(i.tangentOS.xyz));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(i.uv, r, swell);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag(V i) : SV_Target
            {
                if (_WaterMirrorPass > 0.5) discard;
                float3 ro = GetCameraPositionWS();
                float3 rd = normalize(i.positionWS - ro);
                float2 screen = i.screen.xy / i.screen.w;
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float sceneT = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams) / max(dot(rd, forward), 0.05);

                // Ray against the local round column.
                float3 a = i.axisWS;
                float3 w = ro - i.centreWS;
                float3 rdp = rd - a * dot(rd, a), wp = w - a * dot(w, a);
                float A2 = max(dot(rdp, rdp), 1e-5), B = 2 * dot(wp, rdp), C = dot(wp, wp) - i.uv.z * i.uv.z;
                float disc = B * B - 4 * A2 * C;
                bool inside = C < 0;
                if (disc < 0 && !inside) discard;
                float h = sqrt(max(disc, 0));
                float tNear = inside ? 0 : (-B - h) / (2 * A2);
                float tFar = (-B + h) / (2 * A2);
                tFar = min(tFar, sceneT);
                if (tFar <= tNear) discard;
                float thickness = tFar - tNear;
                float3 hit = ro + rd * tNear;
                float3 n = inside ? -rd : normalize(wp + rdp * tNear);
                float facing = saturate(dot(n, -rd));

                // The flow: thin white streaks running up the column, sharper where the swells pass quickly.
                float round = i.uv.x, along = i.uv.y, t = _Time.y;
                float flow = along - t * _Speed;
                float streak = Noise(float2(round * 22, flow * 0.3)) * Noise(float2(round * 9 + 3, flow * 0.8));
                streak = smoothstep(0.36, 0.5, streak);
                float swell = saturate(i.uv.w * 0.7 + 0.3);
                // Fine spray: tiny bright specks on the fast crests.
                bool simple = _WaterSimple > 0.5;
                float spray = simple ? 0 : step(0.93, Noise(float2(round * 60 + 7, flow * 3.1))) * smoothstep(0.55, 0.95, swell);

                float3 nFlat = n;
                if (!inside && !simple) n = CwRipple(hit * 2.0, n, t * 1.6, 0.03);
                half style = saturate(_Style);
                half4 region = CwRegion(hit);
                half3 shallow = CwTint(_Shallow.rgb, region), deep = CwTint(_Deep.rgb, region), glow = CwTint(_Glow.rgb, region);
                float3 nView = mul((float3x3)UNITY_MATRIX_V, n);
                half3 behind = SampleSceneColor(screen - nView.xy * _Refraction * lerp(1.0, 1.6, style) * saturate(thickness));
                // Body: clear (most of the frame behind shows through) or toon (flat teal, two-tone bands, covering
                // a little less than fully so water behind never shows as a hole). Light on top is always added.
                half clearCover;
                half3 clearBody = CwClearBody(behind, thickness, _TintColor.rgb, _TintDepth, _Clarity, clearCover);
                float band = floor(saturate(thickness / (i.uv.z * 2.2)) * _Bands) / max(_Bands, 1);
                float3 toBead = normalize(GetMainLight().direction), toGlow;
                half3 caveGlow = _CaveDarkness > 0.001 ? CwCaveLights(hit, toGlow) : 0;
                half3 beadSurface = WgSurface(hit, nFlat, toBead);
                half lit = WgLit(beadSurface, caveGlow, _CaveDarkness);
                half3 toonBody = WgBody(behind, shallow, deep, band, lit, WgGlow(ro, rd, tNear, tFar));
                half3 body = lerp(clearBody, toonBody, style);
                half bodyCover = lerp(clearCover, 0.86 + 0.1 * band, style);
                half3 streakColour = lerp(half3(1, 1, 1), glow * 0.4 * lit, style);
                half3 light = streakColour * (streak * 0.45 + spray * 0.9) * _Streaks * (0.5 + 0.5 * swell);
                // Soft white foam on the fast crests (fast flow churns).
                if (!simple) light += smoothstep(0.6, 1.0, swell) * (0.5 + 0.5 * Noise(float2(round * 6, flow * 0.5))) * 0.25 * _FoamAmount * (1 - style);
                if (!inside)
                {
                    float fresnel = 0.02 + 0.98 * pow(1 - facing, 5);
                    // Pure toon (the default): the clear highlight is weighted out, so its light search is skipped.
                    float3 toLight = float3(0, 1, 0);
                    half3 lightColour = 0;
                    if (style < 0.999 && !simple) lightColour = CwLightAt(hit, toLight);
                    light += _Sky.rgb * fresnel * 0.15 * (CwInCave() ? 0.3 : 1) * (1 - style);
                    float rim = pow(1 - facing, 3);
                    light += lerp(0.05 * rim, WgRim(glow, nFlat, rd, toBead, lit), style);
                    if (!simple) light += lightColour * CwSoftHighlight(n, nFlat, -rd, toLight, _HighlightSoftness) * (1 - style);
                }
                half fade = inside ? 1 : saturate((sceneT - tNear) / 0.4) * saturate(thickness / 0.1);
                half cover = saturate(_Coverage) * bodyCover;
                return half4((body * cover + light) * fade, cover * fade);
            }
            ENDHLSL
        }
    }
}
