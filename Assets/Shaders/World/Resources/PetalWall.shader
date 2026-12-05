// Petal walls of the flower field's labyrinth (World/PetalLabyrinth, 2026-12-05): tall folded petal blades standing
// edge to edge. uv.x runs across a blade (0..1), uv.y up it (0 = ground, 1 = tip). Dark at the root, the blade's own
// colour rising to a bright tip, thin bright veins running up from the root and a few cross bands like the terrain's
// contour lines, a cool rim towards the light. Two-sided; lit by the main light with a soft wrap. Opaque.
Shader "Capstone/World/PetalWall"
{
    Properties
    {
        _Root ("Root", Color) = (0.02, 0.015, 0.05, 1)
        _Body ("Body", Color) = (0.32, 0.18, 0.75, 1)
        [HDR] _Tip ("Tip", Color) = (1.1, 0.8, 2.2, 1)
        [HDR] _Vein ("Vein", Color) = (0.9, 0.85, 1.6, 1)
        _Veins ("Veins Per Blade", Range(1, 12)) = 5
        _Bands ("Cross Bands", Range(0, 12)) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Root, _Body, _Tip, _Vein;
                float _Veins, _Bands;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float seed : TEXCOORD3; float fog : TEXCOORD4; };

            V vert(A v)
            {
                V o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.seed = v.color.r;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(front ? i.normalWS : -i.normalWS);
                float h = saturate(i.uv.y);
                // Root to body to tip.
                half3 col = lerp(_Root.rgb, _Body.rgb, smoothstep(0.0, 0.45, h));
                col = lerp(col, _Tip.rgb, smoothstep(0.55, 1.0, h) * 0.85);
                // Veins up the blade, fading out near the tip; a few faint cross bands.
                float across = i.uv.x * _Veins + i.seed * 3.0;
                float vein = 1.0 - smoothstep(0.0, 0.07, abs(frac(across) - 0.5) * 2.0 - 0.86);
                vein *= smoothstep(0.05, 0.3, h) * (1.0 - smoothstep(0.75, 0.98, h));
                float bandY = h * _Bands + i.seed * 1.7;
                float band = 1.0 - smoothstep(0.0, 0.05, abs(frac(bandY) - 0.5) * 2.0 - 0.93);
                col += _Vein.rgb * (vein * 0.35 + band * 0.12 * smoothstep(0.2, 0.6, h));
                // Light: soft wrap so the blades never go flat black; a rim where they turn from the view.
                Light light = GetMainLight();
                half wrap = saturate(dot(n, light.direction) * 0.5 + 0.5);
                half3 lit = col * (0.45 + 0.75 * wrap * light.color);
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                half rim = pow(1.0 - saturate(abs(dot(n, view))), 3.0);
                lit += _Tip.rgb * rim * 0.35 * h;
                lit = MixFog(lit, i.fog);
                return half4(lit, 1);
            }
            ENDHLSL
        }
        // Depth for the depth prepass / SSAO, so the walls occlude like other geometry.
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.positionCS = TransformObjectToHClip(p.xyz); o.normalWS = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target { float3 n = normalize(front ? i.normalWS : -i.normalWS); return half4(n, 0); }
            ENDHLSL
        }
    }
}
