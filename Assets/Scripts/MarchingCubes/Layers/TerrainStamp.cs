using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Shape of a terrain stamp. Sizes are in metres; see <see cref="TerrainStamp.size"/> for each shape.</summary>
public enum TerrainStampShape
{
    Sphere = 0,
    Box = 1,
    Capsule = 2,
    Cylinder = 3,
    Cone = 4,
    Torus = 5,
    FloatingIsland = 6,
    Arch = 7,
    Mesa = 8,
    Crater = 9,
    Tunnel = 10,
    Ramp = 11,
    Hills = 12,
    Volume = 13,
}

/// <summary>How a stamp changes the density below it: Add rock, Carve air, or Replace with a captured volume.</summary>
public enum TerrainStampOperation { Add = 0, Carve = 1, Replace = 2 }

/// <summary>
/// One movable, non-destructive shape in a <see cref="TerrainLayer"/>. Stamps are applied in list order on top of
/// everything below them, so moving or deleting one never loses other work. Position and rotation are in the
/// layer's space (the ProceduralWorld's local space, shifted by the layer slot's offset and yaw).
///
/// size, per shape:
///   Sphere: radii (x, y, z).                 Box: half extents.                Capsule: x radius, y half height.
///   Cylinder: x / z radii, y half height.    Cone: x base radius, y height.    Torus: x ring radius, y tube radius.
///   FloatingIsland: x / z radii, y depth of the hanging underside (the flat top is at the stamp position).
///   Arch: x span radius, y leg thickness, z depth.   Mesa: x / z top radii, y height (base at -y).
///   Crater: x radius, y depth, z rim height.  Tunnel: x radius, y floor drop (flat floor), path points.
///   Ramp: half extents (rises along +z).      Hills: x / z half extents, y hill height (ground at the stamp).
///   Volume: unused (the captured volume has its own size).
/// </summary>
[Serializable]
public sealed class TerrainStamp
{
    [Tooltip("Stable id so tools and AI JSON can refer to this stamp.")]
    public string id;
    public string name;
    public bool enabled = true;
    public TerrainStampShape shape;
    public TerrainStampOperation operation;
    public Vector3 position;
    [Tooltip("Euler angles (degrees).")]
    public Vector3 rotation;
    public Vector3 size = new Vector3(6f, 6f, 6f);
    [Tooltip("Smooth blend with the ground (m). 0 = hard edge.")]
    [Min(0f)] public float blend = 1.5f;
    [Tooltip("Rounded corners for Box, Ramp and Arch (m).")]
    [Min(0f)] public float rounding;
    [Tooltip("Rocky surface noise (m).")]
    [Min(0f)] public float noise;
    [Min(0.001f)] public float noiseScale = 0.12f;
    public int seed;
    [Tooltip("Tunnel: points relative to the stamp position (in its rotation).")]
    public List<Vector3> path = new List<Vector3>();
    [Tooltip("Volume: captured density to paste here.")]
    public TerrainVolumeData volume;

    public TerrainStamp Clone()
    {
        var copy = (TerrainStamp)MemberwiseClone();
        copy.path = path != null ? new List<Vector3>(path) : new List<Vector3>();
        return copy;
    }

    public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 8);

    /// <summary>A sensible starting stamp for a shape (used by the editor and JSON import when size is missing).</summary>
    public static TerrainStamp Preset(TerrainStampShape shape, TerrainStampOperation operation, Vector3 position)
    {
        var stamp = new TerrainStamp { id = NewId(), shape = shape, operation = operation, position = position, name = shape.ToString() };
        switch (shape)
        {
            case TerrainStampShape.Box: stamp.size = new Vector3(6f, 3f, 6f); stamp.rounding = 0.5f; break;
            case TerrainStampShape.Capsule: stamp.size = new Vector3(3f, 6f, 3f); break;
            case TerrainStampShape.Cylinder: stamp.size = new Vector3(4f, 8f, 4f); break;
            case TerrainStampShape.Cone: stamp.size = new Vector3(8f, 16f, 8f); break;
            case TerrainStampShape.Torus: stamp.size = new Vector3(8f, 2f, 0f); break;
            case TerrainStampShape.FloatingIsland: stamp.size = new Vector3(16f, 18f, 14f); stamp.noise = 1.2f; break;
            case TerrainStampShape.Arch: stamp.size = new Vector3(8f, 2f, 3f); stamp.rounding = 0.4f; break;
            case TerrainStampShape.Mesa: stamp.size = new Vector3(12f, 8f, 12f); stamp.noise = 0.8f; break;
            case TerrainStampShape.Crater: stamp.size = new Vector3(10f, 5f, 2.5f); break;
            case TerrainStampShape.Tunnel:
                stamp.operation = TerrainStampOperation.Carve;
                stamp.size = new Vector3(3f, 1.5f, 0f);
                stamp.noise = 0.6f;
                stamp.path = new List<Vector3> { Vector3.zero, new Vector3(0f, -4f, 14f), new Vector3(6f, -8f, 26f) };
                break;
            case TerrainStampShape.Ramp: stamp.size = new Vector3(3f, 3f, 8f); stamp.rounding = 0.3f; break;
            case TerrainStampShape.Hills: stamp.size = new Vector3(40f, 8f, 40f); stamp.noiseScale = 0.03f; stamp.blend = 3f; break;
            case TerrainStampShape.Volume: stamp.operation = TerrainStampOperation.Replace; stamp.blend = 2f; break;
            default: stamp.size = new Vector3(5f, 5f, 5f); break;
        }
        if (operation == TerrainStampOperation.Carve && shape != TerrainStampShape.Volume) stamp.operation = TerrainStampOperation.Carve;
        return stamp;
    }
}

/// <summary>
/// A stamp frozen for sampling on worker threads: its transform into the stamp's own space and its bounds in the
/// world's local space. Holds no Unity objects except the (read-only, already unpacked) volume.
/// </summary>
internal sealed class CompiledStamp
{
    public TerrainStampShape shape;
    public TerrainStampOperation operation;
    public Matrix4x4 toStamp;          // world-local -> stamp space
    public Bounds bounds;              // world-local
    public Vector3 size;
    public float blend, rounding, noise, noiseScale;
    public Vector3 noiseOffset;
    public Vector3[] path;
    public TerrainVolumeData.Sampler volume;
    public string signature;

    public static CompiledStamp Compile(TerrainStamp stamp, Matrix4x4 layerToWorld)
    {
        if (stamp == null || !stamp.enabled) return null;
        if (stamp.shape == TerrainStampShape.Volume && (stamp.volume == null || !stamp.volume.HasData)) return null;
        Matrix4x4 stampToWorld = layerToWorld * Matrix4x4.TRS(stamp.position, Quaternion.Euler(stamp.rotation), Vector3.one);
        var compiled = new CompiledStamp
        {
            shape = stamp.shape,
            operation = stamp.operation,
            toStamp = stampToWorld.inverse,
            size = new Vector3(Mathf.Max(0.05f, Mathf.Abs(stamp.size.x)), Mathf.Max(0.05f, Mathf.Abs(stamp.size.y)), Mathf.Max(0.05f, Mathf.Abs(stamp.size.z))),
            blend = Mathf.Max(0f, stamp.blend),
            rounding = Mathf.Max(0f, stamp.rounding),
            noise = Mathf.Max(0f, stamp.noise),
            noiseScale = Mathf.Max(0.001f, stamp.noiseScale),
            noiseOffset = new Vector3(stamp.seed * 17.31f, stamp.seed * 5.77f + 3.1f, stamp.seed * 11.13f - 7.4f),
            path = stamp.path != null && stamp.path.Count > 0 ? stamp.path.ToArray() : new[] { Vector3.zero },
            volume = stamp.shape == TerrainStampShape.Volume ? stamp.volume.CreateSampler() : null,
            signature = Signature(stamp, layerToWorld),
        };
        Bounds local = compiled.LocalBounds();
        Vector3 min = local.min, max = local.max;
        var world = new Bounds(stampToWorld.MultiplyPoint3x4(min), Vector3.zero);
        for (int i = 1; i < 8; i++)
            world.Encapsulate(stampToWorld.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
        compiled.bounds = world;
        return compiled;
    }

    /// <summary>Text that is the same across editor sessions for the same stamp (no object instance ids).</summary>
    private static string Signature(TerrainStamp stamp, Matrix4x4 layerToWorld)
    {
        TerrainStamp copy = stamp.Clone();
        TerrainVolumeData volume = copy.volume;
        copy.volume = null;
        return JsonUtility.ToJson(copy) + layerToWorld.GetColumn(3) + layerToWorld.GetColumn(0) +
               (volume != null ? volume.name + "#" + volume.Revision + "#" + volume.Dimensions : "");
    }

    /// <summary>Everything the stamp can change, in its own space (shape plus blend and noise margins).</summary>
    private Bounds LocalBounds()
    {
        float margin = blend + noise * 1.5f + rounding + 0.5f;
        Vector3 s = size;
        Bounds b;
        switch (shape)
        {
            case TerrainStampShape.Capsule: b = new Bounds(Vector3.zero, new Vector3(s.x, s.y + s.x, s.x) * 2f); break;
            case TerrainStampShape.Cone: b = new Bounds(new Vector3(0f, s.y * 0.5f, 0f), new Vector3(s.x * 2f, s.y, s.x * 2f)); break;
            case TerrainStampShape.Torus: b = new Bounds(Vector3.zero, new Vector3((s.x + s.y) * 2f, s.y * 2f, (s.x + s.y) * 2f)); break;
            case TerrainStampShape.FloatingIsland: b = new Bounds(new Vector3(0f, -s.y * 0.5f + 0.5f, 0f), new Vector3(s.x * 2f, s.y + 3f, s.z * 2f)); break;
            case TerrainStampShape.Arch: b = new Bounds(new Vector3(0f, (s.x + s.y) * 0.5f, 0f), new Vector3((s.x + s.y) * 2f, s.x + s.y, s.z * 2f)); break;
            case TerrainStampShape.Mesa: b = new Bounds(Vector3.zero, new Vector3(s.x * 2f + s.y * 1.4f, s.y * 2f, s.z * 2f + s.y * 1.4f)); break;
            case TerrainStampShape.Crater: b = new Bounds(new Vector3(0f, (s.z - s.y) * 0.5f, 0f), new Vector3(s.x * 4f, s.y + s.z, s.x * 4f)); break;
            case TerrainStampShape.Tunnel:
                b = new Bounds(path[0], Vector3.zero);
                foreach (Vector3 point in path) b.Encapsulate(point);
                b.Expand(new Vector3(s.x, s.x + s.y, s.x) * 2f);
                break;
            case TerrainStampShape.Hills: b = new Bounds(new Vector3(0f, s.y * 0.5f - HillsDepth * 0.5f, 0f), new Vector3(s.x * 2f, s.y * 1.6f + HillsDepth, s.z * 2f)); break;
            case TerrainStampShape.Volume: b = volume.LocalBounds; break;
            default: b = new Bounds(Vector3.zero, s * 2f); break;
        }
        b.Expand(margin * 2f);
        return b;
    }

    private float HillsDepth => Mathf.Max(size.y * 2f, 8f);

    /// <summary>Applies the stamp to a density (positive = rock) at a world-local point.</summary>
    public float Apply(Vector3 worldLocal, float density)
    {
        if (!bounds.Contains(worldLocal)) return density;
        Vector3 p = toStamp.MultiplyPoint3x4(worldLocal);
        switch (shape)
        {
            case TerrainStampShape.Crater:
            {
                // A bowl carved out with a raised rim round it, whatever the operation.
                float r = new Vector2(p.x, p.z).magnitude;
                float n = Noise(p);
                float rim = Mathf.Max(Torus(new Vector3(p.x, p.y, p.z), size.x * 1.05f, size.z * 1.3f), -p.y - size.z) + n;
                density = SmoothMax(density, -rim, Mathf.Max(blend, 0.5f));
                float bowl = Ellipsoid(p, new Vector3(size.x, size.y, size.x)) + n;
                return SmoothMin(density, bowl, Mathf.Max(blend * 0.6f, 0.4f));
            }
            case TerrainStampShape.Hills:
            {
                // A heightfield patch: ground at y = 0 with hills up to size.y, fading at the edges of the patch.
                float edgeWidth = Mathf.Max(2f, Mathf.Min(size.x, size.z) * 0.25f);
                float edge = Mathf.Min(size.x - Mathf.Abs(p.x), size.z - Mathf.Abs(p.z));
                if (edge <= -blend) return density;
                float fade = Mathf.SmoothStep(0f, 1f, edge / edgeWidth);
                Vector3 q = new Vector3(p.x, 0f, p.z) * noiseScale + noiseOffset;
                float hills = (Fbm(q, 4) * 0.5f + 0.5f) * size.y;
                float top = Mathf.Lerp(-HillsDepth, hills, fade);
                float solid = Mathf.Min(top - p.y, p.y + HillsDepth + 1f);
                return Combine(density, -solid);
            }
            case TerrainStampShape.Volume:
            {
                if (!volume.TrySample(p, out float value, out float edgeDistance)) return density;
                float weight = blend <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, edgeDistance / blend);
                switch (operation)
                {
                    case TerrainStampOperation.Add: return Mathf.Lerp(density, Mathf.Max(density, value), weight);
                    case TerrainStampOperation.Carve: return Mathf.Lerp(density, Mathf.Min(density, -value), weight);
                    default: return Mathf.Lerp(density, value, weight);
                }
            }
        }
        float sdf = Distance(p);
        if (noise > 0f) sdf += Noise(p);
        return Combine(density, sdf);
    }

    private float Combine(float density, float sdf)
    {
        return operation == TerrainStampOperation.Carve ? SmoothMin(density, sdf, blend) : SmoothMax(density, -sdf, blend);
    }

    private float Noise(Vector3 p) => noise <= 0f ? 0f : Fbm(p * noiseScale + noiseOffset, 3) * noise;

    /// <summary>Signed distance (negative inside) in stamp space.</summary>
    private float Distance(Vector3 p)
    {
        Vector3 s = size;
        switch (shape)
        {
            case TerrainStampShape.Sphere: return Ellipsoid(p, s);
            case TerrainStampShape.Box: return RoundBox(p, s, rounding);
            case TerrainStampShape.Capsule:
            {
                Vector3 q = new Vector3(p.x, p.y - Mathf.Clamp(p.y, -s.y, s.y), p.z);
                return q.magnitude - s.x;
            }
            case TerrainStampShape.Cylinder:
            {
                float radial = Ellipse(new Vector2(p.x, p.z), new Vector2(s.x, s.z));
                return Mathf.Max(radial, Mathf.Abs(p.y) - s.y);
            }
            case TerrainStampShape.Cone:
            {
                float t = Mathf.Clamp01(p.y / s.y);
                float radius = s.x * (1f - t);
                float radial = new Vector2(p.x, p.z).magnitude - radius;
                float slope = s.x / Mathf.Sqrt(s.x * s.x + s.y * s.y);
                return Mathf.Max(radial * (s.y / Mathf.Sqrt(s.x * s.x + s.y * s.y)), Mathf.Max(-p.y, p.y - s.y) * Mathf.Max(slope, 0.3f));
            }
            case TerrainStampShape.Torus: return Torus(p, s.x, s.y);
            case TerrainStampShape.FloatingIsland:
            {
                float rn = new Vector2(p.x / s.x, p.z / s.z).magnitude;
                float scale = Mathf.Min(s.x, s.z);
                float radial = (rn - 1f) * scale;
                float top = p.y - 0.6f * (1f - Mathf.Clamp01(rn));
                float hang = Mathf.Pow(Mathf.Clamp01(1f - rn * rn), 0.65f) * s.y;
                float under = (-p.y - hang) * 0.6f;
                return Mathf.Max(Mathf.Max(radial, top), under);
            }
            case TerrainStampShape.Arch:
            {
                // An upright half ring: legs on the ground at x = +-s.x, rounded cross section s.y by s.z.
                Vector2 q = new Vector2(new Vector2(p.x, p.y).magnitude - s.x, p.z);
                Vector2 d = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - new Vector2(s.y - rounding, s.z - rounding);
                float ring = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - rounding;
                return Mathf.Max(ring, -p.y);
            }
            case TerrainStampShape.Mesa:
            {
                float t = Mathf.Clamp01((s.y - p.y) / (2f * s.y));
                Vector2 radii = new Vector2(s.x, s.z) + Vector2.one * (t * s.y * 0.7f);
                float radial = Ellipse(new Vector2(p.x, p.z), radii);
                return Mathf.Max(radial * 0.85f, Mathf.Max(p.y - s.y, -s.y - p.y));
            }
            case TerrainStampShape.Tunnel:
            {
                float best = float.MaxValue;
                if (path.Length == 1)
                {
                    best = Mathf.Max((p - path[0]).magnitude - s.x, path[0].y - s.y - p.y);
                    return best;
                }
                for (int i = 1; i < path.Length; i++)
                {
                    Vector3 a = path[i - 1], ab = path[i] - a;
                    float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                    Vector3 c = a + ab * t;
                    // Round tube with a flat floor size.y below the centre line.
                    best = Mathf.Min(best, Mathf.Max((p - c).magnitude - s.x, c.y - s.y - p.y));
                }
                return best;
            }
            case TerrainStampShape.Ramp:
            {
                float box = RoundBox(p, s, rounding);
                // Top plane rises from -y at the near end (-z) to +y at the far end (+z).
                Vector3 normal = new Vector3(0f, s.z, -s.y).normalized;
                float plane = Vector3.Dot(p - new Vector3(0f, 0f, 0f), normal);
                return Mathf.Max(box, plane);
            }
        }
        return Ellipsoid(p, s);
    }

    // ---------------- distance helpers ----------------

    private static float Ellipsoid(Vector3 p, Vector3 r)
    {
        float k0 = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z).magnitude;
        float k1 = new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).magnitude;
        return k1 < 1e-6f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : k0 * (k0 - 1f) / k1;
    }

    private static float Ellipse(Vector2 p, Vector2 r)
    {
        float k0 = new Vector2(p.x / r.x, p.y / r.y).magnitude;
        float k1 = new Vector2(p.x / (r.x * r.x), p.y / (r.y * r.y)).magnitude;
        return k1 < 1e-6f ? -Mathf.Min(r.x, r.y) : k0 * (k0 - 1f) / k1;
    }

    private static float RoundBox(Vector3 p, Vector3 half, float round)
    {
        round = Mathf.Min(round, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.95f);
        Vector3 q = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - half + Vector3.one * round;
        Vector3 outside = Vector3.Max(q, Vector3.zero);
        return outside.magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - round;
    }

    private static float Torus(Vector3 p, float ring, float tube)
    {
        return new Vector2(new Vector2(p.x, p.z).magnitude - ring, p.y).magnitude - tube;
    }

    internal static float SmoothMin(float a, float b, float k)
    {
        if (k <= 0f) return Mathf.Min(a, b);
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    internal static float SmoothMax(float a, float b, float k) => -SmoothMin(-a, -b, k);

    private static float Fbm(Vector3 p, int octaves)
    {
        float sum = 0f, amplitude = 0.5f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amplitude * ProceduralWorld.TerrainNoise(p);
            p = p * 2.03f + new Vector3(5.2f, 1.3f, 7.7f);
            amplitude *= 0.5f;
        }
        return sum;
    }
}
