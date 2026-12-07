// Soft aerial perspective over the opaque picture, drawn before transparents (see World/DistanceHaze.cs).
// Haze = strength * (1 - exp(-optical depth)), optical depth = (distance - near clear) / haze distance, times the mean
// air density along the ray (exponential height falloff, so looking down from high up stays clear).
// The sky is left alone; Unity's linear fog (AerialPerspective) still hides the far edge.
Shader "Hidden/Capstone/DistanceHaze"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Distance Haze"
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Haze
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _HazeColour;  // rgb colour
            float4 _HazeParams;  // x strength (0..1), y haze distance (m), z near clear (m), w debug (1 = show amount)
            float4 _HazeAir;     // x ground height (density 1), y scale height (m), z max density below ground

            half4 Haze(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (raw <= 0.000001) return 0;
                #else
                    if (raw >= 0.999999) return 0;
                #endif

                float3 wp = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 ray = wp - _WorldSpaceCameraPos;
                float dist = length(ray);
                float travelled = max(dist - _HazeParams.z, 0.0);

                // Mean density along the ray: exp(-(h - ground) / H) averaged from the eye to the point.
                float H = max(_HazeAir.y, 1.0);
                float startDensity = min(exp(-(_WorldSpaceCameraPos.y - _HazeAir.x) / H), _HazeAir.z);
                float k = ray.y / H;
                float mean = abs(k) > 0.001 ? (1.0 - exp(-k)) / k : 1.0;
                float density = min(startDensity * mean, _HazeAir.z);

                float optical = travelled / max(_HazeParams.y, 1.0) * density;
                float amount = saturate(_HazeParams.x * (1.0 - exp(-optical)));
                if (_HazeParams.w > 0.5) return half4(amount.xxx * 4.0, 1.0);
                return half4(_HazeColour.rgb, amount);
            }
            ENDHLSL
        }
    }
}
