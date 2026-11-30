Shader "Capstone/Meditation/ThoughtSeep"
{
    // The Tab journal's thought bubble: a patch of reflection-space paper behind the slab that
    // seeps into the world. Its edge breathes with slow noise, and past it the paper breaks into
    // a field of small rounded dots, like the Bellows' heat haze: shells of dots swell outward
    // from the edge and fade, so the reflection space disperses into the real world. The dot field
    // turns slowly and every dot spins a little on its own. Flat and unlit: no light, no shadows.
    // Drawn on a flat quad whose object-space xy is in metres, centred on the slab.
    Properties
    {
        _PaperColor("Paper Color", Color) = (0.90, 0.89, 0.86, 1)
        _InkColor("Ink Color", Color) = (0.08, 0.08, 0.09, 1)
        _Size("Bubble Half Size (m)", Vector) = (9.2, 5.0, 0, 0)
        _Open("Open", Range(0, 1)) = 1
        _Cell("Dot Spacing (m)", Float) = 0.36
        _Reach("Seep Reach (fraction of size)", Float) = 0.95
        _Shells("Shells Across Reach", Float) = 3.2
        _ShellSpeed("Shell Speed", Float) = 0.22
        _Turn("Field Turn Speed", Float) = 0.02
        _InkDots("Ink Dot Share", Range(0, 0.3)) = 0.07
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/Meditation/MeditationNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PaperColor;
                half4 _InkColor;
                float4 _Size;
                half _Open;
                float _Cell;
                float _Reach;
                float _Shells;
                float _ShellSpeed;
                float _Turn;
                half _InkDots;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.p = input.positionOS.xy;
                return o;
            }

            float2 Rotate(float2 v, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * v.x - s * v.y, s * v.x + c * v.y);
            }

            float Hash(float2 p)
            {
                float3 h = frac(float3(p.xyx) * 0.1031);
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            // Signed distance to the breathing edge, in fractions of the bubble size (negative inside).
            float Edge(float2 p, float t)
            {
                float2 q = p / _Size.xy;
                float2 ring = normalize(q + 1e-5);
                float n = MedFbm3(float3(ring * 1.7, t * 0.05));
                float ripple = MedNoise3(float3(ring * 4.3 + 7.0, t * 0.12));
                float edge = (0.86 + 0.32 * n + 0.07 * ripple) * lerp(0.45, 1.0, _Open);
                return length(q) - edge;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 p = input.p;
                float s = Edge(p, t);
                float core = smoothstep(0.012, -0.012, s);

                // A slowly turning field of dots, one per cell.
                float turn = t * _Turn;
                float2 g = Rotate(p, turn) / _Cell;
                float2 id = floor(g);
                float2 f = frac(g) - 0.5;
                float h = Hash(id), h2 = Hash(id + 17.31), h3 = Hash(id + 41.7);
                float2 centre = Rotate((id + 0.5) * _Cell, -turn);
                float cs = Edge(centre, t);

                // Shells of dots leave the edge and swell outward, then fade, like heat haze.
                float reach = max(_Reach * _Open, 1e-3);
                float out01 = saturate(cs / reach);
                float wave = frac(cs * _Shells / reach - t * _ShellSpeed + h * 0.25);
                float pulse = smoothstep(0.0, 0.25, wave) * (1.0 - wave);
                float size = pow(1.0 - out01, 1.5) * lerp(0.3, 1.0, pulse) * lerp(0.65, 1.0, h);
                // Further out, fewer dots survive.
                size *= step(h2, lerp(1.0, 0.2, out01)) * step(-0.04, cs);

                // Each dot drifts outward with its shell and spins on its own.
                float2 outward = Rotate(normalize(centre + 1e-5), turn);
                f -= outward * (wave - 0.5) * 0.16;
                float spin = h3 * 6.2832 + t * lerp(0.25, 0.7, h) * (h2 > 0.5 ? 1.0 : -1.0);
                f = Rotate(f, spin);
                float r = 0.42 * size;
                float d = length(max(abs(f) - r * 0.5, 0.0)) - r * 0.5;
                float aa = max(fwidth(d), 1e-4);
                float dotAlpha = size > 0.001 ? smoothstep(aa, -aa, d) : 0.0;

                // A few dots carry the reflection space's ink.
                bool ink = h3 > 1.0 - _InkDots && cs > 0.02;
                half3 dotColor = ink ? _InkColor.rgb : _PaperColor.rgb;
                // The paper darkens a touch toward its edge, like wet ink on a page.
                half3 paper = lerp(_PaperColor.rgb, _PaperColor.rgb * 0.92, smoothstep(-0.12, 0.0, s));

                half alpha = max(core, dotAlpha);
                half3 color = core >= dotAlpha ? paper : dotColor;
                return half4(color, alpha * smoothstep(0.0, 0.35, _Open));
            }
            ENDHLSL
        }
    }
}
