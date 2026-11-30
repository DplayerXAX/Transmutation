#ifndef STRATA_COMMON_INCLUDED
#define STRATA_COMMON_INCLUDED

// Shared helpers for the Strata block shaders. The structure is built from unit cubes (Unity's primitive cube,
// object space -0.5..0.5), so object position plus the object's scale gives metres from each face and edge.
// Include after Core.hlsl.

// World-space scale of the object's local axes.
float3 StrataObjectScale()
{
    return float3(length(UNITY_MATRIX_M._m00_m10_m20),
                  length(UNITY_MATRIX_M._m01_m11_m21),
                  length(UNITY_MATRIX_M._m02_m12_m22));
}

// World position of the object's pivot: a stable per-block seed.
float3 StrataObjectOrigin()
{
    return UNITY_MATRIX_M._m03_m13_m23;
}

// Metres from the nearest edge of a unit cube. On a face one axis is ~0, so the edge distance is the middle one.
float StrataEdgeDistance(float3 positionOS, float3 scale)
{
    float3 d = max(0.5 - abs(positionOS), 0.0) * scale;
    return d.x + d.y + d.z - max(d.x, max(d.y, d.z)) - min(d.x, min(d.y, d.z));
}

float StrataHash31(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float3 StrataHash33(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

// Anti-aliased line on a distance (in any unit), a fixed number of pixels wide.
half StrataLine(float distance, half widthPixels)
{
    float fw = max(fwidth(distance), 1e-5);
    return 1.0h - (half)smoothstep(fw * widthPixels * 0.5, fw * (widthPixels * 0.5 + 1.0), distance);
}

// Anti-aliased line on integer values of a coordinate; fades out when the lines get too dense to read.
half StrataStripe(float coordinate, half widthPixels)
{
    float fw = max(fwidth(coordinate), 1e-5);
    float d = abs(frac(coordinate + 0.5) - 0.5);
    half stripe = 1.0h - (half)smoothstep(fw * widthPixels * 0.5, fw * (widthPixels * 0.5 + 1.0), d);
    return stripe * saturate(1.5h - (half)fw * 4.0h);
}

// Ribs etched on a face: lines across the face's horizontal axis on walls, a grid on tops and undersides.
half StrataRibs(float3 positionWS, half3 normalWS, float spacing, half widthPixels)
{
    float3 p = positionWS / max(spacing, 0.01);
    half3 n = abs(normalWS);
    half wallX = StrataStripe(p.x, widthPixels);
    half wallZ = StrataStripe(p.z, widthPixels);
    half walls = n.x > n.z ? wallZ : wallX;
    half caps = max(wallX, wallZ);
    return n.y > 0.7h ? caps : walls;
}

#endif
