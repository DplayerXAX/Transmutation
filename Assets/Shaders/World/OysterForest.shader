Shader "Capstone/World/Midnight Bubble Oyster"
{
    Properties
    {
        [Header(Cap Top)]
        _CapCenterColor("Cap Center", Color) = (.025,.12,.19,1)
        _CapEdgeColor("Cap Pale Edge", Color) = (.22,.59,.70,1)
        [HDR] _CapRimColor("Cap Solid Rim", Color) = (.40,.82,.95,1)
        _CapEdgeWidth("Pale Edge Width", Range(.05,.8)) = .35
        _CapRimWidth("Solid Rim Width", Range(.005,.15)) = .025
        _CapRimGlow("Cap Rim Glow", Range(0,3)) = .35
        [HDR] _HighlightColor("Bubble Highlight", Color) = (.8,.95,1,1)
        _HighlightStrength("Bubble Highlight Strength", Range(0,1)) = .24
        [Header(Glass Transparency)]
        _CapOpacity("Cap Center Opacity", Range(0,1)) = .16
        _TopSurfaceOpacity("Top Surface Fill Opacity", Range(0,1)) = 1
        _CapEdgeOpacity("Cap Edge Opacity", Range(0,1)) = .40
        _UndersideOpacity("Underside Opacity", Range(0,1)) = .40
        _GlassReflection("Glass Reflection Strength", Range(0,2)) = .55
        [HideInInspector] _ZWrite("Depth Write", Float) = 1
        [Header(Cap Underside)]
        _UndersideColor("Underside Deep Blue", Color) = (.025,.05,.13,1)
        [HDR] _GillColor("Gill Lines", Color) = (.84,.92,1,1)
        _GillGlow("Gill Line Glow", Range(0,2)) = .22
        _GillCount("Gill Line Count", Range(8,80)) = 42
        _GillLineWidth("Gill Line Half Width", Range(.005,.12)) = .018
        [Header(Stalk)]
        _StalkColor("Stalk Deep Blue", Color) = (.025,.055,.14,1)
        [Header(Distance)]
        _DepthNear("Depth Starts (m)", Float) = 8
        _DepthFar("Depth Ends (m)", Float) = 70
        _FarTint("Distant Color Multiplier", Color) = (.3,.42,.65,1)
        _DepthFadeStrength("Depth Fade Strength", Range(0,1)) = .75
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "MidnightBubbleOyster"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            Blend One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _CapCenterColor, _CapEdgeColor, _CapRimColor, _HighlightColor;
                half4 _UndersideColor, _GillColor, _StalkColor, _StalkRimColor, _FarTint;
                float _CapEdgeWidth, _CapRimWidth, _CapRimGlow, _HighlightStrength;
                float _GillGlow, _GillCount, _GillLineWidth, _StalkRimPower, _StalkRimGlow;
                float _CapOpacity, _TopSurfaceOpacity, _CapEdgeOpacity, _UndersideOpacity, _GlassReflection, _ZWrite;
                float _DepthNear, _DepthFar, _DepthFadeStrength;
            CBUFFER_END
            struct Attributes {
                float4 positionOS:POSITION; float3 normalOS:NORMAL;
                half4 color:COLOR; float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; half zone:TEXCOORD3; float2 capDirection:TEXCOORD4; half capOffset:TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv; o.zone=v.color.a; o.capOffset=v.color.r<.7?v.color.r:.85;
                float theta=v.uv.x*6.2831853; o.capDirection=float2(cos(theta),sin(theta));
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 normal=normalize(i.normalWS+half3(0,.00001,0));
                normal*=IS_FRONT_VFACE(face,1.0,-1.0);
                half3 view=SafeNormalize(GetCameraPositionWS()-i.positionWS);
                half facing=saturate(dot(normal,view));
                half fresnel=1-facing;
                half diffuse=.82+.18*saturate(dot(normal,normalize(half3(-.35,.8,-.4))));
                float2 direction=normalize(i.capDirection+float2(.000001,0));
                half3 color;
                half opacity=1;
                if(i.zone<.12)
                {
                    color=_StalkColor.rgb*diffuse;
                }
                else if(i.zone>.88)
                    color=_CapRimColor.rgb*(1+_CapRimGlow);
                else if(i.zone>.70)
                    color=_GillColor.rgb*(1+_GillGlow); // Real near-LOD gill ridges.
                else if(i.zone>.40)
                {
                    float count=max(1,round(_GillCount));
                    float cycles=atan2(direction.y,direction.x)*count/6.2831853;
                    float delta=abs(frac(cycles+.5)-.5);
                    float2 dx=ddx(direction),dy=ddy(direction);
                    float aa=max((abs(direction.x*dx.y-direction.y*dx.x)+abs(direction.x*dy.y-direction.y*dy.x))*count/6.2831853,.001);
                    float gillLine=1-smoothstep(_GillLineWidth,_GillLineWidth+aa,delta);
                    gillLine*=smoothstep(.025,.10,i.uv.y)*(1-smoothstep(.95,1,i.uv.y));
                    // Fade subpixel lines rather than covering distant caps in white.
                    gillLine*=1-smoothstep(.35,.9,aa);
                    color=lerp(_UndersideColor.rgb*diffuse,_GillColor.rgb*(1+_GillGlow),gillLine);
                    opacity=lerp(_UndersideOpacity,1,gillLine);
                }
                else
                {
                    // Recover distance from the actual ellipse centre; UVs originate at the stalk tail.
                    float sine=direction.y, cosine=direction.x;
                    float offset=i.capOffset;
                    float reach=offset*cosine+sqrt(max(0,1-offset*offset*sine*sine));
                    float2 centred=float2(cosine*reach*i.uv.y-offset,sine*reach*i.uv.y);
                    float radius=saturate(length(centred));
                    half edge=smoothstep(1-_CapEdgeWidth,1,radius);
                    color=lerp(_CapCenterColor.rgb,_CapEdgeColor.rgb,edge)*diffuse;
                    half reflection=pow(fresnel,3)*_GlassReflection;
                    color+=_CapEdgeColor.rgb*reflection;
                    opacity=saturate(lerp(_CapOpacity,_CapEdgeOpacity,edge)+reflection*.25);
                    half3 halfway=SafeNormalize(view+normalize(half3(-.35,.8,-.4)));
                    half highlight=smoothstep(.965,.992,saturate(dot(normal,halfway)));
                    color=lerp(color,_HighlightColor.rgb,highlight*_HighlightStrength);
                    half rim=smoothstep(1-_CapRimWidth-max(fwidth(radius),.001),1-_CapRimWidth,radius);
                    color=lerp(color,_CapRimColor.rgb*(1+_CapRimGlow),rim);
                    opacity=lerp(opacity,1,max(rim,highlight*_HighlightStrength));
                    // Fill the upper surface when seen from above; retain the underside's glass treatment.
                    opacity=max(opacity,_TopSurfaceOpacity*smoothstep(-.05,.08,view.y));
                }
                float fade=smoothstep(_DepthNear,max(_DepthNear+1,_DepthFar),distance(GetCameraPositionWS(),i.positionWS));
                color=lerp(color,color*_FarTint.rgb,fade*_DepthFadeStrength);
                return half4(color*opacity,opacity);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
