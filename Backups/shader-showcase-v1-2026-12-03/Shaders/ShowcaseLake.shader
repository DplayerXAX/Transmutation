// The black mirror lying on the ceiling. ShowcaseMirror renders the cave reflected in its plane; the rings left by
// each arriving bead bend that picture. Deep water is black, so only lit things show in it.
Shader "Capstone/Showcase/Lake"
{
    Properties
    {
        _Rim ("Rim Colour", Color) = (0.1, 0.8, 0.95, 1)
        _Strength ("Mirror Strength", Range(0, 1.5)) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+50" }
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Rim;
            float _Strength;
        CBUFFER_END
        struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; };
        V vert(float4 positionOS : POSITION)
        {
            V o;
            o.positionWS = TransformObjectToWorld(positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.screen = ComputeScreenPos(o.positionCS);
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "ShowcaseField.hlsl"
            TEXTURE2D(_ScMirrorTex); SAMPLER(sampler_ScMirrorTex);

            // Slope of the rings at a point of the lake, and their light.
            float2 Rings(float2 p, float planeY, out half3 glow)
            {
                float2 slope = 0;
                glow = 0;
                [loop] for (int i = 0; i < SC_WAVES; i++)
                {
                    if (_ScWave[i].y > planeY - 1)
                    {
                        float2 d = p - _ScWave[i].xz;
                        float r = length(d), x = r - _ScWave[i].w;
                        float body = exp(-x * x * 0.35) * _ScWaveTint[i].a;
                        slope += d / max(r, 0.05) * cos(x * 3.6) * body;
                        glow += _ScWaveTint[i].rgb * smoothstep(0.86, 0.97, cos(x * 3.6)) * body;
                    }
                }
                return slope * _ScShow.y;
            }

            half4 frag(V i) : SV_Target
            {
                float3 p = i.positionWS;
                float2 uv = i.screen.xy / i.screen.w;
                half3 glow;
                float2 slope = Rings(p.xz, p.y, glow);
                float2 calm = float2(ScNoise(float3(p.xz * 0.6, _ScTime * 0.25)), ScNoise(float3(p.zx * 0.6 + 7, _ScTime * 0.25))) - 0.5;
                float2 bend = slope * 0.6 + calm * 0.16;
                float3 view = normalize(GetCameraPositionWS() - p);
                float3 bendVS = mul((float3x3)UNITY_MATRIX_V, float3(bend.x, 0, bend.y));
                half3 mirror = SAMPLE_TEXTURE2D_LOD(_ScMirrorTex, sampler_ScMirrorTex, saturate(uv + bendVS.xy * 0.045), 0).rgb;
                half fresnel = lerp(1, 0.6, saturate(abs(view.y)));
                half3 col = mirror * _Strength * fresnel * half3(0.88, 0.97, 1) * _ScShow.z;
                // Streams and drops pull a lit meniscus out of the sheet.
                float d = abs(ScMap(p));
                half skin = smoothstep(0.75, 0.45, d) * 0.25 + smoothstep(0.14, 0.05, d) * 0.7;
                col += _Rim.rgb * skin;
                col += glow * 0.35 * _ScShow.y;
                // Beads under the sheet leave a soft reflection of light on it.
                [loop] for (int b = 0; b < SC_BEADS; b++)
                    col += _ScBeadTint[b].rgb * ScFalloff(length(_ScBead[b].xyz - p), 5) * 0.16 * _ScBeadTint[b].a;
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthOnly
            half4 depthOnly(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthNormals
            half4 depthNormals(V i) : SV_Target { return half4(0, -1, 0, 0); }
            ENDHLSL
        }
    }
}
