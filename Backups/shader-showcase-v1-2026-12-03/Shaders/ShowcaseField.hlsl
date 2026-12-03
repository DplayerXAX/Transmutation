#ifndef SHOWCASE_FIELD_INCLUDED
#define SHOWCASE_FIELD_INCLUDED
// The one field every material in the scene reads (filled by ShowcaseDirector each frame):
//   water  = capsules blended into one signed distance field (blobs, streams and falling drops together),
//   lights = beads travelling through that water,
//   waves  = expanding shells of light, sent out when a bead reaches the ceiling lake or the floor.
StructuredBuffer<float4> _ScCaps;   // two per capsule: end A + radius, end B + radius
float4 _ScGroup[16];                // bounding sphere of a group of capsules
float4 _ScRange[16];                // x first capsule, y count
float _ScGroups;
#define SC_BEADS 5
#define SC_WAVES 10
float4 _ScBead[SC_BEADS], _ScBeadTint[SC_BEADS];
float4 _ScWave[SC_WAVES], _ScWaveTint[SC_WAVES];   // xyz centre, w radius; rgb, a strength
float4 _ScShow;                     // x contours, y waves, z mirror, w toon style
float _ScMirrorPass;                // 1 while the mirror camera renders
float _ScTime;
#define SC_BLEND 0.8

float ScSMin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1 - h);
}

// Distance to the water, negative inside. Far groups only give their bounding sphere.
float ScMap(float3 p)
{
    float d = 60;
    int count = (int)_ScGroups;
    [loop] for (int g = 0; g < count; g++)
    {
        float away = length(p - _ScGroup[g].xyz) - _ScGroup[g].w;
        if (away > d + SC_BLEND) continue;
        if (away > 3) { d = min(d, away); continue; }
        int first = (int)_ScRange[g].x, last = first + (int)_ScRange[g].y;
        [loop] for (int k = first; k < last; k++)
        {
            float4 a = _ScCaps[k * 2], b = _ScCaps[k * 2 + 1];
            float3 ab = b.xyz - a.xyz;
            float s = saturate(dot(p - a.xyz, ab) / max(dot(ab, ab), 1e-4));
            d = ScSMin(d, length(p - a.xyz - ab * s) - lerp(a.w, b.w, s), SC_BLEND);
        }
    }
    return d + sin(p.x * 2.1 + _ScTime * 1.3) * sin(p.y * 1.7 - _ScTime * 1.1) * sin(p.z * 2.3 + _ScTime * 0.9) * 0.05;
}

// Metres of water between a light and a point. The walk slows down near surfaces so the result stays smooth.
float ScWaterBetween(float3 from, float3 to, int steps)
{
    float3 dir = to - from;
    float len = length(dir);
    dir /= max(len, 1e-3);
    float t = 0, sum = 0, last = ScMap(from);
    [loop] for (int i = 0; i < steps; i++)
    {
        if (t >= len) break;
        float ds = min(clamp(abs(last) * 0.85, 0.12, 6), len - t);
        t += ds;
        float d = ScMap(from + dir * t);
        float a = saturate(-last / 0.12 + 0.5), b = saturate(-d / 0.12 + 0.5);
        sum += ds * 0.5 * (a + b);
        last = d;
    }
    return sum;
}

// Direction <-> octahedral square (0..1).
float2 ScToOct(float3 d)
{
    d /= abs(d.x) + abs(d.y) + abs(d.z);
    float2 q = d.y >= 0 ? d.xz : (1 - abs(d.zx)) * float2(d.x >= 0 ? 1 : -1, d.z >= 0 ? 1 : -1);
    return q * 0.5 + 0.5;
}
float3 ScFromOct(float2 uv)
{
    float2 q = uv * 2 - 1;
    float3 d = float3(q.x, 1 - abs(q.x) - abs(q.y), q.y);
    if (d.y < 0) d.xz = (1 - abs(d.zx)) * float2(d.x >= 0 ? 1 : -1, d.z >= 0 ? 1 : -1);
    return normalize(d);
}

// Where a ray first enters and last leaves any group's bounding sphere; false = it meets no water at all.
bool ScSpan(float3 ro, float3 rd, inout float tNear, inout float tFar)
{
    float lo = 1e4, hi = -1;
    int count = (int)_ScGroups;
    [loop] for (int g = 0; g < count; g++)
    {
        float3 q = ro - _ScGroup[g].xyz;
        float r = _ScGroup[g].w + 0.25, m = dot(q, rd), h = m * m - dot(q, q) + r * r;
        if (h > 0)
        {
            h = sqrt(h);
            if (h - m > 0) { lo = min(lo, -m - h); hi = max(hi, h - m); }
        }
    }
    tNear = max(tNear, lo);
    tFar = min(tFar, hi);
    return tFar > tNear;
}

float ScFalloff(float dist, float reach)
{
    float u = saturate(dist / reach);
    float w = 1 - u * u;
    return w * w / (1 + 9 * u * u);
}

// Light of the passing waves at a point.
half3 ScWaves(float3 p)
{
    float3 sum = 0;
    [loop] for (int i = 0; i < SC_WAVES; i++)
    {
        float x = length(p - _ScWave[i].xyz) - _ScWave[i].w;
        float front = exp(-x * x * 5) + 0.45 * exp(-(x + 1.6) * (x + 1.6) * 14) + 0.18 * exp(-abs(x + 1.5) * 0.9) * step(x, 0);
        sum += _ScWaveTint[i].rgb * _ScWaveTint[i].a * front;
    }
    return sum * _ScShow.y;
}

float ScHash(float3 p) { p = frac(p * 0.3183 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float ScNoise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(ScHash(i), ScHash(i + float3(1,0,0)), f.x), lerp(ScHash(i + float3(0,1,0)), ScHash(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(ScHash(i + float3(0,0,1)), ScHash(i + float3(1,0,1)), f.x), lerp(ScHash(i + float3(0,1,1)), ScHash(i + float3(1,1,1)), f.x), f.y), f.z);
}
#endif
