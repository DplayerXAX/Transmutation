Shader "Capstone/World/SkyCoreWall"
{
    // Hollow inside of the sky island (Editor/SkyCoreCrack), underground style: near-black rock in flat steps with the
    // cyan and purple ray and ring lines (SkyCoreUnderLines); only the lines close to the core take its colour. uv.x = metres below the rim.
    Properties
    {
        _Base("Rock", Color) = (0.004, 0.004, 0.006, 1)
        _Line("Growth line", Color) = (0.62, 0.65, 0.7, 1)
        _LineA("Underground line", Color) = (0.2, 0.85, 0.95, 1)
        _LineB("Underground line sheen", Color) = (0.62, 0.3, 1, 1)
        _LineDim("Line brightness", Range(0, 1)) = 0.42
        _PolarScale("Polar scale", Float) = 0.02
        _RingFreq("Ring frequency", Float) = 125
        _Rays("Rays", Float) = 36
        [HDR] _Heat("Core light", Color) = (1.5, 0.22, 0.03, 1)
        _Core("Core position", Vector) = (0, 0, 0, 0)
        _Reach("Core light reach", Float) = 24
        _Spacing("Line spacing", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Base, _Line, _Heat, _LineA, _LineB;
            float4 _Core;
            float _Reach, _Spacing, _LineDim, _PolarScale, _RingFreq, _Rays;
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/World/LineWorldLighting.hlsl"
            #include "Assets/Shaders/World/SkyCoreUnderLines.hlsl"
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
                float s = (i.uv.x + (Noise(i.ws * 0.16) - 0.5) * 5.0) / _Spacing;
                // Flat grey steps from the core's light; every fourth line is heavier.
                float light = saturate(dot(n, to / d)) * near;
                light = floor(light * 3 + 0.5) / 3;
                half detail = LineWorldDetail(i.ws);
                half3 col = lerp(_Base.rgb, half3(0.05, 0.043, 0.09), light);
                col = lerp(col, half3(0.1, 0.08, 0.22), LineWorldHatch(i.ws, light, 1.1, 1) * 0.04 * detail);
                float2 under = UnderLines(i.ws - _Core.xyz, _PolarScale, _RingFreq, _Rays);
                // Heat only colours the ink close to the core, the rock itself stays dark.
                half3 ink = UnderColour(i.ws, n, _LineA.rgb, _LineB.rgb) * _LineDim;
                ink = lerp(ink, _Heat.rgb, smoothstep(0.3, 0.6, near));
                col = lerp(col, ink, max(under.x, under.y * 0.8));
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
