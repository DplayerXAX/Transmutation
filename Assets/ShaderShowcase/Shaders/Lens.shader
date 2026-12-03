Shader "shader lab/final/water map" {
    SubShader {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass {
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Field.hlsl"

            #define LIGHT_RANGE 22
            #define STEPS 30

            struct MeshData {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Interpolators {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Interpolators vert (MeshData v) {
                Interpolators o;
                o.vertex = float4(v.vertex.xy * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                o.vertex.y = -o.vertex.y;
                #endif
                o.uv = v.uv;
                return o;
            }

            float4 frag (Interpolators i) : SV_Target {
                // 5 squares next to each other, one per bead
                float x = i.uv.x * BEAD_COUNT;
                int bead = min((int)x, BEAD_COUNT - 1);
                float2 uv = float2(x - bead, i.uv.y);

                float3 beadPos = _beads[bead].xyz;
                float3 dir = oct_to_dir(uv);

                return water_between(beadPos, beadPos + dir * LIGHT_RANGE, STEPS);
            }
            ENDHLSL
        }
    }
}
