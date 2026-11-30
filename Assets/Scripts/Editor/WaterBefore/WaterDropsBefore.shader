// Drops of the water terrain (World/WaterDrops): one camera-facing quad per drop, built in the vertex shader from a
// structured buffer (two float4 per drop: position + size, stretch velocity + alpha). Bright cyan core, darker
// refracting body, thin rim, stretched along the way it moves. Not fogged.
Shader "Hidden/Capstone/Before/WaterDrops"
{
    Properties
    {
        [HDR] _Core ("Core", Color) = (0.5, 2.2, 2.4, 1)
        _Body ("Body", Color) = (0.05, 0.45, 0.6, 1)
        _Refraction ("Refraction", Range(0, 0.05)) = 0.012
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+1" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            StructuredBuffer<float4> _Drops;
            CBUFFER_START(UnityPerMaterial)
                half4 _Core, _Body;
                float _Refraction;
            CBUFFER_END

            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; float alpha : TEXCOORD2; };

            V vert(uint id : SV_VertexID, uint drop : SV_InstanceID)
            {
                static const float2 corners[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };
                float4 a = _Drops[drop * 2], b = _Drops[drop * 2 + 1];
                float2 c = corners[id];
                float3 cam = GetCameraPositionWS();
                float3 toCam = normalize(cam - a.xyz);
                // Long axis along the motion seen on screen, short axis across it.
                float3 along = b.xyz - toCam * dot(b.xyz, toCam);
                float stretch = length(along);
                float3 up = stretch > 1e-4 ? along / stretch : normalize(cross(toCam, float3(1, 0, 0.01)));
                float3 side = normalize(cross(toCam, up));
                float3 p = a.xyz + side * c.x * a.w + up * c.y * (a.w + stretch);
                V o;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = c;
                o.screen = ComputeScreenPos(o.positionCS);
                o.alpha = b.w;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1) discard;
                float2 screen = i.screen.xy / i.screen.w;
                half3 background = SampleSceneColor(screen + i.uv * _Refraction);
                half core = smoothstep(0.55, 0.0, r);
                half rim = smoothstep(0.75, 0.95, r) * (1 - smoothstep(0.95, 1.0, r));
                half3 color = background * _Body.rgb * 1.6 + _Core.rgb * (core * 0.8 + rim * 0.5);
                half alpha = i.alpha * (1 - smoothstep(0.92, 1.0, r));
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
