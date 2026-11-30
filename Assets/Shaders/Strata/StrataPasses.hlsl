#ifndef STRATA_PASSES_INCLUDED
#define STRATA_PASSES_INCLUDED

// Shadow, depth and depth-normal passes shared by the opaque Strata shaders.
// Define STRATA_SHADOW_PASS, STRATA_DEPTH_PASS or STRATA_DEPTH_NORMALS_PASS before including.

struct StrataPassAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

#if defined(STRATA_SHADOW_PASS)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

float4 StrataShadowVert(StrataPassAttributes input) : SV_POSITION
{
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return positionCS;
}

half4 StrataShadowFrag() : SV_Target { return 0; }
#endif

#if defined(STRATA_DEPTH_PASS)
float4 StrataDepthVert(StrataPassAttributes input) : SV_POSITION
{
    return TransformObjectToHClip(input.positionOS.xyz);
}

half StrataDepthFrag() : SV_Target { return 0; }
#endif

#if defined(STRATA_DEPTH_NORMALS_PASS)
struct StrataDepthNormalsVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

StrataDepthNormalsVaryings StrataDepthNormalsVert(StrataPassAttributes input)
{
    StrataDepthNormalsVaryings output;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return output;
}

half4 StrataDepthNormalsFrag(StrataDepthNormalsVaryings input) : SV_Target
{
    float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
    float2 remappedOct = saturate(octNormalWS * 0.5 + 0.5);
    return half4(PackFloat2To888(remappedOct), 0.0);
#else
    return half4(normalWS, 0.0);
#endif
}
#endif

#endif
