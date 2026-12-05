// Lays the half-size water picture (World/Water/WaterHalfRes) over the frame. The picture holds premultiplied colour and
// cover, so it goes on with the same blend the water used at full size (One, OneMinusSrcAlpha); bilinear upscale.
Shader "Hidden/Capstone/WaterHalfResComposite"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Composite"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings i) : SV_Target
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0);
            }
            ENDHLSL
        }
    }
}
