Shader "Capstone/World/SkyCoreWall"
{
    // Hollow inside of the sky island (Editor/SkyCoreCrack): dark rock that the core lights from within, with the
    // underground's rings and a few rays; warm and dense near the core, sinking into violet dark further off.
    // uv.x = metres below the rim.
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
        _Flat("Flat facets", Range(0, 1)) = 1
        _Warm("Core light on faces", Range(0, 1)) = 0.3
        _WarmReach("Core light reach", Float) = 24
        _Reach("Line warmth reach", Float) = 27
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
            Cull Off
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
                float3 n = normalize(cross(ddy(i.ws), ddx(i.ws)));
                if (dot(n, GetWorldSpaceViewDir(i.ws)) < 0) n = -n;
                float3 to = _Core.xyz - i.ws;
                float d = length(to);
                half3 col = _ShadowColor.rgb;
                float near = exp(-d * d / (_WarmReach * _WarmReach));
                float lit = near * (0.15 + 0.85 * saturate(dot(n, to / d)));
                col += _Ember.rgb * lit * _Warm;
                float heat = exp(-d * d / (_Reach * _Reach)) * 1.5 * lerp(0.75, 1.1, SkyNoise(i.ws * 0.09));
                half3 ink = SkyRamp(saturate(heat), _Hot.rgb, _Ember.rgb, _Plum.rgb, _Cool.rgb);
                float3 p = -to;
                float ring = SkyRings(p, _Spacing, smoothstep(0.2, 0.7, heat));
                float ray = SkyRays(p, _Rays) * smoothstep(0.15, 0.6, heat);
                float show = lerp(0.65, 1, saturate(heat)) * lerp(0.55, 1, SkyNoise(i.ws * 0.12 + 3.0));
                col = MixFog(col, i.fog);
                col = lerp(col, lerp(ink, MixFog(ink, i.fog), 0.5), max(ring, ray * 0.8) * show);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
