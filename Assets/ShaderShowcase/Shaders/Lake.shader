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

            float4 frag (Interpolators i) : SV_Target {
                float3 pos = i.worldPos;
                float2 screenUV = i.screenUV.xy / i.screenUV.w;
                float3 viewDirection = normalize(GetCameraPositionWS() - pos);
                float2 slope = 0;
                float3 rings = 0;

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
                slope *= _show.y * 0.6;

                // small movement so it never looks like glass
                float t = _showTime * 0.25;
                slope.x += (noise(float3(pos.xz * 0.6, t)) - 0.5) * 0.16;
                slope.y += (noise(float3(pos.zx * 0.6 + 7, t)) - 0.5) * 0.16;

                float2 offset = mul((float3x3)UNITY_MATRIX_V, float3(slope.x, 0, slope.y)).xy * _distortion;
                float3 reflection = SAMPLE_TEXTURE2D_LOD(_mirrorTex, sampler_mirrorTex, saturate(screenUV + offset), 0).rgb;
                float fresnel = lerp(1, 0.6, saturate(abs(viewDirection.y)));

                float3 color = reflection * _reflection * fresnel * float3(0.88, 0.97, 1) * _show.z;

                // bright edge where the stream and drops touch the lake
                float waterDist = abs(get_dist(pos));
                float rim = smoothstep(0.75, 0.45, waterDist) * 0.25 + smoothstep(0.14, 0.05, waterDist) * 0.7;
                color += _rimColor.rgb * rim;

                color += rings * 0.35 * _show.y;

                for (int b = 0; b < BEAD_COUNT; b++) {
                    color += _beadColors[b].rgb * light_falloff(distance(_beads[b].xyz, pos), 5) * 0.16;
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
