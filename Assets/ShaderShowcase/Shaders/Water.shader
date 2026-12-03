Shader "shader lab/final/water" {
    Properties {
        _shallowColor ("shallow color", Color) = (0.32, 0.98, 1, 1)
        _deepColor ("deep color", Color) = (0, 0.34, 0.48, 1)
        [HDR] _rimColor ("rim color", Color) = (0.25, 1.6, 2, 1)
        _depthRange ("depth range", Float) = 4
        _refraction ("refraction", Range(0, 0.1)) = 0.045
    }
    SubShader {
        Tags {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass {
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
            #include "Field.hlsl"

            #define MAX_STEPS 72
            #define MIRROR_STEPS 36
            #define MIN_DIST 0.012

            CBUFFER_START(UnityPerMaterial)
            float4 _shallowColor;
            float4 _deepColor;
            float4 _rimColor;
            float _depthRange;
            float _refraction;
            CBUFFER_END

            struct MeshData {
                float4 vertex : POSITION;
            };

            struct Interpolators {
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 screenUV : TEXCOORD1;
            };

            Interpolators vert (MeshData v) {
                Interpolators o;
                o.worldPos = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.worldPos);
                o.screenUV = ComputeScreenPos(o.vertex);
                return o;
            }

            // where the ray enters and leaves the cube, x = near, y = far
            float2 box_hit (float3 camPos, float3 rayDir) {
                float3 pos = TransformWorldToObject(camPos);
                float3 dir = mul((float3x3)GetWorldToObjectMatrix(), rayDir);
                float3 a = (-0.5 - pos) / dir;
                float3 b = (0.5 - pos) / dir;
                float3 near3 = min(a, b);
                float3 far3 = max(a, b);
                return float2(max(max(near3.x, near3.y), near3.z), min(min(far3.x, far3.y), far3.z));
            }

            // first and last point of the ray that can touch any water
            float2 group_hit (float3 camPos, float3 rayDir) {
                float2 hit = float2(10000, -1);
                for (int g = 0; g < (int)_groupCount; g++) {
                    float3 toCam = camPos - _groupSphere[g].xyz;
                    float r = _groupSphere[g].w + 0.25;
                    float m = dot(toCam, rayDir);
                    float h = m * m - dot(toCam, toCam) + r * r;
                    if (h <= 0) continue;

                    h = sqrt(h);
                    if (h - m > 0) {
                        hit.x = min(hit.x, -m - h);
                        hit.y = max(hit.y, h - m);
                    }
                }
                return hit;
            }

            float3 get_normal (float3 pos) {
                float2 e = float2(0.03, -0.03);
                return normalize(
                    e.xyy * get_dist(pos + e.xyy) +
                    e.yyx * get_dist(pos + e.yyx) +
                    e.yxy * get_dist(pos + e.yxy) +
                    e.xxx * get_dist(pos + e.xxx)
                );
            }

            // returns -1 if it hits nothing
            float ray_march (float3 rayOrigin, float3 rayDir, float start, float end, int steps) {
                float marchDist = start;
                for (int i = 0; i < steps; i++) {
                    if (marchDist >= end) break;
                    float distToSurf = get_dist(rayOrigin + rayDir * marchDist);
                    if (distToSurf < MIN_DIST) return marchDist;
                    marchDist += max(distToSurf * 0.9, 0.02);
                }
                return -1;
            }

            // keeps going inside the water until it gets out
            float march_out (float3 rayOrigin, float3 rayDir, float start, float sceneDist) {
                float inDist = start;
                float outDist = start;
                bool found = false;
                for (int i = 0; i < 14; i++) {
                    inDist = outDist;
                    outDist += max(-get_dist(rayOrigin + rayDir * outDist), 0.22);
                    if (outDist > sceneDist) return sceneDist;
                    if (get_dist(rayOrigin + rayDir * outDist) > 0.02) {
                        found = true;
                        break;
                    }
                }

                // cut the last step in half a few times to get closer to the surface
                if (found) {
                    for (int j = 0; j < 4; j++) {
                        float mid = (inDist + outDist) * 0.5;
                        if (get_dist(rayOrigin + rayDir * mid) < 0) inDist = mid;
                        else outDist = mid;
                    }
                }
                return outDist;
            }

            // integral of 1 / distance^2 along the ray
            float glow_along_ray (float3 rayOrigin, float3 rayDir, float start, float end, float3 lightPos) {
                float3 q = rayOrigin - lightPos;
                float m = dot(rayDir, q);
                float h = sqrt(max(dot(q, q) - m * m, 0.06));
                return (atan((end + m) / h) - atan((start + m) / h)) / h;
            }

            float4 frag (Interpolators i) : SV_Target {
                float3 camPos = GetCameraPositionWS();
                float3 rayDir = normalize(i.worldPos - camPos);
                float2 screenUV = i.screenUV.xy / i.screenUV.w;
                bool mirror = _mirrorPass > 0.5;
                float toon = saturate(_show.w);

                float2 box = box_hit(camPos, rayDir);
                float start = max(box.x, 0);
                float end = box.y;

                // cull is off, so only keep the back of the cube
                if (dot(i.worldPos - camPos, rayDir) < (start + end) * 0.5) discard;

                // no depth texture in the mirror
                float sceneDist = 10000;
                if (!mirror) {
                    float depth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    sceneDist = depth / max(dot(rayDir, -UNITY_MATRIX_V[2].xyz), 0.05);
                }
                end = min(end, sceneDist);

                float2 groups = group_hit(camPos, rayDir);
                start = max(start, groups.x);
                end = min(end, groups.y);
                if (end <= start) discard;

                bool inside = start <= 0 && get_dist(camPos) < 0;
                float d = inside ? 0 : ray_march(camPos, rayDir, start, end, mirror ? MIRROR_STEPS : MAX_STEPS);
                if (d < 0) discard;

                float outDist = march_out(camPos, rayDir, d, sceneDist);
                float thickness = max(outDist - d, 0);
                float3 pos = camPos + rayDir * d;
                float3 normal = inside ? -rayDir : get_normal(pos);

                // refraction
                float3 background = 0;
                if (!mirror) {
                    float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, normal);
                    float2 offset = viewNormal.xy * _refraction * saturate(thickness);
                    if (inside) offset *= 0.2;
                    background = SampleSceneColor(screenUV - offset);
                }

                float3 glow = 0;
                float3 surfaceLight = 0;
                float3 lightDirection = float3(0, 1, 0);
                float strongest = 0;

                for (int b = 0; b < BEAD_COUNT; b++) {
                    float3 beadColor = _beadColors[b].rgb;
                    float3 toBead = _beads[b].xyz - pos;
                    float falloff = light_falloff(length(toBead), 12);

                    glow += beadColor * glow_along_ray(camPos, rayDir, d, outDist, _beads[b].xyz);
                    surfaceLight += beadColor * falloff;

                    // the highlight comes from the strongest bead
                    if (falloff > strongest && dot(normal, toBead) > 0) {
                        strongest = falloff;
                        lightDirection = toBead / max(length(toBead), 0.01);
                    }
                }
                surfaceLight += wave_light(pos) * 0.6;
                float lit = 0.14 + saturate(dot(surfaceLight, float3(0.4, 0.4, 0.2)) * 1.6);

                // posterize the glow
                glow *= 0.35;
                glow = lerp(glow, floor(glow * 4 + 0.35) / 4, toon * 0.75);

                // water color
                float depthBand = floor(saturate(thickness / _depthRange) * 2) / 2;
                float3 toonColor = lerp(background * _shallowColor.rgb, _deepColor.rgb * lit, depthBand * 0.6 + 0.12);
                float3 clearColor = background * exp(-thickness * float3(0.3, 0.06, 0.05)) + _deepColor.rgb * lit * 0.06;
                float3 color = lerp(clearColor, toonColor, toon);
                color += glow * lerp(_shallowColor.rgb, 1, 0.45);

                // rim and highlight
                if (!inside) {
                    float fresnel = pow(1 - saturate(dot(normal, -rayDir)), 3);
                    float toonRim = step(0.5, fresnel) * 0.5 + fresnel * 0.15;
                    color += _rimColor.rgb * lit * lerp(fresnel * 0.12, toonRim, toon);

                    float3 halfDirection = normalize(-rayDir + normalize(lightDirection + float3(0.1, 0.6, 0.1)));
                    float specular = dot(normal, halfDirection);
                    float softSpecular = smoothstep(0.95, 1, specular) * 0.4;
                    float toonSpecular = step(0.986, specular) * 0.95;
                    color += lerp(softSpecular, toonSpecular, toon) * saturate(lit * 1.5);
                }

                // soft where it touches rock and where it is thin
                float fade = inside ? 1 : smoothstep(0, 0.2, sceneDist - d) * saturate(thickness / 0.06);
                return float4(color * fade, fade);
            }
            ENDHLSL
        }
    }
}
