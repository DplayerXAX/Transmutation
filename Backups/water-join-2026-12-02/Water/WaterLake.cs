using UnityEngine;

/// <summary>
/// The Lake shape of a WaterBody: a flat rippled water surface at the body's height (a disc of Lake Radius) over a
/// volume Lake Depth deep. Rock above the level hides the surface by itself, so it fills whatever hollow it sits in.
/// Shader Capstone/World/WaterSurface (clear, tinted with depth, caustics on the bed, sparkle, shore foam).
/// As a water volume the player swims in it (WaterSystem) and creatures float, drift and age or rejuvenate.
/// </summary>
public sealed class WaterLake : MonoBehaviour, IWaterVolume
{
    public WaterBody Body { get; private set; }
    private Material material;
    private Bounds bounds;
    private float level, radius, depth;

    public static WaterLake Create(Transform parent, WaterBody body)
    {
        var go = new GameObject(body.name + " (lake surface)");
        go.transform.SetParent(parent, false);
        go.transform.position = parent.position;
        go.transform.rotation = Quaternion.identity;
        var lake = go.AddComponent<WaterLake>();
        lake.Body = body;
        lake.level = parent.position.y;
        lake.radius = Mathf.Max(0.5f, body.lakeRadius);
        lake.depth = Mathf.Max(0.2f, body.lakeDepth);
        lake.bounds = new Bounds(parent.position + Vector3.down * lake.depth * 0.5f, new Vector3(lake.radius * 2f, lake.depth + 0.6f, lake.radius * 2f));
        lake.BuildMesh();
        return lake;
    }

    private void OnEnable() => WaterSystem.Register(this);
    private void OnDisable() => WaterSystem.Unregister(this);
    private void OnDestroy() { if (material != null) Destroy(material); }

    // A disc of rings, finer near the middle; the shader adds the ripples.
    private void BuildMesh()
    {
        const int Rings = 24, Segments = 64;
        var vertices = new Vector3[1 + Rings * Segments];
        var uv = new Vector2[vertices.Length];
        vertices[0] = Vector3.zero;
        for (int r = 1; r <= Rings; r++)
        {
            float d = radius * Mathf.Pow(r / (float)Rings, 1.3f);
            for (int s = 0; s < Segments; s++)
            {
                float a = s / (float)Segments * Mathf.PI * 2f;
                int v = 1 + (r - 1) * Segments + s;
                vertices[v] = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                uv[v] = new Vector2(r / (float)Rings, 0f);
            }
        }
        var triangles = new int[Segments * 3 + (Rings - 1) * Segments * 6];
        int k = 0;
        for (int s = 0; s < Segments; s++) { triangles[k++] = 0; triangles[k++] = 1 + (s + 1) % Segments; triangles[k++] = 1 + s; }
        for (int r = 1; r < Rings; r++)
            for (int s = 0; s < Segments; s++)
            {
                int a = 1 + (r - 1) * Segments + s, b = 1 + (r - 1) * Segments + (s + 1) % Segments;
                int c = a + Segments, d = b + Segments;
                triangles[k++] = a; triangles[k++] = b; triangles[k++] = c;
                triangles[k++] = b; triangles[k++] = d; triangles[k++] = c;
            }
        var mesh = new Mesh { name = "Lake surface", hideFlags = HideFlags.DontSave };
        mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + new Vector3(0f, 1f, 0f));
        Shader shader = Shader.Find("Capstone/World/WaterSurface");
        if (shader != null) material = new Material(shader) { name = "Lake surface (runtime)" };
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        ApplyLook();
    }

    /// <summary>Copies Clarity, Tint Colour, Tint Depth and Caustic Strength from the body.</summary>
    public void ApplyLook()
    {
        if (material == null || Body == null) return;
        material.SetFloat("_Clarity", Body.clarity);
        material.SetColor("_TintColor", Body.tintColor);
        material.SetFloat("_TintDepth", Body.tintDepth);
        material.SetFloat("_CausticStrength", Body.causticStrength);
    }

    // ---------------- Water volume (WaterSystem) ----------------

    public Bounds WaterBounds => bounds;
    public bool GenericContact => true;
    public bool Swimmable => true;

    public bool SampleWater(Vector3 p, float margin, ref WaterSample s)
    {
        Vector3 c = transform.position;
        float flat = new Vector2(p.x - c.x, p.z - c.z).magnitude;
        if (flat > radius + margin) return false;
        float below = level - p.y;                     // metres under the surface
        if (below < -margin || below > depth + margin) return false;
        s.inside = below > 0f && below < depth && flat < radius;
        s.depth = Mathf.Min(below, depth - below, radius - flat);
        s.gravity = Body != null ? Body.GravityAt(p) : Vector3.down * 9.81f;
        s.flow = Body != null ? Body.flow : Vector3.zero;
        s.timeDirection = Body != null ? Body.timeDirection : 0f;
        s.heat = Body != null ? Body.heat : 0f;
        return true;
    }
}
