Shader "Capstone/World/BasiltCrystal"
{
    Properties
    {
        [MainColor] _BaseColor("Obsidian", Color) = (0.043,0.041,0.05,1)
        _AshColor("Ash Grey", Color) = (0.33,0.34,0.36,1)
        _OxideColor("Iron Red", Color) = (0.60,0.17,0.12,1)
        _GlintColor("Silver White", Color) = (0.87,0.91,0.93,1)
        _TransmittedColor("Light Through Crystal", Color) = (0.52,0.24,0.18,1)
        _VeinScale("Mineral Band Scale", Float) = 0.38
        _CrystalScale("Crystal Grain Scale", Float) = 1.2
        _Polish("Crystal Polish", Range(0,1)) = 0.72
        _OxideAmount("Iron Red Amount", Range(0,1)) = 0.68
        _Transmission("Crystal Transmission", Range(0,1)) = 0.68
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _AshColor, _OxideColor, _GlintColor, _TransmittedColor;
                float _VeinScale, _CrystalScale, _Polish, _OxideAmount, _Transmission;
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
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS=TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.positionCS=TransformWorldToHClip(output.positionWS);
                output.fog=ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float3 cell)
            {
                float3 h=frac(cell*float3(.1031,.1030,.0973));
                h+=dot(h,h.yxz+33.33);
                return frac((h.x+h.y)*h.z);
            }

            float MineralPhase(float3 p)
            {
                float phase=dot(p,float3(.43,.91,.31))*_VeinScale;
                return phase+.88*sin(p.z*.19+p.x*.14)+.37*sin(p.y*.49-p.z*.31);
            }

            float Vein(float phase, float width)
            {
                float footprint=max(fwidth(phase),.001);
                return (1-smoothstep(width,width+.17+footprint,abs(sin(phase))))*
                    (1-smoothstep(.32,1.45,footprint));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p=input.positionWS;
                float3 normal=normalize(input.normalWS);
                float3 view=GetWorldSpaceNormalizeViewDir(p);
                float facing=saturate(dot(normal,view));
                float rim=pow(1-facing,2.6);
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                float light=dot(normal,sun.direction);

                float phase=MineralPhase(p);
                float band=smoothstep(.19,.84,.5+.5*sin(phase));
                float ironMask=.5+.5*sin(dot(p,float3(-.20,.074,.123))+.9*sin(phase*.73));
                float surfaceVein=Vein(phase*3.1+.48*sin(p.z*.37-p.x*.27),.10);
                float3 grain=p*_CrystalScale;
                grain+=.36*sin(grain.yzx*.72);
                float grainFade=1-smoothstep(.16,.85,max(fwidth(grain.x),max(fwidth(grain.y),fwidth(grain.z))));
                float3 cell=floor(grain);
                float inclusion=Hash(cell);
                float3 facet=SafeNormalize(normal+(float3(inclusion,Hash(cell+7),Hash(cell-13))-.5)*.29*grainFade);
                float specular=pow(saturate(dot(facet,SafeNormalize(sun.direction+view))),lerp(22,94,_Polish));

                half3 color=lerp(_BaseColor.rgb,_AshColor.rgb,saturate(band*.76+(inclusion-.18)*.23*grainFade));
                float iron=smoothstep(.46,.90,ironMask)*_OxideAmount*(.46+.54*band);
                color=lerp(color,_OxideColor.rgb,iron);
                color*=.42+.58*saturate(light)*sun.shadowAttenuation;
                color=lerp(color,_GlintColor.rgb,surfaceVein*(.24+.24*rim));

                // Read a second vein field below the face. Its view-dependent displacement gives the veins depth.
                float3 inside=p-normal*(.30+.48*facing)-view*(.21+.36*rim);
                float innerPhase=MineralPhase(inside)*2.23+.7*sin(inside.y*.24+inside.z*.21);
                float internalVein=Vein(innerPhase,.22);
                float backlight=pow(saturate(-light),2);
                float transmission=_Transmission*(.15+.43*rim+.29*backlight);
                color+=_TransmittedColor.rgb*transmission*(.39+.61*internalVein);
                color+=_GlintColor.rgb*(rim*.09+specular*_Polish*.55*sun.shadowAttenuation);
                return half4(MixFog(color,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack Off
}
