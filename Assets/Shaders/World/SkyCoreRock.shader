Shader "Capstone/World/SkyCoreRock"
{
    // Outside of the sky island's cracked shell (Editor/SkyCoreCrack): large quiet dark faces, the underground's lines
    // gathered round the gashes and dissolving away from them, one orange-ember-plum-violet ramp led by the core.
    // uv.x = metres to the nearest gash, uv.y = 1 on small side crystals (no lines). _Lines 0 = the quartz.
    Properties
    {
        _Color("Lit", Color) = (0.034, 0.029, 0.05, 1)
        _ShadowColor("Shadow", Color) = (0.003, 0.0025, 0.007, 1)
        [HDR] _Hot("Line at the core", Color) = (1.5, 0.36, 0.06, 1)
        _Ember("Ember line", Color) = (0.62, 0.1, 0.06, 1)
        _Plum("Plum line", Color) = (0.26, 0.065, 0.2, 1)
        _Cool("Far line", Color) = (0.13, 0.095, 0.32, 1)
        _Core("Core position", Vector) = (0, 0, 0, 0)
        _Spacing("Heavy ring spacing", Float) = 5
        _Rays("Rays", Float) = 40
        _Lines("Lines", Range(0, 1)) = 1
        _Flat("Flat facets", Range(0, 1)) = 0
        _Warm("Core light on faces", Range(0, 1)) = 0.1
        _WarmReach("Core light reach", Float) = 48
        _Reach("How far lines run from a gash", Float) = 6.5
        _FillDir("Fill light direction", Vector) = (-0.3, 0.8, 0.45, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _ShadowColor, _Hot, _Ember, _Plum, _Cool;
            float4 _Core, _FillDir;
            float _Spacing, _Rays, _Lines, _Flat, _Warm, _WarmReach, _Reach;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Rock"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Assets/Shaders/World/SkyCoreUnderLines.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            V Vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 facet = normalize(cross(ddy(i.ws), ddx(i.ws)));
                facet *= sign(dot(facet, n) + 1e-5);
                n = normalize(lerp(n, facet, _Flat));
                float3 to = _Core.xyz - i.ws;
                float d = length(to);
                float fill = saturate(dot(n, normalize(_FillDir.xyz)) * 0.5 + 0.5);
                half3 col = lerp(_ShadowColor.rgb, _Color.rgb, fill * fill);
                // Core light: only faces that look at it.
                float lit = saturate(dot(n, to / d) * 0.8 + 0.2) * saturate(1 - d / _WarmReach);
                col += _Ember.rgb * lit * lit * _Warm * 2;
                float lines = _Lines * (1 - saturate(i.uv.y));
                float away = max(i.uv.x, 0);
                // Uneven reach: lines run far in some places and stop soon in others.
                float patchy = SkyNoise(i.ws * 0.07);
                float reach = _Reach * lerp(0.35, 1.7, patchy);
                float heat = exp(-away / max(reach, 0.5));
                half3 ink = SkyRamp(heat, _Hot.rgb, _Ember.rgb, _Plum.rgb, _Cool.rgb);
                float3 p = i.ws - _Core.xyz;
                float ring = SkyRings(p, _Spacing, smoothstep(0.25, 0.6, heat));
                float ray = SkyRays(p, _Rays) * smoothstep(0.04, 0.35, heat);
                float show = smoothstep(0.0, 0.12, heat) * lerp(0.5, 1, heat);
                half3 rockOnly = MixFog(col, i.fog);
                col = lerp(rockOnly, lerp(ink, MixFog(ink, i.fog), 0.5), max(ring, ray) * show * lines);
                // Rim: a drawn edge with a narrow bloom of the same light.
                float edge = (1 - smoothstep(fwidth(away) * 1.0, fwidth(away) * 2.0, away)) * (1 - smoothstep(0.5, 0.8, away));
                col = lerp(col, _Hot.rgb, edge * lines);
                col += _Ember.rgb * exp(-away * 1.1) * 0.28 * lines;
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
