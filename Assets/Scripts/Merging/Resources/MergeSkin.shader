Shader "Transmutation/MergeSkin"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Traits, _Origin;
            float _Crystal, _Flash, _Spread;
            float4 _Patterns[5];
            float _PatternCount;
            // Player-relative cells keep the liquid front attached while jumping.
            // Return signed arrival time, bubble radius field and rounded surface height.
            float3 Bloom(float3 pos)
            {
                float3 q = pos * 8.5;
                float3 cell = floor(q);
                float seed = frac(dot(cell, float3(0.371,0.619,0.237)));
                float age = _Spread - (pos.y+1.2)*0.4;
                float band = 1-smoothstep(0.02,0.15,abs(age));
                float radius = 0.34+0.14*sin(_Time.y*7+seed*19);
                float d = length(frac(q)-0.5)/radius;
                float dome = saturate(1-d*d)*band;
                return float3(age + dome*0.11, d, dome);
            }
            struct Varyings { float4 clip : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; float3 local : TEXCOORD2; };
            Varyings Vert(float4 pos : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos.xyz);
                o.normal = TransformObjectToWorldNormal(normal);
                o.world += o.normal * (0.028 * Bloom(o.world-_Origin.xyz).z);
                o.clip = TransformWorldToHClip(o.world);
                o.local = pos.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float edge = 1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world)));
                float3 p = i.local * 22;
                float vein = sin(p.y + 1.6*sin(p.x*0.75) + p.z);
                float3 c = float3(0.66,0.73,0.78);
                if (_Traits.x > 0) c = lerp(float3(1,0.21,0.07),float3(1,0.78,0.36),smoothstep(0.68,0.74,vein*cos(p.x)));
                if (_Traits.w > 0) c = lerp(c,float3(0.084,0.064,0.14),0.8) + 0.095*step(0.78,frac(p.y*0.6));
                if (_Traits.y > 0) c = lerp(c,float3(0.38,0.93,0.81),0.42) + edge*edge*float3(0.24,0.64,0.63);
                if (_Traits.z > 0) c += float3(0.56,0.23,0.52)*(0.35+0.65*step(0.64, sin(p.x*7+sin(p.y))));
                if (_PatternCount > 0)
                {
                    int slot = (int)floor(frac(p.y*0.12+0.08*sin(p.x))*_PatternCount);
                    float4 layer = _Patterns[min(slot,4)];
                    float stripe = sin(p.x + layer.w*0.24*p.y + vein*2 - _Time.y);
                    c = lerp(c,layer.rgb,0.53+0.24*stripe);
                    c += layer.rgb*edge*edge*0.48;
                }
                c *= 0.58 + 0.42*saturate(dot(n,normalize(float3(0.3,0.8,-0.4))));
                c += _Crystal * float3(0.22,0.82,1) * (0.19+_Flash+1.5*(1-smoothstep(0,0.18,abs(vein))));
                float3 bubble = Bloom(i.world-_Origin.xyz);
                float mask = smoothstep(-0.025,0.025,bubble.x);
                float rim = 1-smoothstep(0,0.16,abs(bubble.y-0.83));
                float band = 1-smoothstep(0.015,0.12,abs(bubble.x));
                float3 result = lerp(float3(0.65,0.71,0.76), c, mask);
                result += (0.36*rim*band + 0.45*bubble.z*bubble.z) * (0.65+c);
                return half4(result, 1);
            }
            ENDHLSL
        }
    }
}
