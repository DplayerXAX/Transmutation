#ifndef SKY_CORE_UNDER_LINES_INCLUDED
#define SKY_CORE_UNDER_LINES_INCLUDED

// The underground's line pattern (Capstone/World/TerrainLinesLit below its floor height: polar rays + rings), centred on
// the core. The warped "floor" part of that shader, which looks like sawtooth above ground, is left out. Widths are
// taken from the continuous coordinate, so the lines stay thin and unbroken on steep faces.
float UnderLine(float coord, float width)
{
    float w = max(fwidth(coord), 1e-5);
    float d = abs(frac(coord + 0.5) - 0.5);
    return (1 - smoothstep(w * width * 0.5, w * (width * 0.5 + 1), d)) * saturate(1.6 - w * 3.0);
}

// rays.x / rings.y as separate masks. p = position from the core.
float2 UnderLines(float3 p, float polarScale, float ringFreq, float rays)
{
    float2 uv = p.xz * polarScale;
    float r = length(uv);
    float a = atan2(uv.y, uv.x);
    float swirl = 0.55 * exp(-r * 4.2) + 0.055 * r * sin(a * 2.0);
    float bend = smoothstep(0.015, 0.16, r) * (0.43 * sin(r * 21.0 + sin(a * 7.0)) + 0.16 * sin(r * 49.0 - a * 5.0)) * 0.5;
    // Rings follow the slope (distance from the axis and height), so they close round the island.
    float wobble = 0.42 * sin(a * 3.0) + 0.25 * sin(a * 9.0 + r * 22.0) + 0.18 * sin(a * 5.0 + r * 14.0);
    float ring = (length(float2(length(p.xz), p.y * 0.8)) * polarScale * ringFreq + wobble) / 3.14159;
    // Whole number of rays, so there is no seam where the angle wraps; fw from a seamless derivative.
    float2 dir = uv / max(r, 1e-4);
    float da = length(float2(length(ddx(dir)), length(ddy(dir))));
    float phase = a / 6.28318 * rays + swirl * 2.0 + bend * 0.6;
    float w = max(da / 6.28318 * rays + fwidth(bend * 0.6) + fwidth(swirl * 2.0 - 0.11 * r * sin(a * 2.0)), 1e-5);
    float d = abs(frac(phase + 0.5) - 0.5);
    float ray = (1 - smoothstep(w * 0.4, w * 1.2, d)) * saturate(1.6 - w * 3.0);
    return float2(ray, UnderLine(ring, 0.5));
}

half3 UnderColour(float3 ws, half3 n, half3 lineA, half3 lineB)
{
    half3 v = normalize(GetWorldSpaceViewDir(ws));
    float phase = saturate(abs(dot(n, v))) * 2.3 + dot(ws, float3(0.043, 0.071, 0.057));
    return lerp(lineA, lineB, 0.5 + 0.5 * sin(phase * 6.2831853));
}
#endif
