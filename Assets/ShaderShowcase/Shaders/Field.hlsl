#ifndef WATER_FIELD
#define WATER_FIELD

// everything here is set from C# so all the shaders share the same water and lights
#define BEAD_COUNT 5
#define WAVE_COUNT 10
#define WATER_BLEND 0.8

StructuredBuffer<float4> _capsules; // 2 per capsule, xyz = end point, w = radius
float4 _groupSphere[16];            // sphere around each group of capsules
float4 _groupRange[16];             // x = first capsule, y = how many
float _groupCount;

float4 _beads[BEAD_COUNT];
float4 _beadColors[BEAD_COUNT];
float4 _waves[WAVE_COUNT];          // w = radius
float4 _waveColors[WAVE_COUNT];     // a = strength

float4 _show;                       // on/off for x lines, y waves, z mirror, w toon
float _mirrorPass;
float _waterTime;
float _waveRelief;                  // 0 = the waves are only light

float smin (float a, float b, float k) {
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1 - h);
}

float sdf_capsule (float3 pos, float4 a, float4 b) {
    float3 ab = b.xyz - a.xyz;
    float h = saturate(dot(pos - a.xyz, ab) / max(dot(ab, ab), 0.0001));
    return distance(pos, a.xyz + ab * h) - lerp(a.w, b.w, h);
}

float get_dist (float3 pos) {
    float d = 60;

    for (int g = 0; g < (int)_groupCount; g++) {
        float groupDist = distance(pos, _groupSphere[g].xyz) - _groupSphere[g].w;

        // too far to change anything
        if (groupDist > d + WATER_BLEND) continue;

        // still far, the sphere is close enough
        if (groupDist > 3) {
            d = min(d, groupDist);
            continue;
        }

        int first = (int)_groupRange[g].x;
        int last = first + (int)_groupRange[g].y;
        for (int c = first; c < last; c++) {
            d = smin(d, sdf_capsule(pos, _capsules[c * 2], _capsules[c * 2 + 1]), WATER_BLEND);
        }
    }

    float t = _waterTime;
    d += sin(pos.x * 2.1 + t * 1.3) * sin(pos.y * 1.7 - t * 1.1) * sin(pos.z * 2.3 + t * 0.9) * 0.05;

    // a wave of light also ripples the water it crosses
    float relief = _waveRelief * _show.y;
    if (relief > 0.001 && d < 0.6) {
        float ripples = 0;
        for (int i = 0; i < WAVE_COUNT; i++) {
            if (_waveColors[i].a < 0.02) continue;
            float x = distance(pos, _waves[i].xyz) - _waves[i].w;
            if (abs(x) > 2.2) continue;
            ripples += _waveColors[i].a * exp(-x * x * 1.3) * cos(x * 7);
        }
        d = (d - ripples * 0.05 * relief) * 0.85;
    }
    return d;
}

// how many meters of water between two points
float water_between (float3 from, float3 to, int steps) {
    float3 dir = normalize(to - from);
    float len = distance(from, to);
    float marchDist = 0;
    float water = 0;
    float lastDist = get_dist(from);

    for (int i = 0; i < steps; i++) {
        if (marchDist >= len) break;

        float stepSize = min(clamp(abs(lastDist) * 0.85, 0.12, 6), len - marchDist);
        marchDist += stepSize;
        float d = get_dist(from + dir * marchDist);

        // 1 inside the water, 0 outside, soft at the surface
        float insideA = saturate(0.5 - lastDist / 0.12);
        float insideB = saturate(0.5 - d / 0.12);
        water += stepSize * (insideA + insideB) * 0.5;

        lastDist = d;
    }

    return water;
}

// octahedral mapping, unfolds every direction into a square
float2 dir_to_oct (float3 d) {
    d /= abs(d.x) + abs(d.y) + abs(d.z);
    float2 signs = float2(d.x >= 0 ? 1 : -1, d.z >= 0 ? 1 : -1);
    float2 uv = d.y >= 0 ? d.xz : (1 - abs(d.zx)) * signs;
    return uv * 0.5 + 0.5;
}

float3 oct_to_dir (float2 uv) {
    uv = uv * 2 - 1;
    float3 d = float3(uv.x, 1 - abs(uv.x) - abs(uv.y), uv.y);
    float2 signs = float2(d.x >= 0 ? 1 : -1, d.z >= 0 ? 1 : -1);
    if (d.y < 0) d.xz = (1 - abs(d.zx)) * signs;
    return normalize(d);
}

float light_falloff (float dist, float range) {
    float x = saturate(dist / range);
    float w = 1 - x * x;
    return w * w / (1 + 9 * x * x);
}

float3 wave_light (float3 pos) {
    float3 color = 0;
    for (int i = 0; i < WAVE_COUNT; i++) {
        // distance to the surface of the growing sphere
        float x = distance(pos, _waves[i].xyz) - _waves[i].w;
        float front = exp(-x * x * 5);
        float second = exp(-(x + 1.6) * (x + 1.6) * 14) * 0.45;
        float trail = exp(-abs(x + 1.5) * 0.9) * step(x, 0) * 0.18;
        color += _waveColors[i].rgb * _waveColors[i].a * (front + second + trail);
    }
    return color * _show.y;
}

float rand (float3 p) {
    p = frac(p * 0.3183 + 0.1) * 17;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise (float3 p) {
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);

    float a = lerp(rand(i), rand(i + float3(1, 0, 0)), u.x);
    float b = lerp(rand(i + float3(0, 1, 0)), rand(i + float3(1, 1, 0)), u.x);
    float c = lerp(rand(i + float3(0, 0, 1)), rand(i + float3(1, 0, 1)), u.x);
    float d = lerp(rand(i + float3(0, 1, 1)), rand(i + float3(1, 1, 1)), u.x);
    return lerp(lerp(a, b, u.y), lerp(c, d, u.y), u.z);
}

#endif
