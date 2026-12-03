Shader "Capstone/World/SkyCoreCrystal"
{
    // The core crystal in the cracked underside of the sky island (Editor/SkyCoreCrack): an opaque faceted body with
    // inner fracture planes seen in parallax, lit from its own axis; the light drifts slowly along it (no heartbeat).
    Properties
    {
        [HDR] _Hot("Hot (axis)", Color) = (2.3, 0.95, 0.22, 1)
        [HDR] _Mid("Mid", Color) = (1.15, 0.11, 0.012, 1)
        _Deep("Deep", Color) = (0.2, 0.012, 0.012, 1)
        _Edge("Facet ink", Color) = (0.05, 0.004, 0.006, 1)
        _Radius("Light radius", Float) = 9.5
        _Cell("Inner plane size", Float) = 5
        _Drift("Light drift speed", Float) = 0.22
        _Breath("Light drift amount", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Hot, _Mid, _Deep, _Edge;
            float _Radius, _Cell, _Drift, _Breath;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Core"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            struct A { float4 p : POSITION; float3 bary : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 os : TEXCOORD0; float3 bary : TEXCOORD1; float fog : TEXCOORD2; };
            V Vert(A i) { V o; o.os = i.p.xyz; o.cs = TransformObjectToHClip(i.p.xyz); o.bary = i.bary; o.fog = ComputeFogFactor(o.cs.z); return o; }
            float Hash(float3 c) { c = frac(c * 0.3183099 + 0.1); c *= 17.0; return frac(c.x * c.y * c.z * (c.x + c.y + c.z)); }
            half4 Frag(V i) : SV_Target
            {
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 ray = normalize(i.os - eye);
                float3 n = normalize(cross(ddy(i.os), ddx(i.os)));
                if (dot(n, ray) > 0) n = -n;
                float3 inside = refract(ray, n, 1.0 / 1.55);
                // Inner fracture planes: crooked cells crossed by the bent ray.
                float3x3 turn = float3x3(0.36, 0.48, -0.8, -0.8, 0.6, 0, 0.48, 0.64, 0.6);
                float glow = 0, glint = 0, weight = 1;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float3 q = i.os + inside * (0.4 + k * 2.6);
                    float3 c = mul(turn, q) / (_Cell * float3(1, 1.9, 0.7));
                    c.x += c.y * 0.6;
                    float h = Hash(floor(c));
                    float3 shifted = q + (h - 0.5) * 2.4;
                    float axis = length(shifted.xz) / _Radius;
                    float along = 0.5 + 0.5 * sin(shifted.y * 0.11 - _Time.y * _Drift * 1.9 + h);
                    float light = exp(-axis * axis) * lerp(1 - _Breath, 1, along);
                    glow += light * weight * (0.5 + h);
                    glint += step(0.86, h) * weight * light;
                    weight *= 0.8;
                }
                glow = saturate(glow * 0.28);
                float facing = saturate(-dot(n, ray));
                // Flat tones instead of a glowing gradient, so it is drawn like the rest of the world's heat life.
                float tone = glow * lerp(0.55, 1.1, facing) * (0.8 + 0.4 * saturate(n.y * 0.5 + n.x * 0.3 + 0.4)) + glint * 0.03;
                float steps = saturate(tone) * 4;
                float edgeAA = fwidth(steps);
                float level = floor(steps) + smoothstep(1 - min(edgeAA, 0.5), 1, frac(steps));
                half3 col = level < 1 ? lerp(_Deep.rgb, _Mid.rgb * 0.45, level)
                    : level < 2 ? lerp(_Mid.rgb * 0.45, _Mid.rgb, level - 1)
                    : level < 3 ? lerp(_Mid.rgb, _Hot.rgb * 0.6, level - 2) : lerp(_Hot.rgb * 0.6, _Hot.rgb, saturate(level - 3));
                // Part of the depth stays soft, so the inner planes still read as crystal.
                half3 soft = lerp(_Deep.rgb, _Mid.rgb, smoothstep(0.03, 0.5, tone));
                soft = lerp(soft, _Hot.rgb, smoothstep(0.38, 0.85, tone) * 0.9);
                col = lerp(col, soft, 0.85);
                float3 w = fwidth(i.bary);
                float3 e = smoothstep(w * 0.4, w * 1.6, i.bary);
                float edge = 1 - min(e.x, min(e.y, e.z));
                // Ink lines on the facet edges up close.
                col = lerp(col, _Edge.rgb, edge * 0.45 * saturate(60 / distance(i.os, eye) - 0.35));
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
