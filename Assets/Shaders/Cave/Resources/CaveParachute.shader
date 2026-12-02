// Cave Parachute: a pale, see-through jelly that glows faintly in the dark (additive, unfogged like the other cave
// glow shaders). Used for the mantle and for the arm/filament ribbons, which are rebuilt on the CPU every frame.
//   vertex colour rgb  = tint multiplier, a = strength (strands fade towards their tips)
//   uv.x               = across a ribbon (0..1), uv.y = along it (0 at the root)
// The mantle has uv.x = 0.5 and gets a rim from the view angle; ribbons get ragged, frayed edges from noise.
Shader "Capstone/Cave/Parachute"
{
    Properties
    {
        [HDR] _Color("Body Colour", Color) = (0.45, 0.62, 0.85, 1)
        [HDR] _RimColor("Rim Colour", Color) = (0.75, 0.9, 1.2, 1)
        _Opacity("Opacity", Range(0, 2)) = 0.6
        _Fray("Fray", Range(0, 1)) = 0.55
        _Shimmer("Shimmer", Range(0, 2)) = 0.6
        _Pulse("Pulse (set by script)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _RimColor;
                half _Opacity;
                half _Fray;
                half _Shimmer;
                half _Pulse;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            V vert(A i)
            {
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetCameraPositionWS() - o.positionWS;
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS), v = normalize(i.viewWS);
                half facing = abs(dot(n, v));
                half rim = pow(1 - facing, 2.2);
                // Ribbons: a soft centre that frays out at the edges, with ragged tears drifting along the length.
                half across = abs(i.uv.x - 0.5) * 2;
                half tear = noise(float2(i.uv.x * 7, i.uv.y * 18 - _Time.y * 0.6));
                half edge = saturate((1 - across) * 2.2 - tear * _Fray * 1.6);
                half streak = 0.6 + 0.4 * noise(float2(i.uv.x * 23, i.uv.y * 3));
                half shimmer = 1 + _Shimmer * 0.5 * (noise(i.positionWS.xy * 3 + _Time.y * float2(0.3, -0.8)) - 0.5);
                half3 col = _Color.rgb * (0.35 + 0.65 * streak) + _RimColor.rgb * rim * 1.6;
                col *= 1 + _Pulse * 0.6;
                half a = edge * i.color.a * _Opacity * shimmer;
                return half4(col * i.color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
