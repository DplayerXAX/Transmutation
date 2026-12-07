using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Shared pieces for the Asura bodies (<see cref="AsuraBody"/>, <see cref="AsuraNodeBody"/>): static meshes built once
/// and shared by every individual (lumpy blobs, bent tubes, curved plates), and one material set per polarity
/// (light = ivory skin over amber flesh, dark = violet-black skin over magenta flesh, dead = grey).
/// Parts are animated by moving transforms only, so a crowd of forty Asura costs no mesh rebuilding.
/// </summary>
public static class AsuraLook
{
    public sealed class Palette
    {
        public Material Skin, Bone, Glow, Flesh;
        public Color GlowColor;
    }

    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static readonly Dictionary<int, Palette> palettes = new Dictionary<int, Palette>();
    public static readonly Color CoreColor = new Color(2.4f, 0.9f, 0.18f);

    /// <summary>Materials for a polarity; dead = true gives the grey corpse set.</summary>
    public static Palette For(CreaturePolarity polarity, bool dead)
    {
        int key = dead ? 99 : (int)polarity;
        if (palettes.TryGetValue(key, out var p) && p.Skin != null) return p;
        p = new Palette();
        if (dead)
        {
            p.Skin = Skin("Asura dead skin", new Color(0.3f, 0.29f, 0.28f), new Color(0.16f, 0.15f, 0.15f), new Color(0.55f, 0.53f, 0.5f));
            p.Bone = OrganicMesh.Bone("Asura dead bone", new Color(0.5f, 0.48f, 0.45f), new Color(0.12f, 0.12f, 0.12f), 14f);
            p.Flesh = Skin("Asura dead flesh", new Color(0.22f, 0.2f, 0.2f), new Color(0.1f, 0.1f, 0.1f), new Color(0.45f, 0.43f, 0.4f));
            p.GlowColor = new Color(0.12f, 0.12f, 0.12f);
        }
        else if (polarity == CreaturePolarity.Dark)
        {
            p.Skin = Skin("Asura dark skin", new Color(0.17f, 0.08f, 0.32f), new Color(0.95f, 0.2f, 0.85f), new Color(0.72f, 0.55f, 1f));
            p.Bone = OrganicMesh.Bone("Asura dark bone", new Color(0.62f, 0.56f, 0.74f), new Color(0.12f, 0.04f, 0.22f), 16f);
            p.Flesh = Skin("Asura dark flesh", new Color(0.55f, 0.06f, 0.5f), new Color(1f, 0.45f, 0.95f), new Color(1f, 0.7f, 1f));
            p.GlowColor = new Color(1.3f, 0.45f, 2.6f);
        }
        else
        {
            p.Skin = Skin("Asura light skin", new Color(0.93f, 0.66f, 0.22f), new Color(0.85f, 0.22f, 0.1f), new Color(1f, 0.93f, 0.74f));
            p.Bone = OrganicMesh.Bone("Asura light bone", new Color(0.98f, 0.95f, 0.86f), new Color(0.4f, 0.18f, 0.06f), 16f);
            p.Flesh = Skin("Asura light flesh", new Color(0.78f, 0.16f, 0.1f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.85f, 0.5f));
            p.GlowColor = new Color(2.4f, 1.5f, 0.35f);
        }
        p.Glow = OrganicMesh.Glow("Asura glow " + key, p.GlowColor);
        palettes[key] = p;
        return p;
    }

    /// <summary>The radius function of <see cref="Lumpy"/>, so parts can be set onto its surface.</summary>
    public static float LumpyRadius(Vector3 d, float amount, float seed, System.Func<Vector3, float> shape) =>
        (shape != null ? shape(d) : 1f) * (1f + amount * Noise(d, seed));

    /// <summary>A point on a <see cref="Lumpy"/> surface in the given direction, lifted off it by lift metres.</summary>
    public static Vector3 OnSurface(Vector3 direction, Vector3 scale, float amount, float seed, System.Func<Vector3, float> shape, float lift = 0f)
    {
        Vector3 d = direction.normalized;
        Vector3 p = Vector3.Scale(d * LumpyRadius(d, amount, seed, shape), scale);
        return p + p.normalized * lift;
    }

    /// <summary>Membrane with small tears; contour lines, tear lips and the small hard highlight in the given colour.</summary>
    static Material Skin(string name, Color skin, Color inner, Color lines)
    {
        var m = OrganicMesh.Membrane(name, skin, inner, 0.05f, 13f, 7f);
        if (m.HasProperty("_LineColor")) m.SetColor("_LineColor", lines);
        if (m.HasProperty("_LineOpacity")) m.SetFloat("_LineOpacity", 0.65f);
        if (m.HasProperty("_HighlightSize")) m.SetFloat("_HighlightSize", 0.012f);   // the hard highlight is drawn in the line colour
        return m;
    }

    static float Noise(Vector3 d, float seed) =>
        Mathf.Sin(d.x * 5.3f + seed) * Mathf.Sin(d.y * 4.1f + seed * 1.7f) * Mathf.Sin(d.z * 6.2f + seed * 0.6f);

    /// <summary>
    /// A deformed sphere: radius(direction) times the scale. uv0 carries the surface position so the membrane's
    /// tears stay put; uv1.x the limb id (varies the tear pattern).
    /// </summary>
    public static Mesh Blob(string key, Vector3 scale, System.Func<Vector3, float> radius, int latitudes = 10, int longitudes = 14, float limb = 0f)
    {
        if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
        var tris = new List<int>();
        Vector3[] d = OrganicMesh.Sphere(latitudes, longitudes, tris, 0);
        var v = new Vector3[d.Length];
        var uv = new List<Vector3>(d.Length);
        var uv1 = new List<Vector2>(d.Length);
        for (int i = 0; i < d.Length; i++)
        {
            v[i] = Vector3.Scale(d[i] * radius(d[i]), scale);
            uv.Add(v[i] * 3f);
            uv1.Add(new Vector2(limb, 0f));
        }
        return Store(key, v, tris, uv, uv1);
    }

    /// <summary>Lumpy blob with a seeded wobble (amount 0..0.3).</summary>
    public static Mesh Lumpy(string key, Vector3 scale, float amount, float seed, System.Func<Vector3, float> shape = null, float limb = 0f) =>
        Blob(key, scale, d => LumpyRadius(d, amount, seed, shape), 10, 14, limb);

    /// <summary>A capped tube along fixed centre points (local space), radius over 0..1 of its length.</summary>
    public static Mesh Tube(string key, Vector3[] centres, System.Func<float, float> radius, int rings = 12, int sides = 8, float limb = 0f, bool capped = true)
    {
        if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
        var line = new Vector3[rings];
        for (int r = 0; r < rings; r++) line[r] = Curve(centres, r / (float)(rings - 1));
        var v = new Vector3[rings * sides + 2];
        OrganicMesh.Tube(v, 0, line, rings, sides, radius);
        var tris = new List<int>();
        OrganicMesh.Strip(tris, 0, rings, sides, true, false);
        int a = rings * sides, b = a + 1;
        v[a] = line[0]; v[b] = line[rings - 1];
        int last = (rings - 1) * sides;
        for (int s = 0; s < sides && capped; s++)
        {
            int n = (s + 1) % sides;
            tris.Add(a); tris.Add(n); tris.Add(s);
            tris.Add(b); tris.Add(last + s); tris.Add(last + n);
        }
        var uv = new List<Vector3>(v.Length);
        var uv1 = new List<Vector2>(v.Length);
        for (int i = 0; i < v.Length; i++) { uv.Add(v[i] * 3f); uv1.Add(new Vector2(limb, 0f)); }
        return Store(key, v, tris, uv, uv1);
    }

    /// <summary>
    /// A curved armour plate: a patch of a cylinder round the X axis (radius R, half width W, angular span),
    /// rounded at its ends, with an outer and an inner sheet so it can be seen from both sides.
    /// </summary>
    public static Mesh Plate(string key, float radius, float halfWidth, float span, float thickness)
    {
        if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
        const int rows = 9, cols = 5;
        int sheet = rows * cols;
        var v = new Vector3[sheet * 2];
        for (int layer = 0; layer < 2; layer++)
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float x = -1f + 2f * r / (rows - 1);
                float a = (c / (float)(cols - 1) - 0.5f) * span;
                float round = Mathf.Sqrt(Mathf.Max(0f, 1f - 0.6f * x * x));
                float rr = radius * round + (layer == 0 ? 0f : -thickness);
                // Edges thin out: lift the middle of each plate a little (a ridge).
                rr += (layer == 0 ? 1f : 0f) * thickness * 0.6f * Mathf.Cos(x * 1.4f) * Mathf.Cos(a / span * Mathf.PI);
                v[layer * sheet + r * cols + c] = new Vector3(x * halfWidth * Mathf.Lerp(1f, 0.85f, Mathf.Abs(a / span) * 2f), rr * Mathf.Cos(a), rr * Mathf.Sin(a));
            }
        var tris = new List<int>();
        OrganicMesh.Strip(tris, 0, rows, cols, false, true);
        OrganicMesh.Strip(tris, sheet, rows, cols, false, false);
        var uv = new List<Vector3>(v.Length);
        var uv1 = new List<Vector2>(v.Length);
        for (int i = 0; i < v.Length; i++) { uv.Add(v[i] * 3f); uv1.Add(Vector2.zero); }
        return Store(key, v, tris, uv, uv1);
    }

    /// <summary>
    /// Folds parts that never move against their joint into one mesh (same material only), so a fighter is a dozen
    /// renderers instead of forty. The result is cached by key: every individual of a kind is built the same way.
    /// </summary>
    public static Mesh Merged(string key, List<MeshRenderer> parts, Transform joint)
    {
        if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
        var combine = new CombineInstance[parts.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            Transform t = parts[i].transform;
            combine[i] = new CombineInstance
            {
                mesh = parts[i].GetComponent<MeshFilter>().sharedMesh,
                transform = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale)
            };
        }
        var mesh = new Mesh { name = "Asura " + key, hideFlags = HideFlags.DontSave };
        mesh.CombineMeshes(combine, true, true);
        mesh.RecalculateBounds();
        meshes[key] = mesh;
        return mesh;
    }

    static Mesh Store(string key, Vector3[] v, List<int> tris, List<Vector3> uv, List<Vector2> uv1)
    {
        var mesh = new Mesh { name = "Asura " + key, hideFlags = HideFlags.DontSave };
        mesh.vertices = v;
        mesh.SetTriangles(tris, 0);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, uv1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        meshes[key] = mesh;
        return mesh;
    }

    /// <summary>Smooth curve through points (Catmull-Rom), t in 0..1.</summary>
    public static Vector3 Curve(Vector3[] p, float t)
    {
        int n = p.Length;
        if (n == 1) return p[0];
        float x = Mathf.Clamp01(t) * (n - 1);
        int i = Mathf.Min((int)x, n - 2);
        float u = x - i;
        Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, n - 1)];
        return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
    }

    /// <summary>A child holding a shared mesh; shadows only where asked.</summary>
    public static MeshRenderer Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Quaternion rotation, bool shadows = false)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return renderer;
    }

    /// <summary>An empty joint to rotate parts about.</summary>
    public static Transform Joint(string name, Transform parent, Vector3 position, Quaternion rotation)
    {
        var t = new GameObject(name).transform;
        t.gameObject.layer = parent.gameObject.layer;
        t.SetParent(parent, false);
        t.localPosition = position;
        t.localRotation = rotation;
        return t;
    }

    /// <summary>A small glowing sphere (eyes, beads, cores).</summary>
    public static MeshRenderer Bead(string name, Transform parent, Material material, Vector3 position, float size)
    {
        var go = VisualPrimitive.Create(PrimitiveType.Sphere);
        go.name = name;
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = Vector3.one * size;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }
}
