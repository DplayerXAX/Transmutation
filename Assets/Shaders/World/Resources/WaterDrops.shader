// Drops of the water terrain (World/WaterDrops): one camera-facing quad per drop, built in the vertex shader from a
// structured buffer (two float4 per drop: position + size, stretch velocity + alpha). Clear look since 2026-11-29:
// a clear refracting body with a faint teal-green tint, a small white highlight and a thin white rim, stretched along
// the way it moves (fast drops read as fine white spray). Not fogged.
Shader "Capstone/World/WaterDrops"
{
    Properties
    {
        [HDR] _Core ("Highlight", Color) = (0.6, 1.9, 2.1, 1)
        _Body ("Body Tint", Color) = (0.45, 0.95, 1.0, 1)
        _Refraction ("Refraction", Range(0, 0.05)) = 0.01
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
                // Highlight a little off centre, like the sun caught in a bead of water.
                half core = smoothstep(0.35, 0.0, length(i.uv - float2(-0.3, 0.35)));
                half rim = smoothstep(0.7, 0.92, r) * (1 - smoothstep(0.92, 1.0, r));
                // Mostly light added on top: the refracted picture has no water blobs in it, so a fully covering
                // drop in front of a blob would show as a dark dot.
                half disc = i.alpha * (1 - smoothstep(0.92, 1.0, r));
                half cover = 0.25 * disc;
                half3 color = background * _Body.rgb * cover + _Core.rgb * (core * 0.9 + rim * 0.45) * disc;
                return half4(color, cover);
            }
            ENDHLSL
        }
    }
}
