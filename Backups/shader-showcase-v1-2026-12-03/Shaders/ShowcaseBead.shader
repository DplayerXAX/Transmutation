// A bead of light: white core, coloured shell in two hard steps.
Shader "Capstone/Showcase/Bead"
{
    Properties { [HDR] _Color ("Colour", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+60" }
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
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 p : TEXCOORD1; };
            V vert(A i)
            {
                V o;
                o.p = TransformObjectToWorld(i.positionOS.xyz);
                o.n = TransformObjectToWorldNormal(i.normalOS);
                o.positionCS = TransformWorldToHClip(o.p);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float f = abs(dot(normalize(i.n), normalize(GetCameraPositionWS() - i.p)));
                half3 c = _Color.rgb * (f > 0.55 ? 2.2 : 1.0);
                return half4(lerp(c, half3(3, 3, 3), step(0.86, f)), 1);
            }
            ENDHLSL
        }
    }
}
