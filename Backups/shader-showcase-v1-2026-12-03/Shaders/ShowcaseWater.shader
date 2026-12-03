// All the water at once: blobs, streams and drops are one ray-marched field inside one box (the look follows the game's
// GravityWater: flat teal, two depth bands, cyan rim, one hard highlight). New here: the beads light the water from
// inside. The light scattered towards the eye has a closed form (the integral of 1/d^2 along the ray), so there is no
// second march; it is then cut into bands.
Shader "Capstone/Showcase/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.32, 0.98, 1, 1)
        _Deep ("Deep", Color) = (0, 0.34, 0.48, 1)
        [HDR] _Glow ("Rim", Color) = (0.25, 1.6, 2, 1)
        _DepthRange ("Depth Range (m)", Float) = 4
        _Refraction ("Refraction", Range(0, 0.1)) = 0.045
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
            #include "ShowcaseField.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Glow;
                float _DepthRange, _Refraction;
            CBUFFER_END
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; };
            V vert(float4 positionOS : POSITION)
            {
                V o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float3 Normal(float3 p)
            {
                const float2 e = float2(0.03, -0.03);
                return normalize(e.xyy * ScMap(p + e.xyy) + e.yyx * ScMap(p + e.yyx) + e.yxy * ScMap(p + e.yxy) + e.xxx * ScMap(p + e.xxx));
            }

            // Integral of 1 / (distance to the light)^2 from a to b along the ray.
            float InScatter(float3 ro, float3 rd, float a, float b, float3 light)
            {
                float3 q = ro - light;
                float m = dot(rd, q);
                float h = sqrt(max(dot(q, q) - m * m, 0.06));
                return (atan((b + m) / h) - atan((a + m) / h)) / h;
            }

            half4 frag(V i) : SV_Target
            {
                float3 ro = GetCameraPositionWS();
                float3 rd = normalize(i.positionWS - ro);
                float3 oro = TransformWorldToObject(ro), ord = mul((float3x3)GetWorldToObjectMatrix(), rd);
                float3 inv = 1.0 / ord;
                float3 t0 = (-0.5 - oro) * inv, t1 = (0.5 - oro) * inv;
                float3 tmin = min(t0, t1), tmax = max(t0, t1);
                float tNear = max(max(max(tmin.x, tmin.y), tmin.z), 0), tFar = min(min(tmax.x, tmax.y), tmax.z);
                // Each pixel once: on the far side of the box (works from inside, and whichever way a mirror winds).
                if (dot(i.positionWS - ro, rd) < 0.5 * (tNear + tFar)) discard;

                bool mirror = _ScMirrorPass > 0.5;
                float2 screen = i.screen.xy / i.screen.w;
                float sceneT = 1e4;
                if (!mirror)
                    sceneT = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams) / max(dot(rd, -UNITY_MATRIX_V[2].xyz), 0.05);
                tFar = min(tFar, sceneT);

                if (!ScSpan(ro, rd, tNear, tFar)) discard;
                float t = tNear;
                bool inside = tNear <= 0 && ScMap(ro) < 0;
                bool hit = inside;
                if (!inside)
                {
                    int steps = mirror ? 36 : 72;
                    [loop] for (int s = 0; s < steps; s++)
                    {
                        if (t >= tFar) break;
                        float d = ScMap(ro + rd * t);
                        if (d < 0.012) { hit = true; break; }
                        t += max(d * 0.9, 0.02);
                    }
                }
                if (!hit) discard;

                // Through the water; the last step is halved a few times for a smooth thickness.
                float tHit = t, tIn = t, tExit = t;
                bool left = false;
                [loop] for (int k = 0; k < 14; k++)
                {
                    tIn = tExit;
                    tExit += max(-ScMap(ro + rd * tExit), 0.22);
                    if (tExit > sceneT) { tExit = sceneT; break; }
                    if (ScMap(ro + rd * tExit) > 0.02) { left = true; break; }
                }
                if (left)
                {
                    [loop] for (int h = 0; h < 4; h++)
                    {
                        float mid = 0.5 * (tIn + tExit);
                        if (ScMap(ro + rd * mid) < 0) tIn = mid; else tExit = mid;
                    }
                }
                float thick = max(tExit - tHit, 0);
                float3 p = ro + rd * tHit;
                float3 n = inside ? -rd : Normal(p);

                half style = saturate(_ScShow.w);
                half3 behind = 0;
                if (!mirror)
                {
                    float2 off = mul((float3x3)UNITY_MATRIX_V, n).xy * _Refraction * (inside ? 0.2 : 1) * saturate(thick);
                    behind = SampleSceneColor(screen - off);
                }

                // Light inside the water, and how lit the surface is.
                float3 scatter = 0, surface = 0;
                float best = 0;
                float3 toLight = float3(0, 1, 0);
                [loop] for (int b = 0; b < SC_BEADS; b++)
                {
                    scatter += _ScBeadTint[b].rgb * InScatter(ro, rd, tHit, tExit, _ScBead[b].xyz) * _ScBeadTint[b].a;
                    float3 to = _ScBead[b].xyz - p;
                    float dist = length(to), f = ScFalloff(dist, 12) * _ScBeadTint[b].a;
                    surface += _ScBeadTint[b].rgb * f;
                    if (f > best && dot(n, to) > 0) { best = f; toLight = to / max(dist, 0.01); }
                }
                surface += ScWaves(p) * 0.6;
                half lit = 0.14 + saturate(dot(surface, float3(0.4, 0.4, 0.2)) * 1.6);
                scatter *= 0.35;
                float3 cut = floor(scatter * 4 + 0.35) / 4;
                scatter = lerp(scatter, cut, 0.75 * style);

                float band = floor(saturate(thick / _DepthRange) * 2) / 2;
                half3 toon = lerp(behind * _Shallow.rgb, _Deep.rgb * lit, band * 0.6 + 0.12);
                half3 clear = behind * exp(-thick * half3(0.3, 0.06, 0.05)) + _Deep.rgb * lit * 0.06;
                half3 col = lerp(clear, toon, style) + scatter * lerp(_Shallow.rgb, half3(1, 1, 1), 0.45);
                if (!inside)
                {
                    float rim = pow(1 - saturate(dot(n, -rd)), 3);
                    col += _Glow.rgb * lit * lerp(rim * 0.12, step(0.5, rim) * 0.5 + rim * 0.15, style);
                    float3 halfway = normalize(-rd + normalize(toLight + float3(0.1, 0.6, 0.1)));
                    float spec = dot(n, halfway);
                    col += lerp(smoothstep(0.95, 1, spec) * 0.4, step(0.986, spec) * 0.95, style) * saturate(lit * 1.5);
                }
                half fade = inside ? 1 : smoothstep(0, 0.2, sceneT - tHit) * saturate(thick / 0.06);
                return half4(col * fade, fade);
            }
            ENDHLSL
        }
    }
}
