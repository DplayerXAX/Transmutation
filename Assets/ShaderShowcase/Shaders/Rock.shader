Shader "shader lab/final/cave rock" {
    Properties {
        _lineScale ("lines per meter", Float) = 2.4
        _lightRange ("light range", Float) = 15
        _waterLines ("water lines per meter", Float) = 3
        _lineIndex ("thick line every", Float) = 4
        _lineMaxWidth ("thick line width", Range(0.1, 0.62)) = 0.36
        _linePixels ("pen width", Range(0.002, 0.03)) = 0.008
        _rockBright ("line brightness", Range(0.2, 1)) = 0.55
        _rockBase ("rock brightness", Range(0, 0.12)) = 0
        _rakedFloor ("raked sand", Range(0, 1)) = 1
        _rakedKnead ("sand push", Range(0, 1)) = 0
        _rakedRelief ("ridge height", Range(0, 0.3)) = 0.09
        _rakedRough ("ridge unevenness", Range(0, 1)) = 0.6
        _rakedShade ("ridge shading", Range(0, 1)) = 0.45
        _pillarCalm ("even pillar lines", Range(0, 1)) = 0.85
        _kneadPush ("push", Range(0, 2)) = 0.9
        _kneadFocus ("squeeze focus", Range(0.05, 3)) = 0.9
        _kneadGlow ("squeeze glow", Range(0, 5)) = 2
    }
    SubShader {
        Tags {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Field.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float _lineScale;
        float _lightRange;
        float _waterLines;
        float _lineIndex;
        float _lineMaxWidth;
        float _linePixels;
        float _rockBright;
        float _rockBase;
        float _rakedFloor;
        float _rakedKnead;
        float _pillarCalm;
        float _rakedRelief;
        float _rakedRough;
        float _rakedShade;
        float _kneadPush;
        float _kneadFocus;
        float _kneadGlow;
        CBUFFER_END

        float _knead; // 1 = the water moves the rock lines, 0 = it draws its own

        struct MeshData {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0; // x = 1 on the sand mesh
        };

        struct Interpolators {
            float4 vertex : SV_POSITION;
            float3 worldPos : TEXCOORD0;
            float3 normal : TEXCOORD1;
        };

        // x, radius, z of each pillar
        static const float3 PILLARS[5] = {
            float3(-9.5, 1.1, -9), float3(9.5, 1.2, -8), float3(13, 1, 5), float3(-13.8, 0.9, -1.5), float3(3, 0.9, 14)
        };

        float4 _ringEye;                 // xyz = viewpoint of the painted rings, w = 1 when on
        float4 _ringCentres[BEAD_COUNT]; // the floor under each bead

        #define GLOW_COUNT 4
        float4 _glows[GLOW_COUNT];      // creatures that glow, w = how far the glow reaches
        float4 _glowColors[GLOW_COUNT]; // a = strength

        // raked sand: rings round every pillar and under every bead, straight lines between
        // xyz = slope, w = how many lines from the middle
        float4 raked (float3 pos) {
            [unroll] for (int k = 0; k < 5; k++) {
                float2 from = pos.xz - PILLARS[k].xz;
                float far = length(from);
                float lines = (far - PILLARS[k].y - 0.8) * _lineScale;
                if (lines < 8.35) return float4(from.x / max(far, 0.001) * _lineScale, 0, from.y / max(far, 0.001) * _lineScale, lines);
            }
            // under the beads, counted from half a line so the middle is a dot
            if (_ringEye.w < 0.5) {
                [unroll] for (int b = 0; b < BEAD_COUNT; b++) {
                    float2 from = pos.xz - _beads[b].xz;
                    float far = length(from);
                    float lines = far * _lineScale + 0.5;
                    if (lines < 8.35) return float4(from.x / max(far, 0.001) * _lineScale, 0, from.y / max(far, 0.001) * _lineScale, lines);
                }
            }

            float fromMiddle = length(pos.xz);
            float toWall = 15.5 - fromMiddle;
            if (toWall * _lineScale < 4.35) return float4(-pos.x / max(fromMiddle, 0.001), 0, -pos.z / max(fromMiddle, 0.001), toWall) * _lineScale;

            return float4(0.6, 0, 0.8, pos.x * 0.6 + pos.z * 0.8) * _lineScale;
        }

        // how high the sand is at this many lines from a middle, 0 to 1: round crests, sharp furrows
        // every ridge is a little different and they are worn flat in patches. slope = change per line
        float ridge (float lines, float3 pos, out float slope) {
            float f = cos(lines * 3.1416);
            float each = frac(sin(floor(lines + 0.5) * 12.9898) * 43758.5453);
            float size = lerp(1, 0.55 + 0.6 * each, _rakedRough);
            size *= lerp(1, 0.75 + 0.5 * noise(float3(pos.xz * 0.9, 3)), _rakedRough);
            size *= lerp(1, 0.25 + 0.75 * smoothstep(0.15, 0.6, noise(float3(pos.xz * 0.22, 9))), _rakedRough);
            slope = -3.1416 * sin(lines * 3.1416) * sign(f) * size;
            return abs(f) * size;
        }

        Interpolators vert (MeshData v) {
            Interpolators o;
            o.worldPos = TransformObjectToWorld(v.vertex.xyz);

            // raise the sand mesh into ridges, a crest on every line
            if (v.uv.x > 0.5 && _ringEye.w < 0.5) {
                float unused;
                o.worldPos.y += _rakedRelief * ridge(raked(o.worldPos).w, o.worldPos, unused) * saturate(_knead) * _rakedFloor;
            }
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

            // bicubic version, the slope of the plain one jumps at every pixel of the map
            float sample_water_soft (int bead, float3 dir) {
                float size = 256;
                float2 st = dir_to_oct(dir) * size - 0.5;
                float2 cell = floor(st);
                float2 f = st - cell;
                float2 w0 = (1 - f) * (1 - f) * (1 - f) / 6;
                float2 w1 = (4 - 6 * f * f + 3 * f * f * f) / 6;
                float2 w3 = f * f * f / 6;
                float2 w2 = 1 - w0 - w1 - w3;
                float2 g0 = w0 + w1;
                float2 g1 = w2 + w3;

                // stay inside this bead's square
                float2 p0 = clamp((cell + w1 / g0 - 0.5) / size, 0.5 / size, 1 - 0.5 / size);
                float2 p1 = clamp((cell + w3 / g1 + 1.5) / size, 0.5 / size, 1 - 0.5 / size);
                p0.x = (p0.x + bead) / BEAD_COUNT;
                p1.x = (p1.x + bead) / BEAD_COUNT;

                float a = SAMPLE_TEXTURE2D_LOD(_waterMaps, sampler_linear_clamp, float2(p0.x, p0.y), 0).r;
                float b = SAMPLE_TEXTURE2D_LOD(_waterMaps, sampler_linear_clamp, float2(p1.x, p0.y), 0).r;
                float c = SAMPLE_TEXTURE2D_LOD(_waterMaps, sampler_linear_clamp, float2(p0.x, p1.y), 0).r;
                float d = SAMPLE_TEXTURE2D_LOD(_waterMaps, sampler_linear_clamp, float2(p1.x, p1.y), 0).r;
                return g0.y * (g0.x * a + g1.x * b) + g1.y * (g0.x * c + g1.x * d);
            }

            // draws a line every time x reaches a whole number
            float contour (float x, float width) {
                float pixel = fwidth(x);
                float d = abs(frac(x - 0.5) - 0.5);
                float l = 1 - smoothstep(width * 0.5, width * 0.5 + pixel * 1.2, d);

                // fade out when lines get too close together
                return l * saturate(1.5 - pixel * 2);
            }

            // same line, when the change of x per pixel is already known
            float line_at (float x, float width, float pixel) {
                float d = abs(frac(x - 0.5) - 0.5);
                float l = 1 - smoothstep(width * 0.5, width * 0.5 + pixel * 1.2, d);
                return l * saturate(1.5 - pixel * 2);
            }

            // noise from Field.hlsl, xyz = slope, w = value
            float4 noise_slope (float3 p) {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float3 du = 6.0 * f * (1.0 - f);

                float r000 = rand(i), r100 = rand(i + float3(1, 0, 0));
                float r010 = rand(i + float3(0, 1, 0)), r110 = rand(i + float3(1, 1, 0));
                float r001 = rand(i + float3(0, 0, 1)), r101 = rand(i + float3(1, 0, 1));
                float r011 = rand(i + float3(0, 1, 1)), r111 = rand(i + float3(1, 1, 1));

                float a = lerp(r000, r100, u.x);
                float b = lerp(r010, r110, u.x);
                float c = lerp(r001, r101, u.x);
                float d = lerp(r011, r111, u.x);
                float ab = lerp(a, b, u.y);
                float cd = lerp(c, d, u.y);

                float3 slope;
                slope.x = du.x * lerp(lerp(r100 - r000, r110 - r010, u.y), lerp(r101 - r001, r111 - r011, u.y), u.z);
                slope.y = du.y * lerp(b - a, d - c, u.z);
                slope.z = du.z * (cd - ab);
                return float4(slope, lerp(ab, cd, u.z));
            }

            // anamorphic rings: circles from one viewpoint, painted on whatever rock is behind them
            // xyz = slope, w = how many lines from the middle (1000 = no ring)
            float4 anamorphic (float3 pos, float3 normal) {
                float3 fromEye = pos - _ringEye.xyz;
                // paint only reaches rock that faces the viewpoint
                if (_ringEye.w < 0.5 || dot(normal, fromEye) > -0.03 * length(fromEye)) return float4(0, 0, 0, 1000);

                [unroll] for (int c = 0; c < BEAD_COUNT; c++) {
                    float3 axis = _ringCentres[c].xyz - _ringEye.xyz;
                    float depth = length(axis);
                    axis /= max(depth, 0.001);
                    float along = dot(fromEye, axis);
                    if (along > 0.05) {
                        float3 side = fromEye - axis * along;
                        float off = length(side);
                        // counted from half a line, so the very middle is a dot and not a line
                        float lines = depth * off / along * _lineScale + 0.5;
                        if (lines < 8.35)
                            return float4(depth * (side / max(off, 0.0001) / along - axis * (off / (along * along))) * _lineScale, lines);
                    }
                }
                return float4(0, 0, 0, 1000);
            }

            // 1 at a pillar, 0 from 3 m away
            float by_pillar (float3 pos) {
                float nearest = 1000;
                [unroll] for (int k = 0; k < 5; k++) nearest = min(nearest, length(pos.xz - PILLARS[k].xz) - PILLARS[k].y);
                return 1 - smoothstep(1.3, 3, nearest);
            }

            float4 frag (Interpolators i) : SV_Target {
                float3 pos = i.worldPos;
                float3 normal = normalize(i.normal);
                float3 light = 0;
                float3 lightFrom = 0; // where most of the light comes from
                float3 waterLines = 0;
                float water[BEAD_COUNT];
                float strength[BEAD_COUNT];
                float knead = saturate(_knead);

                // how hard the water pushes the lines here
                float push = 0;
                float3 pushLight = 0;

                // two directions along the rock, slopes are measured along these
                float3 tangentA = normalize(cross(normal, abs(normal.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 tangentB = cross(normal, tangentA);
                float2 pushSlope = 0;

                [unroll] for (int b = 0; b < BEAD_COUNT; b++) {
                    float3 toBead = _beads[b].xyz - pos;
                    float dist = length(toBead);
                    float facing = smoothstep(-0.3, 0.8, dot(normal, toBead / max(dist, 0.01)));

                    strength[b] = max(light_falloff(dist, _lightRange) * facing - 0.002, 0);
                    water[b] = 0;
                    float2 waterSlope = 0;
                    if (strength[b] > 0) {
                        if (knead > 0.001) {
                            water[b] = sample_water_soft(b, -toBead) * _show.x;

                            // two more looks at the map, a little to the side along the rock
                            float side = dist * 0.02;
                            float here = sample_water(b, -toBead);
                            waterSlope.x = sample_water(b, tangentA * side - toBead) - here;
                            waterSlope.y = sample_water(b, tangentB * side - toBead) - here;
                            waterSlope *= _show.x / max(side, 0.001);
                        }
                        else water[b] = sample_water(b, -toBead) * _show.x;
                    }

                    // water absorbs red first
                    float3 absorb = exp(-water[b] * float3(0.5, 0.1, 0.06));
                    light += lerp(1, _beadColors[b].rgb, 0.5) * absorb * strength[b];
                    lightFrom += toBead / max(dist, 0.01) * strength[b];

                    float reach = water[b] * smoothstep(0, 0.1, strength[b]);
                    push += reach;
                    pushSlope += waterSlope * smoothstep(0, 0.1, strength[b]);
                    pushLight += _beadColors[b].rgb * reach * sqrt(strength[b]);
                }

                // the glow of creatures, no water in between
                [unroll] for (int g = 0; g < GLOW_COUNT; g++) {
                    float3 toGlow = _glows[g].xyz - pos;
                    float glowDist = length(toGlow);
                    float glowFacing = smoothstep(-0.3, 0.8, dot(normal, toGlow / max(glowDist, 0.01)));
                    float glow = light_falloff(glowDist, max(_glows[g].w, 0.01)) * glowFacing * _glowColors[g].a;
                    light += _glowColors[g].rgb * glow;
                    lightFrom += toGlow / max(glowDist, 0.01) * glow;
                }

                // fwidth can't be inside the if above, so the lines get their own loop
                [unroll] for (int c = 0; c < BEAD_COUNT; c++) {
                    float x = water[c] * _waterLines;
                    float l = contour(x, min(fwidth(x) * 2.4, 0.16)) * smoothstep(0.1, 0.5, x);
                    waterLines += _beadColors[c].rgb * l * sqrt(strength[c]) * 1.8 * (1 - knead);
                }

                float3 wave = wave_light(pos) * (0.35 + 0.65 * abs(normal.y));
                light += wave * 0.8;
                float brightness = dot(light, float3(0.35, 0.45, 0.2));

                // ink lines, more light = thicker
                float4 bendA = noise_slope(pos * 0.35);
                float4 bendB = noise_slope(pos * 1.1);
                // lines on the pillars stay even
                float wobble = 1 - by_pillar(pos) * _pillarCalm * knead;
                float bend = (bendA.w * 2.2 + bendB.w * 0.35) * wobble;
                float calmHeight = (pos.y * 0.9 + bend + wave.g * 0.06) * _lineScale;
                float3 calmSlope = (float3(0, 0.9, 0) + (bendA.xyz * (0.35 * 2.2) + bendB.xyz * (1.1 * 0.35)) * wobble) * _lineScale;
                float2 calmAlong = float2(dot(calmSlope, tangentA), dot(calmSlope, tangentB));

                // flat rock is sand
                float lying = smoothstep(0.26, 0.4, normal.y);
                float sand = lying * knead * _rakedFloor;
                if (sand > 0.001) {
                    float4 furrows = raked(pos);
                    calmHeight = lerp(calmHeight, furrows.w + wave.g * 0.06 * _lineScale, sand);
                    calmAlong = lerp(calmAlong, float2(dot(furrows.xyz, tangentA), dot(furrows.xyz, tangentB)), sand);
                }

                // the painted rings go over sand and rock
                float4 rings = anamorphic(pos, normal);
                if (rings.w < 8.35 && knead > 0.5) {
                    calmHeight = rings.w + wave.g * 0.06 * _lineScale;
                    calmAlong = float2(dot(rings.xyz, tangentA), dot(rings.xyz, tangentB));
                    sand = knead;
                    lying = 1;
                }

                // the water moves the lines, deep water less and less
                float shove = push / (1 + push * 0.3);
                float shoveRate = 1 / ((1 + push * 0.3) * (1 + push * 0.3));
                float pushScale = _kneadPush * _lineScale * knead * lerp(1, _rakedKnead, sand);
                float height = calmHeight + shove * pushScale;

                // lines per meter of rock here, with the push and without
                float2 along = calmAlong + pushSlope * shoveRate * pushScale;
                float linesPerMeter = length(along);

                // lines per pixel
                float3 toEye = GetCameraPositionWS() - pos;
                float eyeDist = length(toEye);
                toEye /= eyeDist;
                float3 across = (tangentA * along.x + tangentB * along.y) / max(linesPerMeter, 0.0001);
                float seen = max(length(across - toEye * dot(across, toEye)), 0.15);
                float linesPerPixel = linesPerMeter * eyeDist * 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * seen);

                // squeezed lines glow like a caustic
                float squeeze = (linesPerMeter - length(calmAlong)) / _lineScale;
                float focus = saturate(squeeze * _kneadFocus) * knead;
                // and where the push pulled the lines apart it is darker
                float spread = lerp(1, saturate(1 + squeeze * _kneadFocus), knead * 0.7);

                // old look: every line the same width
                float firstInk = contour(height, saturate(0.04 + brightness * 1.3) * 0.62);
                float firstThin = contour(height * 2 + 0.5, 0.14) * smoothstep(0.22, 0.6, brightness);

                // every n-th line is thick, more light shows finer lines
                float lit = saturate(brightness * 1.4);

                // a line is never wider than the pen
                float pen = linesPerPixel * _linePixels * _ScreenParams.y;
                float indexInk = line_at(height / _lineIndex, min(lerp(0.1, _lineMaxWidth, lit), pen * 1.7) / _lineIndex, linesPerPixel / _lineIndex);
                float betweenInk = line_at(height, min(lerp(0.06, 0.2, lit), pen), linesPerPixel);
                float fineInk = line_at(height * 2 + 0.5, min(0.12, pen * 1.4), linesPerPixel * 2) * smoothstep(0.22, 0.6, brightness);

                // lines closer than a few pixels fade to grey
                float apart = saturate(1.5 - linesPerPixel * 6);

                // light one side of each sand ridge
                float3 uphill = tangentA * along.x + tangentB * along.y;
                float ridgeSlope;
                ridge(height, pos, ridgeSlope);
                float tip = -ridgeSlope * _rakedRelief;
                float3 toLight = normalize(lightFrom + normal * 0.0001);
                float flank = (dot(normalize(normal + uphill * tip), toLight) - dot(normal, toLight)) * sand * apart;
                float flankLit = saturate(flank * 2.5);
                float flankDark = saturate(-flank * 2.5);
                float haze = (1 - apart) * lerp(0.06, 0.2, lit);
                indexInk *= saturate(1.5 - linesPerPixel / _lineIndex * 6);
                betweenInk *= apart;
                fineInk *= saturate(1.5 - linesPerPixel * 12);
                float mapInk = max(indexInk, betweenInk * 0.55) + haze * 0.55;

                // dark strip where sand meets rock
                float seam = lerp(1, smoothstep(0.6, 0.95, abs(lying * 2 - 1)), knead * _rakedFloor);
                mapInk *= seam;
                fineInk *= seam;

                float ink = lerp(firstInk, mapInk, knead);
                float lines = lerp(firstInk * 0.6 + firstThin * 0.25, (mapInk + fineInk * 0.3) * _rockBright, knead);

                float visible = 1 - exp(-brightness * 3.2);
                float3 tint = light / max(max(light.r, max(light.g, light.b)), 0.001);

                // lines in the water's light take the bead's color
                float3 pushTint = pushLight / max(max(pushLight.r, max(pushLight.g, pushLight.b)), 0.001);
                float soaked = saturate(push * 0.7) * knead;
                float3 lineTint = lerp(lerp(1, tint, 0.4), pushTint * 1.5, soaked * 0.85);

                lines = lines * (1 - 0.65 * flankDark) + flankLit * _rakedShade * _rockBright;
                float3 color = lineTint * (lines * spread + lerp(0.06, _rockBase, knead)) * visible;
                color += waterLines;
                // glow where the lines are squeezed
                color += pushLight / max(push, 0.001) * focus * _kneadGlow * (0.4 + 0.6 * ink);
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
