// Flowing water streams (World/WaterStream: WaterBody Column / Fall and the crack-region columns), 2026-12-01.
// Instead of a stiff round tube the stream is a living ribbon of glassy water: the vertex shader flattens each ring into
// an ellipse whose wide axis twists along the length and over time, sways the centre line sideways in slow travelling
// waves (anchored at both ends so the stream still meets its blobs), and ripples the surface with wrinkles that run
// with the flow; the two thin edges break into little lips. The ends taper and break up.
// Mesh (WaterStream.BuildMesh): uv.x = 0..1 round the ring, uv.y = metres along, uv2.x = ring radius, uv2.y = 0..1
// along, uv3.xyz = the ring's reference normal (frame with tangent.xyz), uv3.w = per-stream seed.
// Look matches the blobs (GravityWater) so streams and blobs read as one water (2026-12-02): Style 1 = Toon (default:
// same teal body, bands, cyan rim and one clean highlight, faint flow streaks), 0 = Clear (refracted frame with a light
// tint, glassy glints, white lips). First version (busier, glassier): Backups/stream-flora-2026-12-01/WaterRibbon_v1.shader.
// _WaterSimple (global, Low preset): no wrinkle normals, lips or streak sparkle; motion stays (vertex only).
Shader "Capstone/World/WaterRibbon"
{
    Properties
    {
        _Style ("Style (0 Clear, 1 Toon)", Range(0, 1)) = 1
        _Shallow ("Toon Shallow Colour", Color) = (0.32, 0.98, 1.0, 1)
        _Deep ("Toon Deep Colour", Color) = (0.0, 0.34, 0.48, 1)
        [HDR] _Glow ("Toon Glow", Color) = (0.25, 1.6, 2.0, 1)
        _Bands ("Toon Depth Bands", Range(1, 6)) = 2
        _Clarity ("Clarity", Range(0, 1)) = 0.8
        _TintColor ("Tint Colour", Color) = (0.62, 0.95, 0.86, 1)
        _TintDepth ("Tint Depth (m)", Float) = 4
        _Sky ("Reflected Sky", Color) = (0.72, 0.88, 0.92, 1)
        _Streaks ("Streak Strength", Range(0, 2)) = 1
        _Coverage ("Coverage", Range(0, 1)) = 1
        _Speed ("Flow Speed (m/s)", Float) = 4.5
        _Refraction ("Refraction", Range(0, 0.3)) = 0.04
        _Widen ("Ribbon Width (x radius)", Range(1, 2.5)) = 1.2
        _Flatten ("Ribbon Thickness (x radius)", Range(0.15, 1)) = 0.72
        _Twist ("Twist (turns per metre)", Range(0, 0.5)) = 0.09
        _TwistSpeed ("Twist Drift (rad/s)", Range(-2, 2)) = 0.5
        _Sway ("Sway (x radius)", Range(0, 2)) = 0.8
        _SwayLength ("Sway Wavelength (m)", Float) = 7
        _Wrinkle ("Surface Wrinkles", Range(0, 0.5)) = 0.12
        _Lips ("Edge Lips", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front   // the WaterStream tube is wound inwards (as for RisingWater), so its near side is a back face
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
                float _Style, _Bands, _Clarity, _TintDepth, _Streaks, _Coverage, _Speed, _Refraction;
                float _Widen, _Flatten, _Twist, _TwistSpeed, _Sway, _SwayLength, _Wrinkle, _Lips;
            CBUFFER_END
            float _WaterSimple;
            float _Guide;   // 1 = ridable: chevrons run along it, pointing where it goes
            float4 _Join;   // metres from the start / end where a blob's surface is crossed (-1 free), neck length, total metres

            // 0 at the place a joined end leaves its blob, growing outwards in neck lengths (large for free ends).
            float FromJoin(float along)
            {
                float L = max(_Join.z, 0.1);
                float a = _Join.x >= 0 ? (along - _Join.x) / L : 100;
                float b = _Join.y >= 0 ? (_Join.w - along - _Join.y) / L : 100;
                return min(a, b);
            }

            struct A
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 uv3 : TEXCOORD2;
            };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 flow : TEXCOORD2;     // round (0..1), flow coordinate (m), 0..1 along, edge (1 at the thin edges)
                float4 shape : TEXCOORD3;    // half thickness, half width, lip, seed
                float4 screen : TEXCOORD4;
                float3 axisWS : TEXCOORD5;
            };

            V vert(A i)
            {
                V o;
                float r = i.uv2.x, u = i.uv2.y, along = i.uv.y, seed = i.uv3.w;
                float3 t = normalize(i.tangentOS.xyz);
                float3 n0 = normalize(i.uv3.xyz - t * dot(i.uv3.xyz, t));
                float3 b0 = cross(t, n0);
                float3 centre = i.positionOS.xyz - i.normalOS * r;
                float time = _Time.y;
                // Anchored ends: the sway fades out near both ends so the stream still meets what it pours from/into.
                float ends = smoothstep(0, 0.18, u) * smoothstep(0, 0.18, 1 - u);
                // Joined to a blob: still, round and as wide as the neck there; the ribbon wakes up past it.
                float wake = smoothstep(0.9, 2.2, FromJoin(along));
                ends *= wake * saturate(i.tangentOS.w);   // tangent.w: room between rock walls
                // Wider towards the blob: the ribbon grows out of the neck instead of sticking into it.
                r *= 1 + 0.6 * (1 - smoothstep(0.2, 2.0, FromJoin(along)));

                // Twist: the ribbon's wide axis turns along the length and drifts slowly over time.
                float phi = seed * 6.283 + along * _Twist * 6.283 + sin(along * 0.31 - time * 0.8 + seed) * 1.1 + time * _TwistSpeed;
                float3 e1 = n0 * cos(phi) + b0 * sin(phi);
                float3 e2 = cross(t, e1);

                // Serpentine sway: two slow travelling waves push the centre sideways.
                float k = 6.283 / max(_SwayLength, 0.5), w = time * _Speed * 0.3;
                float s1 = sin(along * k - w + seed * 3.1), s2 = sin(along * k * 0.57 - w * 0.71 + seed * 5.3);
                centre += (n0 * s1 + b0 * s2 * 0.75) * r * _Sway * ends;

                // Ellipse ring with wrinkles that run with the flow; lips rise at the thin edges.
                float a = i.uv.x * 6.283, ca = cos(a), sa = sin(a);
                float W = r * lerp(1, _Widen, wake), H = r * lerp(1, _Flatten, wake);
                float flow = along - time * _Speed;
                float wr = sin(flow * 2.3 + a * 3 + seed) * 0.5 + sin(flow * 4.9 - a * 2 + 1.7) * 0.3 + sin(flow * 1.1 + a * 5 + seed * 2) * 0.2;
                float edge = ca * ca;
                float lip = saturate(sin(flow * 3.7 + a * 1.3 + seed * 11) * 0.5 + sin(flow * 8.3 + seed * 7) * 0.5) * edge * edge;
                float bump = 1 + _Wrinkle * wr * wake * (0.4 + 0.6 * edge) + _Lips * 0.35 * lip * wake;
                float3 p = centre + (e1 * ca * W + e2 * sa * H) * bump;
                float3 nrm = normalize(e1 * ca / W + e2 * sa / H);

                o.positionWS = TransformObjectToWorld(p);
                o.normalWS = normalize(TransformObjectToWorldNormal(nrm));
                o.axisWS = normalize(TransformObjectToWorldDir(t));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.flow = float4(i.uv.x, flow, u, edge);
                o.shape = float4(H, W, lip, seed);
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
                float eye = dot(i.positionWS - ro, forward);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);

                float round = i.flow.x, flow = i.flow.y, u = i.flow.z, edge = i.flow.w, seed = i.shape.w;
                float time = _Time.y;
                bool simple = _WaterSimple > 0.5;

                // Ends break up into loose tongues instead of a clean cap.
                float tongues = Noise(float2(round * 9 + seed, flow * 1.3));
                // Free ends break up over a couple of metres; joined ends fade in over the blob's neck.
                float freeA = _Join.x >= 0 ? 100 : u * _Join.w, freeB = _Join.y >= 0 ? 100 : (1 - u) * _Join.w;
                float fromJoin = FromJoin(flow + time * _Speed);
                float endFade = saturate(min(freeA, freeB) / 2.5 * 1.7 - tongues * 0.7);
                endFade *= smoothstep(0.2, 0.6, fromJoin);
                if (endFade <= 0.001) discard;

                float3 nFlat = normalize(i.normalWS);
                float3 n = nFlat;
                if (!simple)
                {
                    // Fine turbulent wrinkles: ripples carried along the axis with the flow.
                    float3 q = float3(cos(round * 6.283) * i.shape.y, sin(round * 6.283) * i.shape.x, flow) * 2.6;   // ring space: no moire as time grows
                    n = CwRipple(q, n, time * 2.2, 0.035 + 0.025 * edge);
                }
                float facing = saturate(dot(n, -rd));
                float facingFlat = saturate(dot(nFlat, -rd));
                float thickness = min(2 * i.shape.x / max(saturate(dot(nFlat, -rd)), 0.22), 2 * i.shape.y);

                // Same water family as the blobs (GravityWater): in toon the same flat teal body over the refracted
                // frame, the same two-tone bands, crisp cyan rim and one clean round highlight on the smooth shape;
                // the flow shows only as faint streaks. Glassy glints and white froth belong to the clear style.
                half style = saturate(_Style);
                half4 region = CwRegion(i.positionWS);
                half3 shallow = CwTint(_Shallow.rgb, region), deep = CwTint(_Deep.rgb, region), glow = CwTint(_Glow.rgb, region);
                float3 nView = mul((float3x3)UNITY_MATRIX_V, lerp(n, nFlat, style * 0.6));
                half3 behind = SampleSceneColor(screen - nView.xy * _Refraction * lerp(1.0, 1.6, style) * saturate(0.35 + thickness));
                half clearCover;
                half3 clearBody = CwClearBody(behind, thickness, _TintColor.rgb, _TintDepth, _Clarity, clearCover);
                float band = floor(saturate(thickness / (i.shape.y * 1.6)) * _Bands) / max(_Bands, 1);
                band *= smoothstep(0.8, 3.5, fromJoin);   // the neck is as light as the blob's thin water
                float3 toBead = normalize(GetMainLight().direction), toGlow;
                half3 caveGlow = _CaveDarkness > 0.001 ? CwCaveLights(i.positionWS, toGlow) : 0;
                half3 beadSurface = WgSurface(i.positionWS, nFlat, toBead);
                half lit = WgLit(beadSurface, caveGlow, _CaveDarkness);
                float tHit = length(i.positionWS - ro);
                half3 toonBody = WgBody(behind, shallow, deep, band, lit, WgGlow(ro, rd, tHit, tHit + thickness));
                half3 body = lerp(clearBody, toonBody, style);
                half bodyCover = lerp(clearCover, 0.86 + 0.1 * band, style);

                // Streaks running with the flow: bright white (clear), faint glow tint (toon).
                float streak = Noise(float2(round * 18, flow * 0.22)) * Noise(float2(round * 7 + 3, flow * 0.6));
                streak = smoothstep(0.34, 0.5, streak);
                half3 light = lerp(half3(0.5, 0.5, 0.5), glow * 0.12 * lit, style) * streak * _Streaks;
                // Direction: crisp chevrons every few metres, tip forward, running with the flow; brighter at the mouth.
                if (_Guide > 0.5)
                {
                    float chevron = frac((flow + edge * 0.9) / 4.0);
                    float tail = smoothstep(0.80, 0.83, chevron) * (1 - smoothstep(0.93, 0.96, chevron));
                    float second = smoothstep(0.64, 0.67, chevron) * (1 - smoothstep(0.70, 0.73, chevron)) * 0.5;
                    float start = flow + time * _Speed - max(_Join.x, 0);
                    light += glow * (tail + second) * (0.32 + 0.4 * (1 - smoothstep(2.0, 6.0, start)));
                }

                float3 toLight;
                half3 lightColour = CwLightAt(i.positionWS, toLight);
                float3 h = normalize(toLight - rd);
                float ndh = saturate(dot(n, h));
                half clearSpec = CwSoftHighlight(n, nFlat, -rd, toLight, 0.4);
                if (!simple)
                {
                    clearSpec += smoothstep(0.985, 0.998, ndh) * 0.8;
                    clearSpec += smoothstep(0.86, 0.97, ndh) * smoothstep(0.45, 0.7, Noise(float2(round * 26 + seed, flow * 0.35))) * 0.7;
                }
                light += lightColour * clearSpec * _Streaks * (1 - style);

                // Rim: sky fresnel (clear) / the blobs' cyan rim (toon).
                float fresnel = 0.02 + 0.98 * pow(1 - facing, 5);
                light += _Sky.rgb * fresnel * 0.1 * (CwInCave() ? 0.2 : 1) * (1 - style);
                light += WgRim(glow, nFlat, rd, toBead, lit) * style;

                // White lips and froth on the thin edges (clear style).
                if (!simple)
                {
                    float froth = smoothstep(0.55, 0.85, Noise(float2(round * 40 + seed, flow * 2.4))) * edge * edge;
                    light += (froth * 0.5 + i.shape.z * 0.35) * _Lips * (1 - style);
                }

                half contact = saturate((sceneEye - eye) / 0.35);
                half fade = endFade * contact;
                half cover = saturate(_Coverage) * bodyCover;
                return half4((body * cover + light) * fade, cover * fade);
            }
            ENDHLSL
        }
    }
}
