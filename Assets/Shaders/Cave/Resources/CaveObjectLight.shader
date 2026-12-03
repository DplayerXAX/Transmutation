// Light for everything that is not cave terrain. World/CaveObjectLight draws the opaque objects in view once more with
// this shader while the player is underground: what the reveal lights (glow creatures, water) and the player's own sight
// uncover is added on top of the black fog, in the object's own colour, with a faint edge so dark things still read.
// Depth must match exactly, so holes and moving (vertex displaced) surfaces are left to their own shaders.
Shader "Capstone/Cave/ObjectLight"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (0.6, 0.6, 0.62, 1)
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "CaveObjectLight"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Equal
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/World/CaveReveal.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            V Vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                half amount;
                half3 tint;
                CaveObjectReveal(i.positionWS, n, amount, tint);
                if (amount < 0.002) discard;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // Black things still catch a little of the light.
                albedo = max(min(albedo, 0.8), 0.1);
                half edge = pow(1 - saturate(dot(n, normalize(GetCameraPositionWS() - i.positionWS))), 3);
                return half4((albedo * 0.6 + edge * 0.18) * tint * amount, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
