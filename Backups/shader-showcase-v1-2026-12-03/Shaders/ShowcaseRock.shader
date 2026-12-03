// The cave: black rock that exists only as lines. Light decides how thick the rock's own contour lines are drawn, and
// the water between a light and the rock draws a second set of lines: each pixel walks from the beads to itself,
// measures how many metres of water the light crossed, and shows equal amounts as a line. So the moving water projects
// its own topographic map on the walls.
Shader "Capstone/Showcase/Rock"
{
    Properties
    {
        _LineScale ("Rock Lines Per Metre", Float) = 2.4
        _Reach ("Light Reach (m)", Float) = 15
        _Project ("Projected Lines Per Metre Of Water", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _LineScale, _Reach, _Project;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
        V vert(A i)
        {
            V o;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "ShowcaseField.hlsl"
            TEXTURE2D(_ScLens); SAMPLER(sampler_linear_clamp);

            // Metres of water the light of bead b crossed on its way along d (ShowcaseLens).
            float Water(int b, float3 d)
            {
                float2 uv = clamp(ScToOct(d), 0.003, 0.997);
                return SAMPLE_TEXTURE2D_LOD(_ScLens, sampler_linear_clamp, float2((uv.x + b) / SC_BEADS, uv.y), 0).r;
            }

            // A line at every whole value of x, "width" of the spacing wide, at least a pixel soft.
            float Lines(float x, float width)
            {
                float w = fwidth(x);
                float d = abs(frac(x - 0.5) - 0.5);
                return (1 - smoothstep(width * 0.5, width * 0.5 + w * 1.2, d)) * saturate(1.5 - w * 2);
            }

            half4 frag(V i) : SV_Target
            {
                float3 p = i.positionWS, n = normalize(i.normalWS);
                half3 light = 0, drawn = 0;
                float water[SC_BEADS], reach[SC_BEADS];
                [unroll] for (int b = 0; b < SC_BEADS; b++)
                {
                    water[b] = 0;
                    float3 to = _ScBead[b].xyz - p;
                    float dist = length(to);
                    float facing = smoothstep(-0.3, 0.8, dot(n, to / max(dist, 0.01)));
                    float k = max(ScFalloff(dist, _Reach) * _ScBeadTint[b].a * facing - 0.002, 0);
                    reach[b] = k;
                    if (k > 0 && _ScShow.x > 0.5) water[b] = Water(b, -to);
                    // Water takes red first, so light that crossed a vessel arrives teal.
                    half3 through = exp(-water[b] * half3(0.5, 0.1, 0.06));
                    light += lerp(half3(1, 1, 1), _ScBeadTint[b].rgb, 0.5) * through * k;
                }
                [unroll] for (int c = 0; c < SC_BEADS; c++)
                {
                    float q = water[c] * _Project;
                    drawn += _ScBeadTint[c].rgb * Lines(q, min(fwidth(q) * 2.4, 0.16)) * smoothstep(0.1, 0.5, q) * sqrt(reach[c]) * 1.8;
                }
                half3 wave = ScWaves(p) * (0.35 + 0.65 * abs(n.y));
                light += wave * 0.8;
                half level = dot(light, half3(0.35, 0.45, 0.2));

                // Rock strata, bent by slow noise; the light level sets the line width. Fine lines only where it is bright.
                float bend = ScNoise(p * 0.35) * 2.2 + ScNoise(p * 1.1) * 0.35;
                float strata = (p.y * 0.9 + bend + wave.g * 0.06) * _LineScale;
                float wide = saturate(0.04 + level * 1.3) * 0.62;
                float ink = Lines(strata, wide);
                float fine = Lines(strata * 2 + 0.5, 0.14) * smoothstep(0.22, 0.6, level);
                half shown = 1 - exp(-level * 3.2);
                half3 tint = light / max(max(light.r, max(light.g, light.b)), 1e-3);
                half3 col = lerp(half3(1, 1, 1), tint, 0.4) * (ink * 0.6 + fine * 0.25 + 0.06) * shown;
                col += drawn + wave * 0.25 * ink;
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthOnly
            half4 depthOnly(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthNormals
            half4 depthNormals(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
