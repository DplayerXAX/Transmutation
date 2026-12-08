Shader "Capstone/World/Luminous Lilac Vine"
{
 Properties{[HDR]_Color("Lilac Glow Color",Color)=(.85,.55,1.6,1) [HDR]_PinkColor("Pink Glow Color",Color)=(1.4,.55,1.05,1) [HDR]_BlueColor("Blue Glow Color",Color)=(.45,1.05,1.6,1) [HDR]_YellowColor("Pale Yellow Glow Color",Color)=(1.25,1.15,.5,1) [HDR]_GreenColor("Pale Green Glow Color",Color)=(.65,1.3,.7,1) _Glow("Whole Vine Glow",Range(.5,4))=1.3}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"} Pass{Tags{"LightMode"="UniversalForward"} Cull Back
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Color,_PinkColor,_BlueColor,_YellowColor,_GreenColor;float _Glow;
 CBUFFER_END
 struct A{float4 p:POSITION;float3 n:NORMAL;float4 color:COLOR;};struct V{float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float palette:TEXCOORD2;};
 V vert(A i){V o;o.w=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(i.n);o.palette=i.color.r;return o;}
 half4 frag(V i):SV_Target{float facing=abs(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.w)));float3 color=i.palette<.125?_Color.rgb:i.palette<.375?_PinkColor.rgb:i.palette<.625?_BlueColor.rgb:i.palette<.875?_YellowColor.rgb:_GreenColor.rgb;return half4(color*(_Glow+.3*pow(facing,3)),1);}
 ENDHLSL
 }}
}
