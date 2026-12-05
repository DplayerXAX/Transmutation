using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The flower field's labyrinth (2026-12-05, Daniel: every region should feel a little intricate, like exploring a
/// maze). Built by FlowerFieldLife round its clearing: three broken rings of tall petal walls (radius about 20, 28
/// and 36 m) with gaps that never line up, radial walls that turn parts of the corridors into dead ends, and a few
/// free-standing petal arcs out in the open field that make pockets. Every wall follows the ground, and its height
/// wanders between about 2.6 and 6 m, so the low stretches can be crossed by riding a bubble and bursting out of it.
/// The walls are scenery made to read as scenery: giant folded petal blades standing edge to edge, much bigger than
/// any creature, merged into one mesh per colour with one collider mesh (Shaders/World/Resources/PetalWall.shader).
/// Lilies standing in a wall's footprint are handed back as free slots for seeds.
/// </summary>
public static class PetalLabyrinth
{
    private struct Ring { public float radius; public float[] gaps; }
    // Gaps (degrees, anticlockwise from +x) never line up, and the radial walls leave one way through
    // from each outer gap to the clearing (checked by hand when this was written; see README).
    private static readonly Ring[] Rings =
    {
        new Ring { radius = 20f, gaps = new[] { 200f, 20f } },
        new Ring { radius = 28f, gaps = new[] { 120f, 330f } },
        new Ring { radius = 36f, gaps = new[] { 230f, 40f } },
    };
    private static readonly (int inner, float angle)[] Spurs = { (0, 250f), (0, 75f), (1, 90f), (1, 300f) };
    private const float GapWidth = 4.6f, Spacing = 0.7f, KeepClear = 2.8f;

    private static readonly Color[][] Tones =
    {
        // root, body, tip, vein
        new[] { new Color(0.025f, 0.012f, 0.06f), new Color(0.30f, 0.15f, 0.72f), new Color(1.05f, 0.62f, 2.3f), new Color(0.85f, 0.7f, 1.7f) },   // violet
        new[] { new Color(0.01f, 0.02f, 0.05f), new Color(0.16f, 0.30f, 0.78f), new Color(0.55f, 1.35f, 2.2f), new Color(0.6f, 1.2f, 1.8f) },    // periwinkle to ice
        new[] { new Color(0.04f, 0.01f, 0.05f), new Color(0.52f, 0.17f, 0.62f), new Color(2.0f, 0.75f, 1.9f), new Color(1.6f, 0.8f, 1.5f) },     // orchid
        new[] { new Color(0.05f, 0.012f, 0.01f), new Color(0.75f, 0.22f, 0.16f), new Color(2.4f, 0.95f, 0.55f), new Color(1.9f, 1.0f, 0.7f) },   // coral, rare
    };

    private sealed class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Color> c = new List<Color>();
        public readonly List<int> t = new List<int>();
    }

    public struct Result { public GameObject root; public int blades, walls; public float metres; }

    /// <summary>Builds the labyrinth round a clearing. ground(x, z) gives the surface under a point (false = none or
    /// too steep); keep lists points no wall may come near; onFootprint gets each wall point (to clear lilies).</summary>
    public static Result Build(Transform parent, Vector3 clearing, System.Func<Vector3, (bool ok, Vector3 point)> ground,
        List<Vector3> keep, System.Action<Vector3> onFootprint, System.Func<Vector3, bool> inField)
    {
        var random = new System.Random(4127);
        var tones = new Builder[Tones.Length];
        for (int k = 0; k < tones.Length; k++) tones[k] = new Builder();
        var collider = new Builder();
        var result = new Result();
        float phaseA = 1.3f, phaseB = 4.1f;

        float RingRadius(int ring, float theta) => Rings[ring].radius + 1.4f * Mathf.Sin(3f * theta + phaseA + ring) + 0.7f * Mathf.Sin(8f * theta + phaseB + ring * 2f);

        bool InGap(int ring, float theta)
        {
            float half = GapWidth * 0.5f / Rings[ring].radius;
            foreach (float g in Rings[ring].gaps)
                if (Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, g)) * Mathf.Deg2Rad < half) return true;
            return false;
        }

        // A wall is a run of points; a skipped point (gap, steep, near something to keep clear) breaks the run.
        var run = new List<(Vector3 p, Vector3 tangent, float h)>();
        void Flush()
        {
            if (run.Count >= 3) { Wall(run, tones, collider, random, ref result); result.walls++; }
            run.Clear();
        }
        bool Clear(Vector3 p)
        {
            foreach (Vector3 k in keep) if (new Vector2(p.x - k.x, p.z - k.z).sqrMagnitude < KeepClear * KeepClear) return false;
            return true;
        }
        float Height(Vector3 p, float along) =>
            Mathf.Lerp(2.6f, 6.2f, Mathf.Clamp01(Mathf.PerlinNoise(p.x * 0.045f + 3.1f, p.z * 0.045f + 7.7f) * 1.25f - 0.12f));
        void Point(Vector3 flat, Vector3 tangent, float along)
        {
            var (ok, at) = ground(flat);
            if (!ok || !Clear(at)) { Flush(); return; }
            run.Add((at, tangent, Height(at, along)));
            onFootprint(at);
        }

        // Rings.
        for (int r = 0; r < Rings.Length; r++)
        {
            float step = Spacing / Rings[r].radius;
            float start = Rings[r].gaps[0] * Mathf.Deg2Rad;
            for (float a = 0f; a < Mathf.PI * 2f; a += step)
            {
                float theta = start + a;
                if (InGap(r, theta)) { Flush(); continue; }
                float rad = RingRadius(r, theta);
                Vector3 flat = clearing + new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)) * rad;
                Vector3 tangent = new Vector3(-Mathf.Sin(theta), 0f, Mathf.Cos(theta));
                Point(flat, tangent, a * rad);
            }
            Flush();
        }
        // Radial walls between two rings.
        foreach (var (inner, angle) in Spurs)
        {
            float theta = angle * Mathf.Deg2Rad;
            float r0 = RingRadius(inner, theta), r1 = RingRadius(inner + 1, theta);
            Vector3 dir = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
            for (float d = r0; d <= r1; d += Spacing)
            {
                // A slight S-bend so it does not read as a ruler line.
                float bend = Mathf.Sin((d - r0) / (r1 - r0) * Mathf.PI * 2f) * 1.1f;
                Point(clearing + dir * d + Vector3.Cross(Vector3.up, dir) * bend, dir, d);
            }
            Flush();
        }
        // Free-standing arcs out in the open field, making pockets (seeded, so the same each time).
        for (int k = 0; k < 9; k++)
        {
            float angle = k * 40f + (float)random.NextDouble() * 25f;
            float dist = 50f + (float)random.NextDouble() * 26f;
            Vector3 centre = clearing + new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad)) * dist;
            if (!inField(centre)) continue;
            float arcRadius = 9f + (float)random.NextDouble() * 10f, sweep = (0.9f + (float)random.NextDouble() * 1.3f);
            float face = (float)random.NextDouble() * Mathf.PI * 2f;
            for (float a = -sweep * 0.5f; a <= sweep * 0.5f; a += Spacing / arcRadius)
            {
                float theta = face + a;
                Vector3 flat = centre + new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)) * arcRadius;
                if (!inField(flat)) { Flush(); continue; }
                Point(flat, new Vector3(-Mathf.Sin(theta), 0f, Mathf.Cos(theta)), a * arcRadius);
            }
            Flush();
        }

        // Meshes: one per colour, and one collider mesh.
        var root = new GameObject("Petal labyrinth");
        root.transform.SetParent(parent, false);
        Shader shader = Shader.Find("Capstone/World/PetalWall");
        for (int k = 0; k < tones.Length; k++)
        {
            if (tones[k].v.Count == 0) continue;
            var go = new GameObject("Petal walls " + k);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(tones[k], "Petal walls " + k);
            var renderer = go.AddComponent<MeshRenderer>();
            var material = shader != null ? new Material(shader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "Petal wall " + k;
            Color[] c = Tones[k];
            material.SetColor("_Root", c[0]); material.SetColor("_Body", c[1]); material.SetColor("_Tip", c[2]); material.SetColor("_Vein", c[3]);
            if (shader == null) material.color = c[1];
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (collider.v.Count > 0)
        {
            var go = new GameObject("Petal walls (collision)");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = ToMesh(collider, "Petal walls collision");
        }
        result.root = root;
        return result;
    }

    private static Mesh ToMesh(Builder b, string name)
    {
        var mesh = new Mesh { name = name, indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(b.v);
        if (b.n.Count == b.v.Count) mesh.SetNormals(b.n);
        if (b.uv.Count == b.v.Count) mesh.SetUVs(0, b.uv);
        if (b.c.Count == b.v.Count) mesh.SetColors(b.c);
        mesh.SetTriangles(b.t, 0);
        if (b.n.Count != b.v.Count) mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // One wall: a blade at every point, plus a collision strip along the run.
    private static void Wall(List<(Vector3 p, Vector3 tangent, float h)> run, Builder[] tones, Builder collider, System.Random random, ref Result result)
    {
        for (int i = 0; i < run.Count; i++)
        {
            var (p, tangent, h) = run[i];
            // Colour drifts along the field; a lone coral blade now and then.
            float drift = Mathf.PerlinNoise(p.x * 0.03f + 11f, p.z * 0.03f + 5f);
            int tone = random.NextDouble() < 0.03 ? 3 : drift < 0.4f ? 0 : drift < 0.62f ? 2 : 1;
            // Ends of a wall taper down so it does not stop like a cut.
            float end = Mathf.Min(i, run.Count - 1 - i);
            float height = h * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(end / 3f)) * (0.85f + 0.3f * (float)random.NextDouble());
            Blade(tones[tone], p, tangent, height, random);
            result.blades++;
            result.metres += i > 0 ? Vector3.Distance(run[i - 1].p, p) : 0f;
        }
        // Collision: a two-sided strip from just below the ground to most of the height.
        int start = collider.v.Count;
        for (int i = 0; i < run.Count; i++)
        {
            collider.v.Add(run[i].p + Vector3.down * 0.6f);
            collider.v.Add(run[i].p + Vector3.up * run[i].h * 0.9f);
        }
        for (int i = 0; i + 1 < run.Count; i++)
        {
            int a = start + i * 2, b = a + 2;
            collider.t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            collider.t.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
        }
    }

    // A tall folded petal: narrow root, widest about a third up, then a rounded top (or, now and then, a pointed
    // spear), cupped across, leaning and curling a little. Blades are staggered in and out of the wall line and some
    // get a smaller one in front, so a wall reads as a deep hedge of petals rather than a fence.
    private static void Blade(Builder b, Vector3 root, Vector3 tangent, float height, System.Random random)
    {
        float R() => (float)random.NextDouble() * 2f - 1f;
        Vector3 side = Vector3.Cross(tangent, Vector3.up).normalized;
        Vector3 at = root + side * (R() * 0.45f);
        OnePetal(b, at, tangent, height * (0.75f + 0.5f * (float)random.NextDouble()), 1f + 0.9f * (float)random.NextDouble(), random.NextDouble() < 0.28, random);
        if (random.NextDouble() < 0.35)
            OnePetal(b, at + side * (R() > 0f ? 0.6f : -0.6f) + tangent * (R() * 0.3f), tangent, height * (0.45f + 0.25f * (float)random.NextDouble()),
                0.8f + 0.5f * (float)random.NextDouble(), false, random);
    }

    private static void OnePetal(Builder b, Vector3 root, Vector3 tangent, float height, float width, bool spear, System.Random random)
    {
        float R() => (float)random.NextDouble() * 2f - 1f;
        Quaternion turn = Quaternion.AngleAxis(R() * 18f, Vector3.up);
        Vector3 across = (turn * tangent).normalized;
        Vector3 outward = Vector3.Cross(across, Vector3.up).normalized;
        if (spear) width *= 0.6f;
        float lean = R() * 0.14f, cup = 0.22f * width, curl = (spear ? 0.1f : 0.45f) * (R() > 0f ? 1f : -1f);
        float seed = (float)random.NextDouble();
        const int Cols = 4, Rows = 8;
        int start = b.v.Count;
        for (int y = 0; y <= Rows; y++)
        {
            float t = y / (float)Rows;
            float profile = spear
                ? (1f - 0.95f * Mathf.Pow(t, 1.3f))
                : t < 0.35f ? Mathf.Lerp(0.6f, 1f, t / 0.35f) : Mathf.Pow(Mathf.Max(0f, Mathf.Cos((t - 0.35f) / 0.65f * Mathf.PI * 0.5f)), 0.55f);
            float w = width * Mathf.Max(0.02f, profile);
            Vector3 spine = root + Vector3.up * (t * height) + outward * (lean * t * height + curl * t * t * t * height * 0.3f);
            for (int x = 0; x <= Cols; x++)
            {
                float s = x / (float)Cols * 2f - 1f;
                Vector3 pos = spine + across * (s * w * 0.5f) + outward * (cup * (1f - s * s) * (1f - 0.6f * t));
                b.v.Add(pos);
                b.n.Add((outward + across * (s * 0.6f) * (1f - t)).normalized);
                b.uv.Add(new Vector2(x / (float)Cols, t));
                b.c.Add(new Color(seed, 0f, 0f, 1f));
            }
        }
        for (int y = 0; y < Rows; y++)
        for (int x = 0; x < Cols; x++)
        {
            int a = start + y * (Cols + 1) + x, c = a + Cols + 1;
            b.t.AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 });
        }
    }
}
