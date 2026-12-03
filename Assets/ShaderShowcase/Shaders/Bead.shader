Shader "shader lab/final/light bead" {
    Properties {
        _Color ("color", Color) = (1, 1, 1, 1)
    }
    SubShader {
        Tags {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+60"
        }
        Cull Off

        Pass {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            CBUFFER_END

            struct MeshData {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct Interpolators {
                float4 vertex : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            Interpolators vert (MeshData v) {
                Interpolators o;
                o.worldPos = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.worldPos);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }

            float4 frag (Interpolators i) : SV_Target {
                float3 viewDirection = normalize(GetCameraPositionWS() - i.worldPos);
                float facing = abs(dot(normalize(i.normal), viewDirection));

                // color outside, brighter ring, white center
                float3 color = _Color.rgb * (facing > 0.55 ? 2.2 : 1.0);
                color = lerp(color, 3, step(0.86, facing));

                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
