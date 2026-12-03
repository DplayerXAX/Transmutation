Shader "Capstone/World/SkyCoreRock"
{
    // Outside of the sky island's cracked shell (Editor/SkyCoreCrack), drawn like the rest of the line world: flat grey
    // light steps, hatching in the dark and thin pale growth lines that leave the gashes. No colour of its own; only a
    // hair of the core's heat along the very rim. uv.x = metres to the nearest gash. Also used (no lines) for the quartz.
    Properties
    {
        _Color("Lit", Color) = (0.15, 0.155, 0.17, 1)
        _ShadowColor("Shadow", Color) = (0.004, 0.004, 0.006, 1)
        _Line("Line", Color) = (0.72, 0.74, 0.78, 1)
        _HatchColor("Hatch", Color) = (0.2, 0.2, 0.215, 1)
        _HatchScale("Hatch lines per metre", Float) = 1.1
        _HatchStrength("Hatch strength", Range(0, 1)) = 0.06
        [HDR] _Heat("Rim heat", Color) = (1.5, 0.22, 0.03, 1)
        _Lines("Growth lines", Range(0, 1)) = 1
        _Flat("Flat facets", Range(0, 1)) = 0
        _LineReach("Line reach", Float) = 14
        _Spacing("Line spacing", Float) = 1.9
        _FillDir("Fill light direction", Vector) = (-0.3, 1, 0.45, 0)
        _Fill("Fill light amount", Range(0, 1)) = 0.5
        _Core("Core position", Vector) = (0, 0, 0, 0)
        _CoreReach("Core light reach", Float) = 60
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _ShadowColor, _Line, _HatchColor, _Heat;
            float4 _FillDir, _Core;
            float _HatchScale, _HatchStrength, _Lines, _Flat, _LineReach, _Spacing, _Fill, _CoreReach;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Rock"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/World/LineWorldLighting.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            V Vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            float Hash(float3 c) { c = frac(c * 0.3183099 + 0.1); c *= 17.0; return frac(c.x * c.y * c.z * (c.x + c.y + c.z)); }
            float Noise(float3 p)
            {
                float3 f = floor(p), t = frac(p); t = t * t * (3 - 2 * t);
                return lerp(lerp(lerp(Hash(f), Hash(f + float3(1,0,0)), t.x), lerp(Hash(f + float3(0,1,0)), Hash(f + float3(1,1,0)), t.x), t.y),
                            lerp(lerp(Hash(f + float3(0,0,1)), Hash(f + float3(1,0,1)), t.x), lerp(Hash(f + float3(0,1,1)), Hash(f + float3(1,1,1)), t.x), t.y), t.z);
            }
            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 facet = normalize(cross(ddy(i.ws), ddx(i.ws)));
                facet *= sign(dot(facet, n) + 1e-5);
                n = normalize(lerp(n, facet, _Flat));
                float3 to = _Core.xyz - i.ws;
                float d = length(to);
                // Fill from the sky and the core's light, as flat steps.
                float light = (dot(n, normalize(_FillDir.xyz)) * 0.5 + 0.5) * _Fill
                    + saturate(dot(n, to / d)) * saturate(1 - d / _CoreReach) * 1.2;
                light = floor(saturate(light) * 3 + 0.5) / 3;
                half detail = LineWorldDetail(i.ws);
                half3 col = lerp(_ShadowColor.rgb, _Color.rgb, light);
                col = lerp(col, _HatchColor.rgb, LineWorldHatch(i.ws, light, _HatchScale, 1) * _HatchStrength * detail);
                float away = max(i.uv.x, 0);
                float s = (away + (Noise(i.ws * 0.16) - 0.5) * 5.0) / _Spacing;
                float fade = saturate(1 - away / _LineReach);
                float ln = LineWorldStripe(s, 1.2) * fade * lerp(0.25, 1, fade) * _Lines;
                col = lerp(col, _Line.rgb, ln);
                // The rim itself: one drawn edge, warmed by the core.
                float rim = (1 - smoothstep(fwidth(away) * 1.4, fwidth(away) * 2.4, away)) * _Lines * (1 - smoothstep(0.6, 0.9, away));
                col = lerp(col, lerp(_Line.rgb, _Heat.rgb, 0.9), rim);
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
