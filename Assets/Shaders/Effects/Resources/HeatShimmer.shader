// Rising heat shimmer: a camera-facing column that bends what is behind it (URP Opaque Texture, on in PC_RPAsset)
// with waves that climb, plus a sparse scatter of faint warm dots drifting up (the dotted look of the heat haze).
// The mesh is a quad laid out in object space: x = -Width/2..Width/2 across, y = 0..Height up. The vertex shader
// turns it to face the camera round the column's own up axis (and still faces the camera when seen from above).
// The mesh's z carries the height share (0 at the floor, 1 at the top); it does not move the vertex.
Shader "Capstone/Effects/HeatShimmer"
{
    Properties
    {
        _Strength("Bend Strength (screen share)", Range(0, 0.05)) = 0.012
        _WaveScale("Wave Size (m)", Float) = 1.6
        _RiseSpeed("Rise Speed (m/s)", Float) = 1.8
        _BottomFade("Bottom Fade (share)", Range(0.01, 0.5)) = 0.12
        _TopFade("Top Fade (share)", Range(0.05, 0.9)) = 0.45
        [HDR] _Tint("Warm Tint", Color) = (1, 0.45, 0.15, 1)
        _TintAmount("Tint Amount", Range(0, 1)) = 0.12
        [HDR] _DotColor("Dot Colour", Color) = (1, 0.55, 0.2, 1)
        _DotAmount("Dot Amount", Range(0, 2)) = 0.6
        _Seed("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CameraOpaqueTexture);
            SAMPLER(sampler_CameraOpaqueTexture);

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                float _WaveScale, _RiseSpeed;
                half _BottomFade, _TopFade;
                half4 _Tint;
                half _TintAmount;
                half4 _DotColor;
                half _DotAmount;
                float _Seed;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float2 metres : TEXCOORD0;   // across, up (metres)
                float2 share : TEXCOORD1;    // across -1..1, up 0..1
                float4 screen : TEXCOORD2;
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            V vert(A i)
            {
                V o;
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float3 axis = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float3 toCam = normalize(GetCameraPositionWS() - centre);
                // Up of the quad: the column's axis flattened onto the view plane; looking straight down it, the camera's up.
                float3 up = axis - dot(axis, toCam) * toCam;
                up = length(up) > 0.25 ? normalize(up) : UNITY_MATRIX_V[1].xyz;
                float3 right = normalize(cross(up, toCam));
                float3 p = centre + right * i.positionOS.x + up * i.positionOS.y;
                o.positionCS = TransformWorldToHClip(p);
                o.metres = float2(i.positionOS.x, i.positionOS.y);
                o.share = float2(sign(i.positionOS.x), i.positionOS.z);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float up01 = saturate(i.share.y);
                float across = i.share.x;
                // Soft column: strongest in the middle, fading at the sides, the floor and the top.
                half side = saturate(1 - abs(across));
                side = side * side * (3 - 2 * side);
                half bottom = saturate(up01 / _BottomFade), top = saturate((1 - up01) / _TopFade);
                half mask = side * bottom * top;
                if (mask <= 0.001) discard;

                float t = _Time.y;
                float2 q = float2(i.metres.x, i.metres.y - t * _RiseSpeed) / _WaveScale + _Seed;
                float n1 = Noise(q) - 0.5, n2 = Noise(q * 2.13 + float2(17.3, -4.1)) - 0.5;
                float wobble = sin(i.metres.y * 2.4 / _WaveScale - t * _RiseSpeed * 2.6 + _Seed) * 0.35;
                float2 bend = float2(n1 * 1.4 + wobble, n2 * 0.7) * _Strength * mask;
                // Hotter (stronger bend) low down.
                bend *= lerp(1.4, 0.6, up01);

                float2 screenUV = i.screen.xy / i.screen.w;
                half3 behind = SAMPLE_TEXTURE2D(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, screenUV + bend).rgb;
                behind = lerp(behind, behind * (1 + _Tint.rgb * 0.6) + _Tint.rgb * 0.05, _TintAmount * mask * (1.2 - up01));

                // Sparse warm dots climbing with the air, like the heat haze's dotted shells.
                float2 cell = float2(i.metres.x, i.metres.y - t * _RiseSpeed * 0.8) / 0.55 + _Seed * 3.1;
                float2 id = floor(cell), f = frac(cell) - 0.5;
                float keep = step(0.86, Hash(id));
                float2 jitter = (float2(Hash(id + 3.7), Hash(id + 9.1)) - 0.5) * 0.6;
                half spark = keep * saturate(1 - length(f - jitter) / 0.09) * mask * (1 - up01);
                half3 colour = behind + _DotColor.rgb * spark * _DotAmount;
                return half4(colour, saturate(mask * 1.6));
            }
            ENDHLSL
        }
    }
}
