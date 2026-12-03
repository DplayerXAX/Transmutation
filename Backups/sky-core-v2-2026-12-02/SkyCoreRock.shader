Shader "Capstone/World/SkyCoreRock"
{
    // Outside of the sky island's cracked shell (Editor/SkyCoreCrack): the inner-world rock tone without its jagged
    // terrain lines. Smooth growth lines leave the gashes, orange at the rim, then cool, gone by _LineReach metres.
    // uv.x = metres to the nearest gash.
    Properties
    {
        _Color("Lit", Color) = (0.06, 0.056, 0.1, 1)
        _ShadowColor("Shadow", Color) = (0.006, 0.006, 0.014, 1)
        _Line("Cool line", Color) = (0.16, 0.17, 0.25, 1)
        [HDR] _Heat("Core light", Color) = (1.5, 0.22, 0.03, 1)
        _WarmReach("Warm reach", Float) = 1.6
        _LineReach("Line reach", Float) = 11
        _Spacing("Line spacing", Float) = 2.6
        _FillDir("Fill light direction", Vector) = (-0.3, 1, 0.45, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _ShadowColor, _Line, _Heat;
            float4 _FillDir;
            float _WarmReach, _LineReach, _Spacing;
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
                float fill = saturate(dot(n, normalize(_FillDir.xyz)) * 0.5 + 0.5);
                half3 rock = lerp(_ShadowColor.rgb, _Color.rgb, fill);
                float away = max(i.uv.x, 0);
                float warm = exp(-away / _WarmReach);
                float s = (away + (Noise(i.ws * 0.16) - 0.5) * 5.0) / _Spacing, w = fwidth(s);
                float ln = (1 - smoothstep(0.03, 0.03 + w, abs(frac(s) - 0.5))) * saturate(1.4 - w * 1.5);
                ln *= saturate(1 - away / _LineReach);
                half3 col = lerp(rock, lerp(_Line.rgb, _Heat.rgb * 0.75, saturate(warm * 1.3)), ln * 0.7);
                col = MixFog(col, i.fog);
                return half4(col + _Heat.rgb * warm * warm * 0.1, 1);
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
