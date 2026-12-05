#ifndef CAPSTONE_WATER_LIGHT_INCLUDED
#define CAPSTONE_WATER_LIGHT_INCLUDED
// Light beads in the water (World/Water/WaterLights), the look of the shader showcase (Assets/ShaderShowcase):
// the water is lit from inside by a few travelling beads, and their glow is cut into clean rings.
// Included by ClearWater.hlsl. With no beads (_WaterBeadCount 0) only the daylight body is left.
#define WATER_BEAD_MAX 16
float4 _WaterBead[WATER_BEAD_MAX];        // xyz position, w how far it lights
float4 _WaterBeadColor[WATER_BEAD_MAX];   // rgb colour * strength
float _WaterBeadCount;
float _WaterMirrorPass;                   // 1 while a mirror pool renders its view (no depth texture there)

// Light scattered towards the eye between t0 and t1: the integral of 1 / distance^2 along the ray, per bead.
half3 WgGlow(float3 ro, float3 rd, float t0, float t1)
{
    half3 sum = 0;
    [loop] for (int b = 0; b < (int)_WaterBeadCount; b++)
    {
        float3 q = ro - _WaterBead[b].xyz;
        float m = dot(rd, q);
        float h2 = max(dot(q, q) - m * m, 0.06);
        float reach = _WaterBead[b].w;
        if (h2 > reach * reach) continue;
        float h = sqrt(h2);
        half edge = 1 - h2 / (reach * reach);
        sum += _WaterBeadColor[b].rgb * (atan((t1 + m) / h) - atan((t0 + m) / h)) / h * edge;
    }
    return sum * 0.35;
}

// Cut into rings, keeping a little of the soft falloff.
half3 WgRings(half3 glow) { return lerp(glow, floor(glow * 4 + 0.35) / 4, 0.75); }

// Light of the beads on a surface point, and where the strongest one stands.
half3 WgSurface(float3 p, float3 n, inout float3 toLight)
{
    half3 sum = 0;
    float strongest = 0.02;
    [loop] for (int b = 0; b < (int)_WaterBeadCount; b++)
    {
        float3 d = _WaterBead[b].xyz - p;
        float u = dot(d, d) / (_WaterBead[b].w * _WaterBead[b].w);
        if (u >= 1) continue;
        float w = 1 - u;
        float k = w * w / (1 + 9 * u);
        sum += _WaterBeadColor[b].rgb * k;
        if (k > strongest && dot(n, d) > 0) { strongest = k; toLight = normalize(d); }
    }
    return sum;
}

// How bright the body and its rim are: full in daylight; in the dark caves only what the beads (and glow creatures) give.
half WgLit(half3 surface, half3 cave, half dark)
{
    half night = 0.14 + saturate(dot(surface, half3(0.4, 0.4, 0.2)) * 1.6 + dot(cave, half3(0.3, 0.3, 0.3)) * 0.5);
    return lerp(1, night, dark);
}

// The showcase water's body: clear and bright where it is thin, deep colour where it is thick.
half3 WgBody(half3 behind, half3 shallow, half3 deep, half band, half lit, half3 glow)
{
    return lerp(behind * shallow, deep * lit, band * 0.6 + 0.12) + WgRings(glow) * lerp(shallow, 1, 0.45);
}

// Stepped rim and one hard highlight, as in the showcase.
half3 WgRim(half3 rimColour, float3 n, float3 rd, float3 toLight, half lit)
{
    float f = pow(1 - saturate(dot(n, -rd)), 3);
    half3 c = rimColour * lit * (step(0.5, f) * 0.5 + f * 0.15);
    float3 h = normalize(-rd + normalize(toLight + float3(0.1, 0.6, 0.1)));
    return c + step(0.991, dot(n, h)) * 0.95 * saturate(lit * 1.5);
}
#endif
