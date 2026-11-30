// Ray-marched water blobs over the crack (World/GravityWell), after Capstone/Cave/StrangeWater.
// Each blob is a box mesh round a few soft spheres ("lobes"). The lobes of every blob sit in one structured buffer
// (_WaterLobes, world xyz + radius, filled by GravityWell each frame); a renderer reads its own range
// (_LobeStart, _LobeCount). The fragment marches a signed distance field of its lobes (metaball blend + ripple),
// then walks through the water to the far side or to the rock behind it (scene depth):
//   - the opaque picture behind is bent by the surface normal (refraction, needs URP Opaque Texture),
//   - the colour steps darker in bands with the thickness of water crossed,
//   - light shafts: caustics on the side facing against the blob's own gravity (_BlobDown), marched down through it,
//   - soft edges where the water meets rock, a hard bright rim and highlight, and an underwater look from inside.
// Not fogged: the water glows a little by itself so it reads in the black and white world.
// Many blobs (the regional layout): each renderer only marches its own lobes, at most MAX_LOBES of them.
// Far blobs get _Lod = 1 (fewer steps, no light shafts); _DepthScale stretches the depth bands for big lakes.
Shader "Hidden/Capstone/Before/GravityWater"
{
    Properties
    {
        _Shallow ("Shallow Colour", Color) = (0.32, 0.98, 1.0, 1)
        _Deep ("Deep Colour", Color) = (0.0, 0.34, 0.48, 1)
        [HDR] _Glow ("Glow", Color) = (0.25, 1.6, 2.0, 1)
        _DepthRange ("Depth Range (m)", Float) = 10
        _Bands ("Depth Bands", Range(1, 8)) = 4
        _Blend ("Lobe Blend (m)", Float) = 1.6
        _Ripple ("Ripple (m)", Float) = 0.07
        _Refraction ("Refraction", Range(0, 0.2)) = 0.05
        _CausticScale ("Caustic Scale", Float) = 0.55
        _ShaftFalloff ("Shaft Falloff", Float) = 0.25
        _ShaftBands ("Shaft Bands", Range(1, 8)) = 3
        _RimPower ("Rim Power", Float) = 3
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            StructuredBuffer<float4> _WaterLobes;
            float _LobeStart, _LobeCount;
            float4 _BlobDown;
            float _Lod, _DepthScale;
            #define MAX_LOBES 12
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Glow;
                float _DepthRange, _Bands, _Blend, _Ripple, _Refraction, _CausticScale, _ShaftFalloff, _ShaftBands, _RimPower;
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
                float t = _Time.y;
                d += sin(p.x * 2.1 + t * 1.3) * sin(p.y * 1.7 - t * 1.1) * sin(p.z * 2.3 + t * 0.9) * _Ripple;
                return d;
            }

            float3 Normal(float3 p)
            {
                const float2 e = float2(0.04, -0.04);
                return normalize(e.xyy * Map(p + e.xyy) + e.yyx * Map(p + e.yyx) + e.yxy * Map(p + e.yxy) + e.xxx * Map(p + e.xxx));
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            // Hard-edged caustic web (as in StrangeWater).
            float Caustics(float2 q)
            {
                float s = _Time.y * 0.7;
                float2 p1 = q + float2(sin(q.y * 1.2 + s), cos(q.x * 1.2 + s * 0.8));
                float2 p2 = q * 1.3 - float2(cos(q.y * 0.8 - s * 0.9), sin(q.x * 0.8 - s));
                float c = 1 - abs(Noise(p1) - Noise(p2));
                return smoothstep(0.82, 0.85, c);
            }
            // Caustic coordinates on a plane across the blob's gravity.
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

                // The box in object space (rd is not normalised there, so t stays in world metres).
                float3 oro = TransformWorldToObject(ro);
                float3 ord = mul((float3x3)GetWorldToObjectMatrix(), rd);
                float3 inv = 1.0 / ord;
                float3 t0 = (-0.5 - oro) * inv, t1 = (0.5 - oro) * inv;
                float3 tmin = min(t0, t1), tmax = max(t0, t1);
                float tNear = max(max(max(tmin.x, tmin.y), tmin.z), 0);
                float tFar = min(min(tmax.x, tmax.y), tmax.z);

                // Rock in front ends the ray.
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float sceneT = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams) / max(dot(rd, forward), 0.05);
                tFar = min(tFar, sceneT);
                if (tFar <= tNear) discard;

                bool cheap = _Lod > 0.5;
                bool inside = Map(ro) < 0;
                float t = tNear;
                bool hit = inside;
                if (!inside)
                {
                    [loop]
                    int steps = cheap ? 24 : 48;
                    for (int s = 0; s < steps; s++)
                    {
                        float d = Map(ro + rd * t);
                        if (d < (cheap ? 0.05 : 0.01)) { hit = true; break; }
                        t += max(d * 0.9, 0.03);
                        if (t > tFar) break;
                    }
                }
                if (!hit) discard;
                float tHit = inside ? 0 : t;

                // Through the water: to the far side or the rock behind.
                float3 down = normalize(_BlobDown.xyz);
                float tExit = tHit;
                float shafts = 0;
                float4 core = _WaterLobes[(int)_LobeStart];
                // From inside, the water fills the screen: fewer, longer steps.
                int exitSteps = cheap ? 6 : (inside ? 6 : 12);
                // Bigger blobs take longer steps through the water, so a lake costs about what a small blob does.
                float minStep = (cheap ? 0.6 : (inside ? 1.0 : 0.3)) * max(_DepthScale, 1);
                [loop]
                for (int k = 0; k < exitSteps; k++)
                {
                    float3 p = ro + rd * tExit;
                    float d = Map(p);
                    if (d > 0.02 && k > 0) break;
                    // Light comes in against gravity: the further along "down" from the blob's top, the weaker.
                    // From inside, shafts only near the camera (where they show).
                    if (!cheap && (!inside || k < 2))
                    {
                        float deep = dot(p - core.xyz, down) + core.w;
                        shafts += Caustics(Across(p, down)) * exp(-max(deep, 0) * _ShaftFalloff / max(_DepthScale, 1));
                    }
                    tExit += max(-d, minStep);
                    if (tExit > tFar) { tExit = tFar; break; }
                }
                float thickness = max(tExit - tHit, 0);

                // Far: one cheap normal from the nearest lobe instead of four extra field samples.
                float3 n = inside ? -rd : (cheap ? normalize(ro + rd * tHit - core.xyz) : Normal(ro + rd * tHit));
                float facing = saturate(dot(n, -rd));
                float3 nView = mul((float3x3)UNITY_MATRIX_V, n);
                float bend = _Refraction * saturate(thickness * 0.5);
                half3 background = SampleSceneColor(screen - nView.xy * bend);

                float band = floor(saturate(thickness / (_DepthRange * max(_DepthScale, 1))) * _Bands) / _Bands;
                half3 color = lerp(background * _Shallow.rgb, _Deep.rgb, band);
                shafts = floor(saturate(shafts * 0.12) * _ShaftBands) / _ShaftBands;
                color += _Glow.rgb * shafts * 0.45;

                if (!inside)
                {
                    float rim = pow(1 - facing, _RimPower);
                    color += _Glow.rgb * step(0.55, rim) * 0.35 + _Glow.rgb * rim * 0.15;
                    float3 halfway = normalize(-rd + normalize(-down + float3(0.2, 0.3, 0.1)));
                    color += step(0.985, dot(n, halfway)) * 0.9;
                }

                // Soft where it meets rock; fades in over the first few centimetres of water.
                half fade = inside ? 1 : saturate((sceneT - tHit) / 0.5) * saturate(thickness / 0.15);
                return half4(color * fade, fade);
            }
            ENDHLSL
        }
    }
}
