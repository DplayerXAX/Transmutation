Shader "Capstone/World/Oyster Opaque Stalk"
{
 Properties {
  _StalkColor("Stalk Deep Blue", Color)=(.471,.655,.690,1)
  _DepthNear("Depth Starts (m)", Float)=8
  _DepthFar("Depth Ends (m)", Float)=70
  _FarTint("Distant Color Multiplier", Color)=(.3,.42,.65,1)
  _DepthFadeStrength("Depth Fade Strength", Range(0,1))=.75
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Tags { "LightMode"="UniversalForward" }
   Cull Back ZWrite On Blend Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    half4 _StalkColor, _FarTint;
    float _DepthNear, _DepthFar, _DepthFadeStrength;
   CBUFFER_END
   struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
   Varyings Vert(Attributes v) {
    Varyings o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.positionWS);
    o.normalWS=TransformObjectToWorldNormal(v.normalOS); return o;
   }
   half4 Frag(Varyings i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half diffuse=.82+.18*saturate(dot(normalize(i.normalWS),normalize(half3(-.35,.8,-.4))));
    half3 color=_StalkColor.rgb*diffuse;
    float fade=smoothstep(_DepthNear,max(_DepthNear+1,_DepthFar),distance(GetCameraPositionWS(),i.positionWS));
    return half4(lerp(color,color*_FarTint.rgb,fade*_DepthFadeStrength),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
