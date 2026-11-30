using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Water drops for the water terrain (ReverseWaterfall, GravityWell): a small simulation on the CPU whose positions
/// go into a structured buffer each frame; the shader Capstone/World/WaterDrops draws one camera-facing quad per
/// drop from it (one draw call, no meshes or GameObjects per drop).
/// Two kinds: free drops fly with their own acceleration (each blob's own gravity, or none), and stream drops
/// climb along the waterfall's curve (ReverseWaterfall gives their position from a distance along it).
/// A third kind, path drops, run along a bent line from one blob to another: the thin streams of the regional layout.
/// </summary>
public sealed class WaterDrops : MonoBehaviour
{
    private struct Drop
    {
        public Vector3 position, velocity, acceleration;
        public float life, age, size;
        // Stream drops: distance along the fall, speed along it, angle and distance off its axis.
        public bool stream;
        public float along, speed, angle, offset;
        // Path drops: a curve start -> bend -> end, run through in "life" seconds, offset sideways by "side".
        public bool path;
        public Vector3 start, bend, end, side;
    }

    // Room for the streams between blobs of the regional layout.
    public const int Max = 2048;

    private readonly List<Drop> drops = new List<Drop>(Max);
    private readonly Vector4[] data = new Vector4[Max * 2];
    private GraphicsBuffer buffer;
    private Material material;
    private static readonly int DropsId = Shader.PropertyToID("_Drops");

    /// <summary>Where a stream drop is: (distance along the fall, angle, metres off the axis) -> world point.</summary>
    public System.Func<float, float, float, Vector3> StreamPoint;
    /// <summary>Direction of the fall at a distance along it.</summary>
    public System.Func<float, Vector3> StreamTangent;
    public float StreamLength;

    public int Count => drops.Count;

    private void Awake()
    {
        Shader shader = Shader.Find("Capstone/World/WaterDrops");
        if (shader != null) material = new Material(shader) { name = "Water Drops (runtime)" };
        buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Max * 2, 16);
    }

    private void OnDestroy()
    {
        buffer?.Release();
        buffer = null;
        if (material != null) Destroy(material);
    }

    /// <summary>A free drop: flies from here with its own acceleration for a while.</summary>
    public void Add(Vector3 position, Vector3 velocity, Vector3 acceleration, float life, float size)
    {
        if (drops.Count >= Max) return;
        drops.Add(new Drop { position = position, velocity = velocity, acceleration = acceleration, life = life, size = size });
    }

    /// <summary>A drop climbing the fall from a distance along it.</summary>
    public void AddStream(float along, float speed, float angle, float offset, float size)
    {
        if (drops.Count >= Max || StreamPoint == null) return;
        drops.Add(new Drop { stream = true, along = along, speed = speed, angle = angle, offset = offset, size = size,
            life = Mathf.Max(0.2f, (StreamLength - along) / Mathf.Max(0.1f, speed)), position = StreamPoint(along, angle, offset) });
    }

    /// <summary>A drop running along a bent line (start, bend, end) in the given seconds: a thin stream.</summary>
    public void AddPath(Vector3 start, Vector3 bend, Vector3 end, float seconds, Vector3 side, float size)
    {
        if (drops.Count >= Max) return;
        drops.Add(new Drop { path = true, start = start, bend = bend, end = end, side = side, life = Mathf.Max(0.2f, seconds), size = size, position = start + side });
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        int n = 0;
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            Drop d = drops[i];
            d.age += dt;
            if (d.age >= d.life) { drops.RemoveAt(i); continue; }
            Vector3 before = d.position;
            if (d.path)
            {
                float u = d.age / d.life, w = 1f - u;
                d.position = w * w * d.start + 2f * w * u * d.bend + u * u * d.end + d.side * (0.4f + 0.6f * Mathf.Sin(u * 3.1416f));
                d.velocity = dt > 0f ? (d.position - before) / dt : Vector3.zero;
            }
            else if (d.stream)
            {
                d.along += d.speed * dt;
                d.angle += dt * 0.6f;
                d.position = StreamPoint(d.along, d.angle, d.offset);
                d.velocity = dt > 0f ? (d.position - before) / dt : Vector3.zero;
            }
            else
            {
                d.velocity += d.acceleration * dt;
                d.position += d.velocity * dt;
            }
            drops[i] = d;
            // Fade in and out; stretched along the way it moves.
            float alpha = Mathf.Clamp01(d.age / 0.25f) * Mathf.Clamp01((d.life - d.age) / 0.5f);
            data[n * 2] = new Vector4(d.position.x, d.position.y, d.position.z, d.size);
            Vector3 v = d.velocity * 0.035f;
            data[n * 2 + 1] = new Vector4(v.x, v.y, v.z, alpha);
            n++;
        }
        if (n == 0 || material == null || buffer == null) return;
        buffer.SetData(data, 0, 0, n * 2);
        material.SetBuffer(DropsId, buffer);
        var rp = new RenderParams(material)
        {
            worldBounds = new Bounds(Camera.main != null ? Camera.main.transform.position : transform.position, Vector3.one * 800f),
            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows = false,
        };
        Graphics.RenderPrimitives(rp, MeshTopology.Triangles, 6, n);
    }
}
