// The reverse waterfall (World/ReverseWaterfall): a tube mesh round a curve, water flowing UP it.
// Mesh: uv.x = 0..1 round the tube, uv.y = metres along it (from the pool), uv2.x = tube radius, tangent.xyz = the
// curve's direction. Each fragment intersects the view ray with the local round column (centre = vertex - normal *
// radius, axis = tangent) to know how much water it crosses and where the near surface is (camera inside works too),
// then: refracted opaque picture, colour stepping darker in bands with thickness, bright streaks and swells running
// upwards, a hard rim and a soft fade where it meets rock (scene depth). Not fogged: it glows in the dark caves.
Shader "Hidden/Capstone/Before/RisingWater"
{
    Properties
    {
        _Shallow ("Shallow Colour", Color) = (0.3, 0.98, 1.0, 1)
        _Deep ("Deep Colour", Color) = (0.0, 0.2, 0.34, 1)
        [HDR] _Glow ("Glow", Color) = (0.3, 1.8, 2.2, 1)
        _Bands ("Depth Bands", Range(1, 8)) = 3
        _Speed ("Flow Speed (m/s)", Float) = 6
        _Refraction ("Refraction", Range(0, 0.2)) = 0.06
        _Wobble ("Wobble", Range(0, 0.5)) = 0.16
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Glow;
                float _Bands, _Speed, _Refraction, _Wobble;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 centreWS : TEXCOORD1;
                float3 axisWS : TEXCOORD2;
                float4 uv : TEXCOORD3;      // round, along, radius, swell
                float4 screen : TEXCOORD4;
            };

            // Swells that climb the column: the radius breathes as they pass.
            float Swell(float along, float round)
            {
                float t = _Time.y;
                return sin(along * 0.55 - t * _Speed * 0.55 + round * 6.283) * 0.5 + sin(along * 1.7 - t * _Speed * 1.7 + 1.3) * 0.35;
            }

            V vert(A i)
            {
                V o;
                float radius = i.uv2.x;
                float3 centre = i.positionOS.xyz - i.normalOS * radius;
                float swell = Swell(i.uv.y, i.uv.x);
                float r = radius * (1 + _Wobble * swell);
                float3 p = centre + i.normalOS * r;
                o.positionWS = TransformObjectToWorld(p);
                o.centreWS = TransformObjectToWorld(centre);
                o.axisWS = normalize(TransformObjectToWorldDir(i.tangentOS.xyz));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(i.uv, r, swell);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag(V i) : SV_Target
            {
                float3 ro = GetCameraPositionWS();
                float3 rd = normalize(i.positionWS - ro);
                float2 screen = i.screen.xy / i.screen.w;
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float sceneT = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams) / max(dot(rd, forward), 0.05);

                // Ray against the local round column.
                float3 a = i.axisWS;
                float3 w = ro - i.centreWS;
                float3 rdp = rd - a * dot(rd, a), wp = w - a * dot(w, a);
                float A2 = max(dot(rdp, rdp), 1e-5), B = 2 * dot(wp, rdp), C = dot(wp, wp) - i.uv.z * i.uv.z;
                float disc = B * B - 4 * A2 * C;
                bool inside = C < 0;
                if (disc < 0 && !inside) discard;
                float h = sqrt(max(disc, 0));
                float tNear = inside ? 0 : (-B - h) / (2 * A2);
                float tFar = (-B + h) / (2 * A2);
                tFar = min(tFar, sceneT);
                if (tFar <= tNear) discard;
                float thickness = tFar - tNear;
                float3 hit = ro + rd * tNear;
                float3 n = inside ? -rd : normalize(wp + rdp * tNear);
                float facing = saturate(dot(n, -rd));

                // The flow: streaks and knots of light running up the column.
                float round = i.uv.x, along = i.uv.y, t = _Time.y;
                float flow = along - t * _Speed;
                float streak = Noise(float2(round * 18, flow * 0.35)) * Noise(float2(round * 7 + 3, flow * 0.9));
                streak = step(0.42, streak);
                float knots = step(0.86, Noise(float2(round * 9 + 11, flow * 1.6)));
                float swell = saturate(i.uv.w * 0.7 + 0.3);

                float3 nView = mul((float3x3)UNITY_MATRIX_V, n);
                half3 background = SampleSceneColor(screen - nView.xy * _Refraction * saturate(thickness));
                float band = floor(saturate(thickness / (i.uv.z * 2.2)) * _Bands) / _Bands;
                half3 color = lerp(background * _Shallow.rgb, _Deep.rgb, band * 0.85);
                color += _Glow.rgb * (streak * 0.35 + knots * 0.5) * (0.4 + 0.6 * swell);
                color += _Glow.rgb * band * 0.12;
                if (!inside)
                {
                    float rim = pow(1 - facing, 3);
                    color += _Glow.rgb * (step(0.5, rim) * 0.4 + rim * 0.2);
                }
                half fade = inside ? 1 : saturate((sceneT - tNear) / 0.4) * saturate(thickness / 0.1);
                return half4(color * fade, fade);
            }
            ENDHLSL
        }
    }
}
