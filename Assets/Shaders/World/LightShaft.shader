// Soft additive light shaft for misty openings (Scene_World mushroom basin). Brightest along the shaft's core as
// seen from the camera, fading at the top, towards the floor and close to the camera, with slow drifting dust bands.
// Mesh: open cone/cylinder, uv.y = 0 at the top opening and 1 at the floor.
Shader "Capstone/World/LightShaft"
{
    Properties
    {
        _Color("Colour", Color) = (1, 0.78, 0.45, 1)
        _Intensity("Intensity", Range(0, 2)) = 0.3
        _EdgePower("Edge Softness", Range(0.5, 6)) = 2.2
        _Dust("Dust Bands", Range(0, 1)) = 0.45
        _DustScale("Dust Scale", Float) = 0.35
        _Speed("Drift Speed", Float) = 0.25
        _NearFade("Camera Fade Distance", Float) = 8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Shaft"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity, _EdgePower, _Dust;
                float _DustScale, _Speed, _NearFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 toCamera = GetCameraPositionWS() - input.positionWS;
                float distance = length(toCamera);
                half3 viewDir = toCamera / max(distance, 1e-4);
                half facing = abs(dot(normalize(input.normalWS), viewDir));
                half core = pow(facing, _EdgePower);
                half vertical = smoothstep(0.0h, 0.18h, input.uv.y) * (1.0h - smoothstep(0.55h, 1.0h, input.uv.y));
                float2 dustUV = float2(input.positionWS.x + input.positionWS.z, input.positionWS.y - _Time.y * _Speed * 4.0) * _DustScale;
                half dust = lerp(1.0h, Noise(dustUV) * 1.6h, _Dust);
                half near = saturate(distance / max(_NearFade, 0.01));
                half3 colour = _Color.rgb * (_Intensity * core * vertical * dust * near);
                colour = MixFogColor(colour, half3(0, 0, 0), input.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
