Shader "Capstone/World/Oyster Solid Glow Outline"
{
    Properties
    {
        [HDR] _CapOutlineColor("Cap Outline Color", Color) = (.40,.82,.95,1)
        _Width("Solid Outline Width (pixels)", Range(0,4)) = 1.1
        _Glow("Outline Glow", Range(0,3)) = .30
        _DepthNear("Depth Starts (m)", Float) = 8
        _DepthFar("Depth Ends (m)", Float) = 70
        _FarTint("Distant Color Multiplier", Color) = (.3,.42,.65,1)
        _DepthFadeStrength("Depth Fade Strength", Range(0,1)) = .75
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent+1" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Front ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _CapOutlineColor, _StalkOutlineColor, _FarTint;
                float _Width, _Glow, _DepthNear, _DepthFar, _DepthFadeStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half zone:TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS); o.zone=v.color.a;
                float3 normal=TransformObjectToWorldNormal(v.normalOS);
                float2 direction=mul((float3x3)UNITY_MATRIX_V,normal).xy;
                direction/=max(length(direction),1e-5);
                o.positionCS.xy+=direction*(_Width*2/_ScreenParams.xy)*o.positionCS.w;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                // Do not extrude every gill tube; its white line belongs to the body shader.
                if(i.zone<.88) clip(-1);
                half3 color=_CapOutlineColor.rgb*(1+_Glow);
                float fade=smoothstep(_DepthNear,max(_DepthNear+1,_DepthFar),distance(GetCameraPositionWS(),i.positionWS));
                return half4(lerp(color,color*_FarTint.rgb,fade*_DepthFadeStrength),1);
            }
            ENDHLSL
        }
    }
}
