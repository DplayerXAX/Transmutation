#ifndef CAPSTONE_CLEAR_WATER_INCLUDED
#define CAPSTONE_CLEAR_WATER_INCLUDED
// Shared pieces of the clear water look (GravityWater, RisingWater, cave HangingWater), 2026-11-29:
// a golden caustic net, small ripple normals, a crisp sparkle, the clear body (Clarity / Tint Colour / Tint Depth)
// and the light source: the sun above ground, the glow creatures' reveal lights in the dark caves.
// Needs Lighting.hlsl included before it (GetMainLight).

// Regional colour (World/Water/WaterRegionTint sets these; count 0 = none). rgb = tint, a = how much.
float4 _CwRegionAt[8];     // centre, radius
float4 _CwRegionTint[8];   // tint, strength
float _CwRegionCount;

half4 CwRegion(float3 p)
{
    half3 sum = 0; half total = 0, strength = 0;
    for (int k = 0; k < (int)_CwRegionCount; k++)
    {
        half w = 1 - smoothstep(0.6, 1.15, length((p - _CwRegionAt[k].xyz) * float3(1, 1.4, 1)) / _CwRegionAt[k].w);
        sum += _CwRegionTint[k].rgb * w; strength += _CwRegionTint[k].a * w; total += w;
    }
    return total > 0.001 ? half4(sum / total, strength / max(total, 1)) : half4(1, 1, 1, 0);
}

// A water colour pulled towards the region's tint, keeping its brightness.
half3 CwTint(half3 c, half4 region)
{
    half lum = dot(c, half3(0.3, 0.55, 0.15)), tl = max(dot(region.rgb, half3(0.3, 0.55, 0.15)), 0.05);
    return lerp(c, region.rgb * (lum / tl), region.a);
}

// What shallow water multiplies the ground by: wet and a little darker, with a hint of the region.
half3 CwWet(half4 region) { return lerp(half3(0.78, 0.92, 0.92), region.rgb * 0.95, region.a * 0.5); }

float2 CwHash2(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453);
}

// Moving cells: small where two cells meet (second nearest minus nearest point distance).
float CwCells(float2 p, float t)
{
    float2 i = floor(p), f = frac(p);
    float f1 = 8, f2 = 8;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 o = 0.5 + 0.42 * sin(t + 6.2831 * CwHash2(i + g));
        float d = length(g + o - f);
        if (d < f1) { f2 = f1; f1 = d; }
        else if (d < f2) f2 = d;
    }
    return f2 - f1;
}

// Caustic net at a plane coordinate (already scaled). Two layers drift apart and are min-blended, so the lines
// cross and dance. The colour channels take the lines at slightly different widths: warm fringes, a cheap
// chromatic split. Returns 0..1 per channel; multiply by the gold colour.
half3 CwCaustics(float2 q, float t)
{
    float a = CwCells(q + float2(t * 0.11, t * 0.07), t * 0.9);
    float b = CwCells(q * 1.31 + float2(-t * 0.08, t * 0.12) + 3.1, t * 1.15 + 1.7);
    float e = min(a, b);
    half3 c = half3(1 - smoothstep(0.0, 0.17, e), 1 - smoothstep(0.0, 0.12, e), 1 - smoothstep(0.0, 0.07, e));
    return c * c;
}

// Small gentle ripples: four short waves bend the normal (world space, no textures).
float3 CwRipple(float3 p, float3 n, float t, float strength)
{
    const float3 k1 = float3(1.9, 0.4, 1.1), k2 = float3(-1.3, 0.9, 2.2), k3 = float3(3.7, -1.2, -2.6), k4 = float3(-4.6, 2.1, 3.3);
    float3 g = k1 * cos(dot(p, k1) + t * 1.3) + k2 * cos(dot(p, k2) - t * 1.1)
             + k3 * cos(dot(p, k3) + t * 2.1) * 0.5 + k4 * cos(dot(p, k4) - t * 2.6) * 0.35;
    g -= n * dot(g, n);
    return normalize(n - g * strength);
}

// How much light gets through this many metres of water: red goes first, green last (light teal-green).
half3 CwTransmit(float metres, float absorb)
{
    return exp(-metres * absorb * float3(0.06, 0.02, 0.03));
}

// Crisp white sun sparkle on a rippled surface (0..1).
half CwSparkle(float3 n, float3 toEye, float3 toSun, float sharp)
{
    float s = dot(n, normalize(toEye + toSun));
    return smoothstep(1 - 0.004 * sharp, 1 - 0.001 * sharp, s);
}

// ---------------- Clean clear body (2026-11-30) ----------------

// The water's body: "refracted" is the opaque picture seen through it. Returns the colour to cover the frame with,
// and how much it covers: Clarity of the frame behind shows straight through (so other water, drops and creatures stay
// visible and nothing dark or grey is laid over them); deeper water covers more and tints towards tintColor.
// No scattered fill colour: clear water does not glow grey.
half3 CwClearBody(half3 refracted, float thickness, half3 tintColor, float tintDepth, float clarity, out half cover)
{
    half depth = 1 - exp(-thickness / max(tintDepth, 0.1));
    cover = saturate((1 - clarity) * (0.4 + 0.6 * depth) + depth * 0.45);
    return refracted * lerp(half3(1, 1, 1), tintColor, depth);
}

// ---------------- Light: sun above ground, glow creatures in the dark caves ----------------

#include "../CaveReveal.hlsl"
#include "WaterLight.hlsl"
float _CaveDarkness;   // 0 above ground .. 1 in the dark caves (World/CaveReveal sets it from DarkTunnels.Darkness)

bool CwInCave() { return _CaveDarkness > 0.5; }

// Sum of the cave reveal lights reaching a point (colour * strength), and the direction to the strongest.
half3 CwCaveLights(float3 p, out float3 toLight)
{
    half3 sum = 0;
    float best = 0;
    toLight = float3(0, 1, 0);
    int count = (int)_CaveRevealCount;
    [loop] for (int i = 0; i < count; i++)
    {
        float3 d = _CaveReveal[i].xyz - p;
        float dist = length(d);
        float u = saturate(dist / max(_CaveReveal[i].w, 0.01));
        float k = (1 - u * u);
        k = k * k * _CaveRevealTint[i].a;
        sum += _CaveRevealTint[i].rgb * k;
        if (k > best) { best = k; toLight = d / max(dist, 0.001); }
    }
    return sum;
}

// Light for highlights at a point: the sun above ground, the strongest nearby glow in the caves.
half3 CwLightAt(float3 p, out float3 toLight)
{
    Light sun = GetMainLight();
    float3 cave;
    half3 caveLight = CwCaveLights(p, cave);
    toLight = normalize(lerp(sun.direction, cave, _CaveDarkness));
    return lerp(half3(1, 1, 1), saturate(caveLight * 1.5), _CaveDarkness);
}

// Colour of the cave water's webs of light at a point: the given colour in daylight; in the caves soft cyan, only near glowing lights.
half3 CwCausticLight(float3 p, half3 gold)
{
    if (_CaveDarkness < 0.001) return gold;
    float3 dir;
    half3 cave = CwCaveLights(p, dir);
    half3 caveCaustic = cave * half3(0.45, 1.0, 1.0) * 1.4;
    return lerp(gold, caveCaustic, _CaveDarkness);
}

// ---------------- Soft light, Tyndall shafts, rainbow dapples, soft foam (2026-11-30) ----------------

float _WaterShaftSteps;   // set by GraphicsQuality: 10 High, 5 Medium, 0 Low (no shafts)

// Broad soft highlight instead of tight sparkle dots: a wide GGX lobe (softness 0..1 = roughness), plus faint long
// glints that follow the ripples (only where the rippled normal lines up, stretched by the low-ripple normal).
half CwSoftHighlight(float3 n, float3 nFlat, float3 toEye, float3 toLight, float softness)
{
    float3 h = normalize(toEye + toLight);
    float a = lerp(0.08, 0.6, saturate(softness));
    float a2 = a * a;
    float ndh = saturate(dot(nFlat, h));
    float d = ndh * ndh * (a2 - 1) + 1;
    half broad = a2 / (3.14159 * d * d);
    broad = min(broad, 4.0) * 0.08;
    // Glints: the rippled normal against a narrower lobe, faded by how far the flat normal is from it.
    float g = saturate(dot(n, h));
    half glint = smoothstep(0.97, 0.995, g) * smoothstep(0.85, 0.97, ndh) * 0.25;
    return broad + glint;
}

// Interleaved gradient noise: per-pixel jitter that changes every frame (smooth after the eye averages it).
float CwJitter(float2 pixel)
{
    pixel += frac(_Time.y * 7.31) * float2(47.0, 17.0);
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

// Soft light beam pattern on a plane across the light: the caustic cells, blurred wide.
half CwBeam(float2 q, float t)
{
    float a = CwCells(q * 0.35 + float2(t * 0.04, t * 0.03), t * 0.5);
    float b = CwCells(q * 0.23 - float2(t * 0.03, -t * 0.05) + 5.7, t * 0.4 + 2.0);
    return 1 - smoothstep(0.0, 0.45, min(a, b));
}

// Tyndall light shafts through water: marches from tStart to tEnd along the view ray, light travelling along
// "lightDir" (unit, the way the light moves). Returns the amount of in-scattered light (0..~1).
half CwShafts(float3 ro, float3 rd, float tStart, float tEnd, float3 lightDir, float density, float2 pixel, float maxSteps, bool jitter)
{
    int steps = (int)min(maxSteps, _WaterShaftSteps);
    if (steps <= 0 || tEnd <= tStart) return 0;
    float len = min(tEnd - tStart, 30.0);
    float stepLen = len / steps;
    // Toon look: no per-pixel jitter (it would speckle the band edges); clear look: jittered and smooth.
    float j = jitter ? CwJitter(pixel) : 0.5;
    float3 u = normalize(abs(lightDir.y) < 0.9 ? cross(lightDir, float3(0, 1, 0)) : cross(lightDir, float3(1, 0, 0)));
    float3 v = cross(lightDir, u);
    float t = _Time.y;
    half sum = 0;
    [loop] for (int k = 0; k < steps; k++)
    {
        float3 p = ro + rd * (tStart + (k + j) * stepLen);
        float2 q = float2(dot(p, u), dot(p, v));
        sum += CwBeam(q, t) * exp(-(k + j) * stepLen * 0.06);
    }
    // Scattering is strongest looking along the light.
    half phase = 0.5 + 0.5 * saturate(dot(rd, lightDir));
    return sum * stepLen * density * phase;
}

// Rainbow colour for a hue 0..1.
half3 CwRainbow(float h)
{
    return saturate(abs(frac(h + float3(0, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1);
}

// Soft rainbow fringes on a caustic net: the edge band between the red and blue widths gets a moving hue.
half3 CwCausticFringe(half3 net, float2 q, float t)
{
    half edge = saturate(net.r - net.b);
    return CwRainbow(frac(dot(q, float2(0.11, 0.07)) + t * 0.03)) * edge * 0.6;
}

// Faint rainbow light patches on stone near the water (Light-theme iridescence): large soft spots, slowly drifting.
half3 CwRainbowDapple(float3 p, float t)
{
    float2 q = p.xz * 0.18 + float2(t * 0.02, -t * 0.015);
    float e = CwCells(q, t * 0.2);
    half spot = smoothstep(0.55, 0.15, e) * 0.5;
    return CwRainbow(frac(p.x * 0.03 + p.z * 0.02 + p.y * 0.05 + t * 0.02)) * spot;
}

// Soft broad foam (0..1): a band of the given width from a contact, gently broken by slow noise.
half CwSoftFoam(float gap, float width, float3 p, float t)
{
    half band = (1 - smoothstep(0.0, width, gap)) * smoothstep(0.0, 0.04, gap);
    float2 q = p.xz * 0.9 + p.y * 0.3;
    half breakup = 0.6 + 0.4 * (1 - smoothstep(0.0, 0.5, CwCells(q + t * 0.15, t * 0.6)));
    return band * breakup;
}

#endif
