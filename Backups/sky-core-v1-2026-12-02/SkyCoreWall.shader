Shader "Capstone/World/SkyCoreWall"
{
    // Broken inside of the sky island's crack (Editor/SkyCoreCrack): black rock with agate growth lines that follow
    // the rim, taking the core crystal's colour near it. uv.x = metres below the rim.
    Properties
    {
        _Base("Rock", Color) = (0.012, 0.013, 0.018, 1)
        _Line("Growth line", Color) = (0.62, 0.65, 0.7, 1)
        [HDR] _Heat("Core light", Color) = (1.5, 0.22, 0.03, 1)
        _Core("Core position", Vector) = (0, 0, 0, 0)
        _Reach("Core light reach", Float) = 13
        _Spacing("Line spacing", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Base, _Line, _Heat;
            float4 _Core;
            float _Reach, _Spacing;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Wall"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o; }
            float Hash(float3 c) { c = frac(c * 0.3183099 + 0.1); c *= 17.0; return frac(c.x * c.y * c.z * (c.x + c.y + c.z)); }
            float Noise(float3 p)
            {
                float3 f = floor(p), t = frac(p); t = t * t * (3 - 2 * t);
                return lerp(lerp(lerp(Hash(f), Hash(f + float3(1,0,0)), t.x), lerp(Hash(f + float3(0,1,0)), Hash(f + float3(1,1,0)), t.x), t.y),
                            lerp(lerp(Hash(f + float3(0,0,1)), Hash(f + float3(1,0,1)), t.x), lerp(Hash(f + float3(0,1,1)), Hash(f + float3(1,1,1)), t.x), t.y), t.z);
            }
            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.ws), ddx(i.ws)));
                if (dot(n, GetWorldSpaceViewDir(i.ws)) < 0) n = -n;
                float3 to = _Core.xyz - i.ws;
                float d = length(to);
                float near = exp(-d * d / (_Reach * _Reach));
                float lit = near * (0.2 + 0.8 * saturate(dot(n, to / d)));
                float s = (i.uv.x + (Noise(i.ws * 0.3) - 0.5) * 3.0 + (Noise(i.ws * 1.1) - 0.5) * 0.7) / _Spacing;
                float id = floor(s), f = abs(frac(s) - 0.5), w = fwidth(s);
                float thick = 0.025 + 0.16 * pow(Hash(float3(id, 3, 7)), 3);
                float ln = (1 - smoothstep(thick, thick + w, f)) * saturate(1.4 - w * 1.5);
                // First band under the rim stays bright so the crack's outline reads from far away.
                float rim = 1 - smoothstep(0.22, 0.22 + fwidth(i.uv.x), i.uv.x);
                half3 col = _Base.rgb + _Heat.rgb * lit * 0.1;
                half3 ink = lerp(_Line.rgb * 0.22, _Heat.rgb, saturate(near * 1.5));
                col = lerp(col, ink, ln * 0.85);
                col = lerp(col, _Line.rgb, rim * 0.6);
                return half4(MixFog(col, i.fog), 1);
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
