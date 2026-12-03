#ifndef SKY_CORE_UNDER_LINES_INCLUDED
#define SKY_CORE_UNDER_LINES_INCLUDED

// Shared by SkyCoreRock / SkyCoreWall: the underground's rays and rings round the core, with a hierarchy (few heavy
// lines, some fine ones, quiet rock between) and one warm-to-violet ramp led by the core's light.
float SkyHash(float3 c) { c = frac(c * 0.3183099 + 0.1); c *= 17.0; return frac(c.x * c.y * c.z * (c.x + c.y + c.z)); }
float SkyNoise(float3 p)
{
    float3 f = floor(p), t = frac(p); t = t * t * (3 - 2 * t);
    return lerp(lerp(lerp(SkyHash(f), SkyHash(f + float3(1,0,0)), t.x), lerp(SkyHash(f + float3(0,1,0)), SkyHash(f + float3(1,1,0)), t.x), t.y),
                lerp(lerp(SkyHash(f + float3(0,0,1)), SkyHash(f + float3(1,0,1)), t.x), lerp(SkyHash(f + float3(0,1,1)), SkyHash(f + float3(1,1,1)), t.x), t.y), t.z);
}

float SkyLine(float coord, float width)
{
    float w = max(fwidth(coord), 1e-5);
    float d = abs(frac(coord + 0.5) - 0.5);
    return (1 - smoothstep(w * width * 0.5, w * (width * 0.5 + 1), d)) * saturate(1.5 - w * 3.0);
}

// Rings round the core: heavy ones every _Spacing metres, three fine ones between where "fine" is high.
float SkyRings(float3 p, float spacing, float fine)
{
    float a = atan2(p.z, p.x);
    float bend = (SkyNoise(p * 0.055) - 0.5) * 9.0 + sin(a * 3.0) * 0.8;
    float c = (length(float2(length(p.xz), p.y * 0.8)) + bend) / spacing;
    return max(SkyLine(c, 1.0), SkyLine(c * 4.0, 0.2) * 0.55 * fine);
}

// A few crooked rays that run in to the core.
float SkyRays(float3 p, float rays)
{
    float2 dir = p.xz / max(length(p.xz), 1e-3);
    float a = atan2(dir.y, dir.x);
    float bend = (SkyNoise(p * 0.06 + 7.0) - 0.5) * 1.6;
    float phase = a / 6.28318 * rays + bend;
    float w = max(length(float2(length(ddx(dir)), length(ddy(dir)))) / 6.28318 * rays + fwidth(bend), 1e-5);
    float d = abs(frac(phase + 0.5) - 0.5);
    float id = floor(phase + 0.5);
    float keep = step(0.45, SkyHash(float3(fmod(id + rays * 4.0, rays), 3.0, 5.0)));
    return (1 - smoothstep(w * 0.4, w * 1.2, d)) * saturate(1.5 - w * 3.0) * keep;
}

// heat 1 = at the core's light, 0 = far: orange, ember red, plum, then the underground's violet going dark.
half3 SkyRamp(float heat, half3 hot, half3 ember, half3 plum, half3 cool)
{
    half3 c = lerp(cool, plum, smoothstep(0.05, 0.3, heat));
    c = lerp(c, ember, smoothstep(0.3, 0.6, heat));
    return lerp(c, hot, smoothstep(0.6, 0.95, heat));
}
#endif
