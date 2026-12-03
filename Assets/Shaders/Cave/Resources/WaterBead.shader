// A bead of light (World/Water/WaterLights), as in the shader showcase: colour outside, a brighter ring, a white core.
// Opaque but in no depth prepass; not fogged, so it is seen far off in the dark.
Shader "Capstone/Cave/WaterBead"
{
    Properties { _Color ("Colour", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+60" }
        Cull Back
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            V vert(A i)
            {
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half facing = abs(dot(normalize(i.normalWS), normalize(GetCameraPositionWS() - i.positionWS)));
                half3 c = _Color.rgb * (facing > 0.55 ? 2.2 : 1.0);
                return half4(lerp(c, 3, step(0.86, facing)), 1);
            }
            ENDHLSL
        }
    }
}
