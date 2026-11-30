Shader "Capstone/Strata/Ghost"
{
    // A slab that is barely there: a faint milky film, brighter at grazing angles, with contour lines sliding
    // through it and edges drawn as lines. It fades in and out slowly, each slab on its own clock.
    // Transparent and unlit, casts no shadow. Use on blocks with no collider (decor between the solid layers).
    Properties
    {
        [MainColor] _Color("Film Color (alpha = base opacity)", Color) = (0.95, 0.96, 1, 0.06)
        _FresnelPower("Grazing Power", Range(0.5, 8)) = 2.5
        _FresnelAlpha("Grazing Opacity", Range(0, 1)) = 0.5
        [HDR] _LineColor("Line Color", Color) = (1, 1, 1, 1)
        _LineSpacing("Contour Spacing (m)", Float) = 6
        _LineSpeed("Contour Speed (m/s)", Float) = 0.8
        _LineAlpha("Contour Opacity", Range(0, 1)) = 0.35
        _EdgeWidth("Edge Line Width (pixels)", Range(0.5, 4)) = 1.25
        _EdgeAlpha("Edge Opacity", Range(0, 1)) = 0.8
        _FadePeriod("Fade Period (s)", Float) = 23
        _FadeDepth("Fade Depth", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/Strata/StrataCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _FresnelPower;
                half _FresnelAlpha;
                half4 _LineColor;
                float _LineSpacing;
                float _LineSpeed;
                half _LineAlpha;
                half _EdgeWidth;
                half _EdgeAlpha;
                float _FadePeriod;
                half _FadeDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs v = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = v.positionCS;
                output.positionWS = v.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(v.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(input.normalWS) * (frontFace ? 1.0h : -1.0h);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float seed = StrataHash31(floor(StrataObjectOrigin()));

                half grazing = pow(1.0h - saturate(dot(n, view)), _FresnelPower);
                half alpha = _Color.a + grazing * _FresnelAlpha;
                half3 color = _Color.rgb;

                float contour = dot(input.positionWS, float3(0.0, 1.0, 0.35)) / max(_LineSpacing, 0.1) - _Time.y * _LineSpeed / max(_LineSpacing, 0.1);
                half lines = StrataStripe(contour, 1.0h) * _LineAlpha;

                float edge = StrataEdgeDistance(input.positionOS, StrataObjectScale());
                half edgeLine = StrataLine(edge, _EdgeWidth) * _EdgeAlpha;

                half lineMask = saturate(lines + edgeLine);
                color = lerp(color, _LineColor.rgb, lineMask);
                alpha = saturate(max(alpha, lineMask));

                half fade = 1.0h - _FadeDepth * (0.5h + 0.5h * sin(_Time.y * 6.2831853 / max(_FadePeriod, 0.1) + seed * 6.2831853));
                alpha *= fade;

                color = MixFog(color, input.fogFactor);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
