Shader "shader lab/final/cave rock" {
    Properties {
        _lineScale ("rock lines per meter", Float) = 2.4
        _lightRange ("light range", Float) = 15
        _waterLines ("lines per meter of water", Float) = 3
    }
    SubShader {
        Tags {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float _lineScale;
        float _lightRange;
        float _waterLines;
        CBUFFER_END

        struct MeshData {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
        };

        struct Interpolators {
            float4 vertex : SV_POSITION;
            float3 worldPos : TEXCOORD0;
            float3 normal : TEXCOORD1;
        };

        Interpolators vert (MeshData v) {
            Interpolators o;
            o.worldPos = TransformObjectToWorld(v.vertex.xyz);
            o.vertex = TransformWorldToHClip(o.worldPos);
            o.normal = TransformObjectToWorldNormal(v.normal);
            return o;
        }
        ENDHLSL

        Pass {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Field.hlsl"

            TEXTURE2D(_waterMaps);
            SAMPLER(sampler_linear_clamp);

            float sample_water (int bead, float3 dir) {
                float2 uv = clamp(dir_to_oct(dir), 0.003, 0.997);
                uv.x = (uv.x + bead) / BEAD_COUNT;
                return SAMPLE_TEXTURE2D_LOD(_waterMaps, sampler_linear_clamp, uv, 0).r;
            }

            // draws a line every time x reaches a whole number
            float contour (float x, float width) {
                float pixel = fwidth(x);
                float d = abs(frac(x - 0.5) - 0.5);
                float l = 1 - smoothstep(width * 0.5, width * 0.5 + pixel * 1.2, d);

                // fade out when lines get too close together
                return l * saturate(1.5 - pixel * 2);
            }

            float4 frag (Interpolators i) : SV_Target {
                float3 pos = i.worldPos;
                float3 normal = normalize(i.normal);
                float3 light = 0;
                float3 waterLines = 0;
                float water[BEAD_COUNT];
                float strength[BEAD_COUNT];

                [unroll] for (int b = 0; b < BEAD_COUNT; b++) {
                    float3 toBead = _beads[b].xyz - pos;
                    float dist = length(toBead);
                    float facing = smoothstep(-0.3, 0.8, dot(normal, toBead / max(dist, 0.01)));

                    strength[b] = max(light_falloff(dist, _lightRange) * facing - 0.002, 0);
                    water[b] = strength[b] > 0 ? sample_water(b, -toBead) * _show.x : 0;

                    // water absorbs red first
                    float3 absorb = exp(-water[b] * float3(0.5, 0.1, 0.06));
                    light += lerp(1, _beadColors[b].rgb, 0.5) * absorb * strength[b];
                }

                // fwidth can't be inside the if above, so the lines get their own loop
                [unroll] for (int c = 0; c < BEAD_COUNT; c++) {
                    float x = water[c] * _waterLines;
                    float l = contour(x, min(fwidth(x) * 2.4, 0.16)) * smoothstep(0.1, 0.5, x);
                    waterLines += _beadColors[c].rgb * l * sqrt(strength[c]) * 1.8;
                }

                float3 wave = wave_light(pos) * (0.35 + 0.65 * abs(normal.y));
                light += wave * 0.8;
                float brightness = dot(light, float3(0.35, 0.45, 0.2));

                // ink lines, more light = thicker
                float bend = noise(pos * 0.35) * 2.2 + noise(pos * 1.1) * 0.35;
                float height = (pos.y * 0.9 + bend + wave.g * 0.06) * _lineScale;
                float ink = contour(height, saturate(0.04 + brightness * 1.3) * 0.62);
                float thinInk = contour(height * 2 + 0.5, 0.14) * smoothstep(0.22, 0.6, brightness);

                float visible = 1 - exp(-brightness * 3.2);
                float3 tint = light / max(max(light.r, max(light.g, light.b)), 0.001);

                float3 color = lerp(1, tint, 0.4) * (ink * 0.6 + thinInk * 0.25 + 0.06) * visible;
                color += waterLines;
                color += wave * ink * 0.25;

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
                return float4(normalize(i.normal), 0);
            }
            ENDHLSL
        }
    }
}
