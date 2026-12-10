Shader "shader lab/final/ceiling mirror" {
    Properties {
        _rimColor ("rim color", Color) = (0.1, 0.8, 0.95, 1)
        _reflection ("reflection", Range(0, 1.5)) = 0.9
        _distortion ("distortion", Range(0, 0.2)) = 0.045
    }
    SubShader {
        Tags {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+50"
        }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _rimColor;
        float _reflection;
        float _distortion;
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
        ENDHLSL

        Pass {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Field.hlsl"

            // rendered by Mirror.cs
            TEXTURE2D(_mirrorTex);
            SAMPLER(sampler_mirrorTex);

            #define WAVE_HEIGHT 0.2

            // how far the lake hangs down here, its slope, and the light of the waves
            float lake_waves (float3 at, out float2 slope, out float3 crests) {
                float height = 0;
                slope = 0;
                crests = 0;
                for (int w = 0; w < WAVE_COUNT; w++) {
                    // skip the waves that start on the floor
                    if (_waves[w].y < at.y - 1 || _waveColors[w].a < 0.004) continue;

                    float2 fromCenter = at.xz - _waves[w].xz;
                    float dist = max(length(fromCenter), 0.05);
                    float x = dist - _waves[w].w;
                    float size = WAVE_HEIGHT * _waveColors[w].a * exp(-x * x * 0.35);
                    float up = cos(x * 3.6);

                    height += size * up;
                    slope += fromCenter / dist * size * (-3.6 * sin(x * 3.6) - 0.7 * x * up);

                    // lit on the sides that face the middle of the wave
                    float outward = -3.6 * sin(x * 3.6) - 0.7 * x * up;
                    float lit = 0.3 * smoothstep(0.2, 1, up) + 0.7 * saturate(outward / 3.6);
                    crests += _waveColors[w].rgb * _waveColors[w].a * exp(-x * x * 0.35) * lit;
                }
                return height;
            }

            float4 frag (Interpolators i) : SV_Target {
                float3 pos = i.worldPos;
                float2 screenUV = i.screenUV.xy / i.screenUV.w;
                float3 viewDirection = normalize(GetCameraPositionWS() - pos);

                // find where the view ray meets the waves
                float relief = saturate(_waveRelief) * _show.y;
                float height = 0;
                float2 realSlope = 0;
                float3 crests = 0;
                float3 surface = pos;
                if (relief > 0.001) {
                    // march through the layer the waves are in, a wave in front hides what is behind it
                    float3 camPos = GetCameraPositionWS();
                    float3 ray = -viewDirection;
                    float reach = WAVE_HEIGHT * 1.2 * _waveRelief;
                    float rise = max(ray.y, 0.02);
                    float from = max((pos.y - reach - camPos.y) / rise, 0);
                    float to = max((pos.y + reach - camPos.y) / rise, from);
                    float before = from;
                    float at = from;
                    bool hit = false;
                    for (int k = 0; k < 12; k++) {
                        at = lerp(from, to, (k + 1) / 12.0);
                        surface = camPos + ray * at;
                        height = lake_waves(surface, realSlope, crests) * _waveRelief;
                        if (surface.y >= pos.y - height) { hit = true; break; }
                        before = at;
                    }
                    // cut the last step in half a few times to get closer to the surface
                    if (hit) {
                        for (int j = 0; j < 4; j++) {
                            float mid = (before + at) * 0.5;
                            surface = camPos + ray * mid;
                            height = lake_waves(surface, realSlope, crests) * _waveRelief;
                            if (surface.y >= pos.y - height) at = mid;
                            else before = mid;
                        }
                    }
                    surface = camPos + ray * at;
                    height = lake_waves(surface, realSlope, crests) * _waveRelief;
                    realSlope *= _waveRelief;

                    // the mirror is looked up where the ray really ended
                    float4 screen = ComputeScreenPos(TransformWorldToHClip(surface));
                    screenUV = lerp(screenUV, screen.xy / screen.w, relief);
                }

                // flat lake: the rings only bend the reflection
                float2 slope = 0;
                float3 rings = 0;
                if (relief < 0.999) {
                    for (int w = 0; w < WAVE_COUNT; w++) {
                        // skip the waves that start on the floor
                        if (_waves[w].y < pos.y - 1) continue;

                        float2 fromCenter = pos.xz - _waves[w].xz;
                        float dist = length(fromCenter);
                        float x = dist - _waves[w].w;
                        float mask = exp(-x * x * 0.35) * _waveColors[w].a;
                        float ripple = cos(x * 3.6);

                        slope += fromCenter / max(dist, 0.05) * ripple * mask;
                        rings += _waveColors[w].rgb * smoothstep(0.86, 0.97, ripple) * mask;
                    }
                }
                slope = lerp(slope * _show.y * 0.6, -realSlope * 1.4, relief);
                rings *= 1 - relief;

                // small movement so it never looks like glass
                float t = _waterTime * 0.25;
                slope.x += (noise(float3(surface.xz * 0.6, t)) - 0.5) * 0.16;
                slope.y += (noise(float3(surface.zx * 0.6 + 7, t)) - 0.5) * 0.16;

                float2 offset = mul((float3x3)UNITY_MATRIX_V, float3(slope.x, 0, slope.y)).xy * _distortion;
                float3 reflection = SAMPLE_TEXTURE2D_LOD(_mirrorTex, sampler_mirrorTex, saturate(screenUV + offset), 0).rgb;

                // the lake faces down, and a wave tilts that
                float3 normal = normalize(float3(-realSlope.x, -1, -realSlope.y));
                float facing = lerp(saturate(abs(viewDirection.y)), saturate(dot(normal, viewDirection)), relief);
                float fresnel = lerp(1, 0.6, facing);
                // the hollows between two waves are turned away and darker
                float hollow = 1 - 0.4 * relief * saturate(-height / (WAVE_HEIGHT * 0.5));
                float3 color = reflection * _reflection * fresnel * hollow * float3(0.88, 0.97, 1) * _show.z;

                // bright edge where the stream and drops touch the lake
                float waterDist = abs(get_dist(pos));
                float rim = smoothstep(0.75, 0.45, waterDist) * 0.25 + smoothstep(0.14, 0.05, waterDist) * 0.7;
                color += _rimColor.rgb * rim;
                color += rings * 0.35 * _show.y;
                color += crests * 0.45 * relief;

                float tilt = saturate(length(realSlope) * 3) * relief;
                for (int b = 0; b < BEAD_COUNT; b++) {
                    float3 toBead = _beads[b].xyz - surface;
                    float beadDist = length(toBead);
                    color += _beadColors[b].rgb * light_falloff(distance(_beads[b].xyz, pos), 5) * 0.16;

                    // the beads glint on the sides of the waves
                    float3 halfDirection = normalize(toBead / max(beadDist, 0.01) + viewDirection);
                    float glint = pow(saturate(dot(normal, halfDirection)), 80);
                    color += _beadColors[b].rgb * glint * light_falloff(beadDist, 16) * tilt * 1.6;
                }

                return float4(color, 1.0);
            }
            ENDHLSL
        }

        // the water needs the depth of this
        Pass {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 frag (Interpolators i) : SV_Target {
                return i.vertex.z;
            }
            ENDHLSL
        }

        Pass {
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 frag (Interpolators i) : SV_Target {
                return float4(0, -1, 0, 0);
            }
            ENDHLSL
        }
    }
}
