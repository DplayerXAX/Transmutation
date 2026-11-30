Shader "Capstone/Echo Sight"
{
    // Full-screen "echo" view used by EchoSightFeature.
    // Pass 0 (Composite): inside the echo radius the world becomes glowing outlines on black, with a faint
    //                     surface fill and a sonar ring sweeping outwards. Outside the radius: black.
    // Pass 1 (Creature):  drawn per creature renderer on top, additive rim glow; dimmer where a wall hides it.
    // Driven by globals set by EchoSight.cs: _EchoOrigin, _EchoParams, _EchoPulse, _EchoScan.
    // Scan mode (_EchoScan.w = 1): only what the wave has passed is shown, and it fades back to the normal view.
    Properties
    {
        [Header(Lines)]
        [HDR] _LineColor ("Line Color", Color) = (1.0, 0.3, 0.85, 1)
        _LineIntensity ("Line Intensity", Range(0, 8)) = 3
        _Thickness ("Line Thickness (pixels)", Range(0.5, 3)) = 1
        _DepthSensitivity ("Depth Edge Sensitivity", Range(0, 200)) = 40
        _NormalSensitivity ("Normal Edge Sensitivity", Range(0, 10)) = 2.5
        _EdgeThreshold ("Edge Threshold", Range(0, 1)) = 0.25
        _FarLineDim ("Line Dimming At Edge Of Range", Range(0, 1)) = 0.35

        [Header(Surfaces)]
        _FillColor ("Surface Fill Color", Color) = (0.45, 0.15, 0.65, 1)
        _FillIntensity ("Surface Fill Intensity", Range(0, 2)) = 0.3
        _FillFarDim ("Surface Fill Dimming At Edge Of Range", Range(0, 1)) = 0.5

        [Header(Contours On Smooth Walls)]
        [HDR] _RingColor ("Contour Color", Color) = (0.6, 0.35, 1, 1)
        _RingSpacing ("Distance Ring Spacing (m)", Range(0.5, 20)) = 4
        _RingIntensity ("Distance Ring Intensity", Range(0, 4)) = 0.7
        _HeightSpacing ("Height Line Spacing (m)", Range(0.25, 20)) = 2
        _HeightIntensity ("Height Line Intensity", Range(0, 4)) = 0.6
        _ContourWidth ("Contour Width (pixels)", Range(0.5, 4)) = 1.2
        _BackgroundColor ("Background (Out Of Range)", Color) = (0.008, 0.004, 0.016, 1)
        _NearKeep ("Real Colors Kept Up Close", Range(0, 1)) = 0.35
        _SceneGain ("Scene Detail Boost In Range", Range(0, 10)) = 3
        _SceneTint ("Scene Detail Tint Toward Line Color", Range(0, 1)) = 0.45

        [Header(Pulse)]
        [HDR] _PulseColor ("Pulse Color", Color) = (0.75, 0.85, 1, 1)
        _PulseWidth ("Pulse Width (m)", Range(0.1, 10)) = 1.5
        _PulseWash ("Pulse Surface Wash", Range(0, 1)) = 0.12

        [Header(Creatures)]
        [HDR] _CreatureColor ("Creature Color", Color) = (1, 0.55, 0.2, 1)
        _CreatureIntensity ("Creature Intensity", Range(0, 8)) = 2.5
        _CreatureFill ("Creature Body Fill", Range(0, 1)) = 0.2
        _CreatureHiddenDim ("Creature Behind Walls", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _LineColor, _FillColor, _BackgroundColor, _PulseColor, _CreatureColor, _RingColor;
        float _FillFarDim, _RingSpacing, _RingIntensity, _HeightSpacing, _HeightIntensity, _ContourWidth;
        float _LineIntensity, _Thickness, _DepthSensitivity, _NormalSensitivity, _EdgeThreshold, _FarLineDim;
        float _FillIntensity, _NearKeep, _PulseWidth, _PulseWash, _SceneGain, _SceneTint;
        float _CreatureIntensity, _CreatureFill, _CreatureHiddenDim;
        CBUFFER_END

        float4 _EchoOrigin; // xyz: where the echo comes from (the player's eye)
        float4 _EchoParams; // x: current radius, y: near radius, z: on/off blend, w: full radius
        float4 _EchoPulse;  // x: pulse front radius, y: pulse strength
        float4 _EchoScan;   // x: seconds since the scan, y: wave speed (m/s), z: hold seconds, w: 1 = scan mode

        bool ScanMode() { return _EchoScan.w > 0.5; }

        float IsSky(float raw)
        {
            #if UNITY_REVERSED_Z
                return raw <= 0.000001;
            #else
                return raw >= 0.999999;
            #endif
        }

        float EyeDepthRaw(float raw)
        {
            return IsSky(raw) > 0.5 ? 1e4 : LinearEyeDepth(raw, _ZBufferParams);
        }

        // How much of the echo shows at this distance (1 = all).
        // Continuous: 1 inside the current radius, fading out at its border.
        // Scan: lights up as the wave passes, holds, then fades back to the normal view.
        float Reveal(float dist)
        {
            if (ScanMode())
            {
                float passed = _EchoScan.x - dist / max(_EchoScan.y, 0.01);
                float hold = max(_EchoScan.z, 0.01);
                float range = 1.0 - smoothstep(_EchoParams.w * 0.85, _EchoParams.w, dist);
                return smoothstep(0.0, 0.12, passed) * (1.0 - smoothstep(hold * 0.4, hold, passed)) * range;
            }
            float r = max(_EchoParams.x, 0.001);
            return 1.0 - smoothstep(r * 0.75, r, dist);
        }

        float PulseRing(float dist)
        {
            float x = (dist - _EchoPulse.x) / max(_PulseWidth, 0.01);
            return exp(-x * x) * _EchoPulse.y;
        }
        ENDHLSL

        // ---------------------------------------------------------------- 0: Composite
        Pass
        {
            Name "Composite"
            Cull Off ZWrite Off ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Composite

            half4 Composite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float blend = saturate(_EchoParams.z);
                if (blend <= 0.001) return scene;

                float raw = SampleSceneDepth(uv);
                if (IsSky(raw) > 0.5)
                    return ScanMode() ? scene : lerp(scene, half4(_BackgroundColor.rgb, scene.a), blend);

                float3 wp = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float dist = distance(wp, _EchoOrigin.xyz);
                float reveal = Reveal(dist);
                float range01 = saturate(dist / max(_EchoParams.w, 0.001));

                // Edges: depth Laplacian (relative, so flat slopes don't light up) + normal change.
                float2 px = _Thickness / _ScaledScreenParams.xy;
                float2 uvL = uv - float2(px.x, 0), uvR = uv + float2(px.x, 0);
                float2 uvD = uv - float2(0, px.y), uvU = uv + float2(0, px.y);
                float dC = EyeDepthRaw(raw);
                float dL = EyeDepthRaw(SampleSceneDepth(uvL));
                float dR = EyeDepthRaw(SampleSceneDepth(uvR));
                float dD = EyeDepthRaw(SampleSceneDepth(uvD));
                float dU = EyeDepthRaw(SampleSceneDepth(uvU));
                float lap = (abs(dL + dR - 2 * dC) + abs(dD + dU - 2 * dC)) / max(dC, 0.01);
                float depthEdge = min(lap, 1.0) * _DepthSensitivity;

                float3 nC = SampleSceneNormals(uv);
                float normalEdge = (1 - dot(nC, SampleSceneNormals(uvL))) + (1 - dot(nC, SampleSceneNormals(uvR)))
                                 + (1 - dot(nC, SampleSceneNormals(uvD))) + (1 - dot(nC, SampleSceneNormals(uvU)));
                normalEdge *= _NormalSensitivity;

                float edge = smoothstep(_EdgeThreshold, _EdgeThreshold + 0.35, max(depthEdge, normalEdge));

                // Surface fill lit as if the echo were a light at the player: smooth cave walls get real shading
                // (walls turned away go dark), so their shape reads even where no edge line is found.
                float3 toOrigin = normalize(_EchoOrigin.xyz - wp);
                float lit = saturate(dot(nC, toOrigin));
                float3 fill = _FillColor.rgb * _FillIntensity * (0.15 + 0.85 * lit * lit)
                            * (1 - _FillFarDim * range01);

                // Contours: rings at equal distance from the player (show floors and ceilings) and level lines at
                // equal height (wrap round walls), anti-aliased in screen space.
                float ringD = dist / _RingSpacing;
                float ringLine = 1 - saturate(abs(frac(ringD + 0.5) - 0.5) / max(fwidth(ringD) * _ContourWidth, 1e-4));
                float heightD = wp.y / _HeightSpacing;
                float heightLine = 1 - saturate(abs(frac(heightD + 0.5) - 0.5) / max(fwidth(heightD) * _ContourWidth, 1e-4));
                float3 contours = _RingColor.rgb * (ringLine * _RingIntensity + heightLine * _HeightIntensity)
                                * (0.35 + 0.65 * lit) * (1 - 0.5 * range01);

                float ring = PulseRing(dist);
                float lineFade = lerp(1.0, 1.0 - _FarLineDim, range01);
                float3 lines = edge * (_LineColor.rgb * _LineIntensity * lineFade + _PulseColor.rgb * ring * 2.0);
                float3 wash = _PulseColor.rgb * ring * _PulseWash;

                // The world's own detail (line-art shading, glows) brightened and tinted, so nothing it already
                // shows is lost; the echo only adds to it.
                float lum = dot(scene.rgb, float3(0.2126, 0.7152, 0.0722));
                float3 detail = lerp(scene.rgb, lum * _LineColor.rgb, _SceneTint) * _SceneGain * (1 - 0.4 * range01);

                float near = 1 - smoothstep(_EchoParams.y * 0.5, _EchoParams.y, dist);
                // A scan's wave front shows a little ahead of what it has lit up.
                float shown = ScanMode() ? max(reveal, saturate(ring)) : reveal;
                float3 echo = _BackgroundColor.rgb + (detail + fill + contours + lines + wash) * shown
                            + scene.rgb * near * _NearKeep;

                // A scan only covers what the wave has touched (and not yet faded); the rest stays the normal view.
                float amount = ScanMode() ? shown : blend;
                return half4(lerp(scene.rgb, echo, amount), scene.a);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 1: Creature glow
        Pass
        {
            Name "Creature"
            Cull Back ZWrite Off ZTest Always
            Blend One One

            HLSLPROGRAM
            #pragma vertex CreatureVert
            #pragma fragment CreatureFrag

            struct EchoAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct EchoVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            EchoVaryings CreatureVert(EchoAttributes v)
            {
                EchoVaryings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 CreatureFrag(EchoVaryings i) : SV_Target
            {
                float dist = distance(i.positionWS, _EchoOrigin.xyz);
                float reveal = Reveal(dist);
                if (reveal <= 0.001) return 0;

                // Manual occlusion test against the camera depth texture: hidden parts still show, dimmer.
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float sceneEye = EyeDepthRaw(SampleSceneDepth(uv));
                float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float hidden = step(sceneEye + 0.15, fragEye);

                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                float rim = pow(1 - saturate(abs(dot(n, v))), 2.0);
                float glow = (_CreatureFill + rim) * lerp(1.0, _CreatureHiddenDim, hidden);
                float ring = PulseRing(dist);

                float3 c = (_CreatureColor.rgb * _CreatureIntensity + _PulseColor.rgb * ring) * glow;
                return half4(c * reveal * saturate(_EchoParams.z), 0);
            }
            ENDHLSL
        }
    }
}
