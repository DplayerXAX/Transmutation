// NOTE 2026-12-02: the lakes use the plain toon branch (Lake); the rest of this describes the drops and the older clear look.
// Clear water hanging under the cave rock (World/HangingLake) and its drops. It is laid over the real picture with very
// little coverage, so the rock stays sharp through it and the water fades out with no edge of its own: towards its rim,
// and wherever it comes close to rock (scene depth). The floor below lies mirrored in its surface (MirrorPool renders _MirrorTex for the nearest
// lake). The mesh carries how thick the water is (uv2.x): the view ray is bent in and walked through it for a light
// absorption and thin moving webs of light inside. uv.x = metres to the nearest pendant, uv.y = 0 at the rim .. 1 inside.
// _Tips: world x, z, seconds since a drop left, for rings across the surface. Not fogged. Needs the URP Depth Texture.
// Clear look since 2026-11-29, cleaned 2026-11-30: no dark fill, the webs of light and the highlight come from the
// cave's glowing lights (CaveReveal via ClearWater.hlsl), light teal-green absorption
// (earlier cyan version in Backups/water-look-2026-11-29).
Shader "Capstone/Cave/HangingWater"
{
    Properties
    {
        _Tint("Clear Tint", Color) = (0.78, 0.95, 1, 1)
        _Deep("Depth Colour", Color) = (0.08, 0.24, 0.2, 1)
        [HDR] _Caustic("Light", Color) = (0.3, 1.1, 1.25, 1)
        _Absorb("Absorption", Range(0, 3)) = 0.3
        _WebScale("Webs Per Metre", Float) = 0.2
        _Speed("Speed", Float) = 0.3
        _Mirror("Mirror Strength", Range(0, 2)) = 1.3
        _MirrorOn("Has Mirror Image", Float) = 0
        _Solid("Whole Body (drops)", Float) = 0
        _SolidThickness("Whole Body Thickness", Float) = 0.14
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #define STEPS 3
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../World/Resources/ClearWater.hlsl"
            TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex);
            float4 _Tips[6];
            int _TipCount;
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Deep, _Caustic;
                float _Absorb, _WebScale, _Speed, _Mirror, _MirrorOn, _Solid, _SolidThickness;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 uv : TEXCOORD2; float4 screen : TEXCOORD3; };

            V vert(A i)
            {
                V o;
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float t = _Time.y * 0.5;
                p.y += sin(p.x * 0.6 + t) * sin(p.z * 0.7 - t * 0.8) * 0.025 * i.uv.y * (1 - _Solid);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = float4(i.uv, i.uv2);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float Web(float2 uv, float time)
            {
                const float TAU = 6.28318;
                float2 p = frac(uv) * TAU - 250.0;
                float2 q = p;
                float c = 1.0;
                for (int n = 0; n < 3; n++)
                {
                    float s = time * (1.0 - 3.5 / (n + 1));
                    q = p + float2(cos(s - q.x) + sin(s + q.y), sin(s - q.y) + cos(s + q.x));
                    c += 1.0 / length(float2(p.x / (sin(q.x + s) / 0.005), p.y / (cos(q.y + s) / 0.005)));
                }
                c = 1.17 - pow(c / 3.0, 1.4);
                return saturate(pow(abs(c), 10.0));
            }

            // The lake: plain toon water like the rest (2026-12-02): an even teal body in two depth steps, a thin calm line
            // where it ends, one clean ring from each drop that leaves. No webs, mirror or highlight patches.
            half4 Lake(V i)
            {
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float3 n = normalize(i.normalWS);
                if (dot(n, view) < 0) n = -n;
                float3 p = i.positionWS;
                half facing = saturate(dot(n, view));
                float2 screen = i.screen.xy / i.screen.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                float eye = -TransformWorldToView(p).z;
                // One step of depth, softened just enough not to alias.
                half deep = smoothstep(0.33, 0.36, i.uv.z);
                half3 shallow = half3(0.05, 0.3, 0.34), body = half3(0.02, 0.17, 0.24);
                half lit = 0.45;
                float3 toLight;
                half3 caves = CwCaveLights(p, toLight);
                lit += 0.55 * saturate(dot(caves, half3(0.33, 0.34, 0.33)));
                half3 color = lerp(shallow, body, deep) * lit;
                half cover = lerp(0.35, 0.6, deep);
                // Rim line, and the same on the pendants' silhouettes.
                half edge = smoothstep(0.18, 0.28, i.uv.y) * (1 - smoothstep(0.38, 0.48, i.uv.y));
                half rim = step(0.72, pow(1 - facing, 2)) * smoothstep(0.5, 0.8, i.uv.y);
                half3 line_ = half3(0.2, 0.75, 0.85) * lit;
                color += line_ * (edge * 0.35 + rim * 0.4);
                for (int k = 0; k < _TipCount; k++)
                {
                    float d = length(p.xz - _Tips[k].xy), front = _Tips[k].z * 1.1;
                    float w = fwidth(d) + 0.015;
                    color += line_ * (1 - smoothstep(w, w * 2, abs(d - front))) * exp(-_Tips[k].z * 1.8) * 0.7;
                }
                half nearRock = smoothstep(0, 0.25, sceneEye - eye);
                half fade = smoothstep(0.05, 0.3, i.uv.y) * nearRock;
                return half4(color * cover * fade, cover * fade);
            }

            half4 frag(V i) : SV_Target
            {
                if (_Solid < 0.5) return Lake(i);
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float3 n = normalize(i.normalWS);
                if (dot(n, view) < 0) n = -n;
                float t = _Time.y;
                float inner = lerp(i.uv.y, 1, _Solid);
                float3 p = i.positionWS;
                n = normalize(n + float3(sin(p.x * 2.3 + t * 0.7) + sin(p.z * 3.1 - t * 0.6), 0,
                                         cos(p.z * 2.7 + t * 0.6) + sin(p.x * 1.9 + t * 0.5)) * 0.012 * inner);

                // Rings from the tips drops have just left.
                float2 ring = 0;
                for (int k = 0; k < _TipCount; k++)
                {
                    float2 to = p.xz - _Tips[k].xy;
                    float d = length(to) + 0.001, front = _Tips[k].z * 1.3;
                    ring += to / d * sin((d - front) * 13.0) * exp(-abs(d - front) * 3.0) * exp(-_Tips[k].z * 1.4) * 0.012;
                }

                float thickness = lerp(i.uv.z, _SolidThickness, _Solid);
                float3 ray = refract(-view, n, 0.75);
                if (dot(ray, ray) < 0.01) ray = -view;
                float path = min(thickness / max(abs(ray.y), 0.22), thickness * 3.5 + 0.2);

                float webs = 0;
                for (int k = 0; k < STEPS; k++)
                {
                    float s = (k + 0.5) / STEPS * path;
                    float3 q = p + ray * s;
                    float2 w = q.xz + float2(0.35, 0.2) * q.y;
                    w = float2(w.x * 0.8 - w.y * 0.6, w.x * 0.6 + w.y * 0.8);
                    w += float2(sin(w.y * 0.31 + 1.3) + sin(w.y * 0.13), cos(w.x * 0.27) + sin(w.x * 0.11 + 2.1)) * 2.4;
                    webs += Web(w * _WebScale, t * _Speed + 23.0);
                }
                webs = webs / STEPS * (1 - exp(-path * 2.5));

                float3 absorbed = exp(-_Absorb * path * float3(1.0, 0.25, 0.4));
                float2 screen = i.screen.xy / i.screen.w;
                half glow = lerp(lerp(0.3, 1.0, exp(-i.uv.x * 0.3)), 1.0, _Solid);
                half facing = saturate(dot(n, view));
                // The curled rim would catch the most: it stays calm so the edge does not draw itself.
                half fresnel = pow(1 - facing, 3) * lerp(smoothstep(0.25, 0.9, i.uv.y), 1, _Solid);

                // Clean: only a faint depth tint (no dark fill); the webs of light take the colour of the glows near
                // the water (CaveReveal lights: creatures, the baton), so they ripple only where light reaches.
                half3 webLight = CwCausticLight(p, _Caustic.rgb) + _Caustic.rgb * 0.08;
                half3 color = _Deep.rgb * (1 - absorbed.g) * 0.3 + webLight * webs * glow * 0.5;
                half cover = (1 - absorbed.g * (_Tint.r + _Tint.g + _Tint.b) / 3) * 0.5;
                if (_MirrorOn > 0.5)
                {
                    half3 mirror = SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, screen + n.xz * 0.02 + ring * 1.5).rgb;
                    half amount = 0.45 + 0.55 * fresnel;
                    color += mirror * _Mirror * amount;
                    cover = 1 - (1 - cover) * (1 - amount * 0.6);
                }
                color += webLight * fresnel * lerp(0.08, 0.5, _Solid) * glow;
                float3 toLight;
                half3 lightColour = CwLightAt(p, toLight);
                // Broad soft highlight from the strongest light nearby (no point-like dots).
                color += lightColour * CwSoftHighlight(n, normalize(i.normalWS) * (dot(i.normalWS, view) < 0 ? -1 : 1), view, toLight, 0.55) * glow;
                cover = lerp(cover, 0.15 + fresnel * 0.5, _Solid);

                // No edge: it thins away towards the rim and as it nears the rock behind it.
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                float eye = -TransformWorldToView(p).z;
                half nearRock = saturate((sceneEye - eye) / 0.6);
                half fade = lerp(smoothstep(0.02, 0.8, i.uv.y) * (1 - exp(-thickness * 6.0)) * nearRock * nearRock * (3 - 2 * nearRock), 1, _Solid);
                // Seen edge-on, the body's outline dissolves too.
                fade *= lerp(smoothstep(0.04, 0.42, facing), 1, _Solid);
                color *= fade;
                half alpha = saturate(cover) * fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
