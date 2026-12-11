Shader "Capstone/Creatures/SoftReferenceSkin"
{
 Properties {
  _BaseColor("Skin Color",Color)=(1,.55,.9,1)
  _HighlightColor("Wet Highlight",Color)=(.85,1,1,1)
  _Gloss("Wet Gloss",Range(0,1))=.65
  _Glow("Soft Emission",Range(0,1))=.18
  _SurfaceOpacity("Surface Opacity",Range(.3,1))=1
  _SlimeSoftness("Slime Edge Softness",Range(0,1))=0
  _GelSheen("Bubble Sheen",Range(0,2))=0
  _GelRimColor("Bubble Rim Color",Color)=(1,.65,.92,1)
  [HideInInspector] _Cull("Cull",Float)=0
  [HideInInspector] _SrcBlend("Source Blend",Float)=1
  [HideInInspector] _DstBlend("Destination Blend",Float)=0
  [HideInInspector] _ZWrite("Depth Write",Float)=1
  _BlueGradient("Blue Gradient",Range(0,1))=0
  _LightBlue("Gradient Light Blue",Color)=(.35,.8,1,1)
  _DarkBlue("Gradient Deep Blue",Color)=(.015,.06,.22,1)
  _LightStarFraction("Stars In Light Areas",Range(0,1))=.06
  _StarAmount("Star Speckles",Range(0,2))=0
  _StarDensity("Star Density",Range(8,100))=42
  _StarSize("Star Size",Range(.02,.2))=.065
  _StarColor("Star Color",Color)=(1,1,1,1)
  _MotionClock("Animation Clock",Float)=0
  _MotionAmount("Animation Amount",Float)=1
  _Travel("Locomotion",Range(0,1))=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Cull [_Cull]
 Blend [_SrcBlend] [_DstBlend]
 ZWrite [_ZWrite]
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseColor,_HighlightColor,_GelRimColor,_StarColor,_LightBlue,_DarkBlue;
 float _Gloss,_Glow,_SurfaceOpacity,_SlimeSoftness,_GelSheen,_StarAmount,_StarDensity,_StarSize,_BlueGradient,_LightStarFraction;
 CBUFFER_END
 UNITY_INSTANCING_BUFFER_START(SoftMotion)
 UNITY_DEFINE_INSTANCED_PROP(float,_MotionClock)
 UNITY_DEFINE_INSTANCED_PROP(float,_MotionAmount)
 UNITY_DEFINE_INSTANCED_PROP(float,_Travel)
 UNITY_INSTANCING_BUFFER_END(SoftMotion)
 struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float4 rig:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float3 positionWS:TEXCOORD1;float3 restOS:TEXCOORD2;};
 V vert(A v) {
 UNITY_SETUP_INSTANCE_ID(v);
 float clock=UNITY_ACCESS_INSTANCED_PROP(SoftMotion,_MotionClock);
 float amount=UNITY_ACCESS_INSTANCED_PROP(SoftMotion,_MotionAmount);
 float travel=UNITY_ACCESS_INSTANCED_PROP(SoftMotion,_Travel);
 float3 p=v.positionOS.xyz;float t=clock;float k=v.rig.r;float w=v.rig.g;
 if(k<2.5){
  float breath=sin(t*1.65)*.018*amount;
  p.y=(p.y+.47)*(1+breath)-.47;p.xz*=1-breath*.32;
  if(k>.5&&k<1.5){float wave=t*8-p.z*17+v.rig.b*3;p.y+=sin(wave)*.032*travel*amount;p.xz*=1+cos(wave)*.045*travel*amount;}
  if(k>1.5){p.x+=sin(t*2.1+v.rig.b*2.8)*.07*w*w*amount;p.z+=(sin(t*1.6+v.rig.b*1.9)*.04-.035*travel)*w*w*amount;}
 }else if(k<3.5){
  float phase=t*4.2-p.z*5.4-abs(p.x)*2.7;
  float amplitude=.18*amount*(.32+.68*travel);
  float dw=1.65/.72*pow(saturate(abs(p.x)/.72),.65)*sign(p.x);
  float dx=amplitude*(sin(phase)*dw-cos(phase)*2.7*sign(p.x)*w);
  float dz=-5.4*amplitude*cos(phase)*w;
  v.normalOS=normalize(v.normalOS+float3(-dx,0,-dz)*v.normalOS.y);
  p.y+=sin(phase)*amplitude*w;
 }else{
  // Traveling bend waves keep the root anchored and let the tip sweep freely.
  float sidePhase=t*2.6-w*5.2;
  float curlPhase=t*4.1-w*8.5;
  float liftPhase=t*3.1-w*5.8;
  float lateral=(sin(sidePhase)*.20+sin(curlPhase)*.045)*w*w*amount;
  float lift=(sin(liftPhase)*.12+cos(t*1.7-w*3)*.035)*w*w*amount;
  float dSide=(2*w*(sin(sidePhase)*.20+sin(curlPhase)*.045)-w*w*(cos(sidePhase)*1.04+cos(curlPhase)*.3825))*amount;
  float dLift=(2*w*(sin(liftPhase)*.12+cos(t*1.7-w*3)*.035)+w*w*(-cos(liftPhase)*.696+sin(t*1.7-w*3)*.105))*amount;
  v.normalOS=normalize(float3(v.normalOS.xy,v.normalOS.z+(v.normalOS.x*dSide+v.normalOS.y*dLift)/1.296));
  p.x+=lateral;p.y+=lift;
 }
 V o;o.restOS=v.positionOS.xyz;o.positionWS=TransformObjectToWorld(p);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(v.normalOS);return o;
 }
 half4 frag(V i,bool front:SV_IsFrontFace):SV_Target {
 float3 n=normalize(i.normalWS)*(front?1:-1);float3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
 Light light=GetMainLight();float diffuse=saturate(dot(n,light.direction));
 float3 h=normalize(light.direction+view);float spec=pow(saturate(dot(n,h)),lerp(20,120,_Gloss))*_Gloss;
 float rim=pow(1-saturate(dot(n,view)),3);
 float3 ambient=max(SampleSH(n),float3(.28,.28,.32));
 float deepBlue=0;
 float3 skinColor=_BaseColor.rgb;
 UNITY_BRANCH
 if (_BlueGradient != 0)
 {
  float radiusFromCenter=length(i.restOS.xz/float2(.72,.70));
  deepBlue=1-smoothstep(.08,1.05,radiusFromCenter);
  skinColor=lerp(_BaseColor.rgb,lerp(_LightBlue.rgb,_DarkBlue.rgb,deepBlue),_BlueGradient);
 }
 float3 color=skinColor*(ambient*.65+.36+diffuse*.3+_Glow)+_HighlightColor.rgb*(spec*.8+rim*.16);
 color+=_HighlightColor.rgb*rim*.16*_SlimeSoftness;
 // View-dependent clearcoat and broad reflection lobes keep the gel readable in a dark world.
 float fresnel=pow(1-saturate(dot(n,view)),2.5);
 float3 reflected=reflect(-view,n);
 float reflection=pow(saturate(dot(reflected,normalize(float3(-.35,.8,.48)))),18);
 float glint=pow(saturate(dot(n,normalize(view+float3(-.5,.8,.35)))),85);
 float pearlescent=.5+.5*sin(dot(n,view)*9+reflected.y*3);
 color+=_GelSheen*(_GelRimColor.rgb*fresnel*.65+_HighlightColor.rgb*(reflection*.55+glint*1.4)+lerp(float3(.18,.07,.25),float3(.08,.22,.3),pearlescent)*fresnel*.2);
 float opacity=lerp(_SurfaceOpacity,1,fresnel*.85);
 // The material-wide condition is uniform across the fragments used by fwidth.
 UNITY_BRANCH
 if (_StarAmount != 0)
 {
  // Rest-space cells keep embedded speckles attached during wing deformation.
  float2 grid=i.restOS.xz*_StarDensity;
  float2 cell=floor(grid);
  float3 rnd=frac(sin(float3(dot(cell,float2(127.1,311.7)),dot(cell,float2(269.5,183.3)),dot(cell,float2(419.2,371.9))))*43758.5453);
  float distanceToStar=length(frac(grid)-(.15+.7*rnd.xy));
  float radius=_StarSize*lerp(.45,1.65,rnd.z*rnd.z);
  float aa=max(fwidth(distanceToStar),.002);
  float starChance=lerp(1,lerp(_LightStarFraction,1,deepBlue*deepBlue),_BlueGradient);
  float occupancy=frac(sin(dot(cell,float2(73.19,247.31)))*19341.187);
  float stars=step(occupancy,starChance)*(1-smoothstep(max(0,radius-aa),radius+aa,distanceToStar))*step(.36,rnd.z)*_StarAmount;
  color+=_StarColor.rgb*stars*1.8;
  opacity+=stars*.7;
 }
 return half4(color,saturate(opacity));
 }
 ENDHLSL
 }
 }
}
