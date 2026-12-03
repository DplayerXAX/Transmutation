// How much water each bead's light crosses in every direction: one octahedral square per bead, side by side. Like a
// shadow map, but it stores metres of water instead of distance. Drawn once a frame by ShowcaseDirector; the rock then
// needs one texture read per bead instead of a march per pixel.
Shader "Capstone/Showcase/Lens"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseField.hlsl"
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o;
                o.positionCS = float4(i.positionOS.xy * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                o.positionCS.y = -o.positionCS.y;
                #endif
                o.uv = i.uv;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                float x = i.uv.x * SC_BEADS;
                int b = min((int)x, SC_BEADS - 1);
                float3 from = _ScBead[b].xyz;
                return ScWaterBetween(from, from + ScFromOct(float2(x - b, i.uv.y)) * 22, 30);
            }
            ENDHLSL
        }
    }
}
