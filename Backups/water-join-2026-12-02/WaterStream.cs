using UnityEngine;

/// <summary>
/// A flowing water column: a tube mesh along a smooth line through given points, drawn with
/// Capstone/World/WaterRibbon (2026-12-01): the shader flattens it into a twisting, swaying ribbon of glassy water with
/// wrinkles running along it, lipped edges and broken-up ends (toon by default, like the other water). Its width wavers
/// along the length and narrows towards both ends. A little spray leaves near the end. Before 2026-12-01 it used the
/// round RisingWater tube (backup in Backups/stream-flora-2026-12-01).
/// Used for the columns between blobs in the crack region (WaterTerrain, bent line from blob to blob) and for the
/// Column and Fall shapes of WaterBody (any points, flow either way). As a water volume it reports its flow along the
/// line; the WaterSystem only moves creatures in it when it belongs to an authored WaterBody (GenericContact).
/// </summary>
public sealed class WaterStream : MonoBehaviour, IWaterVolume
{
    public GravityWell From { get; private set; }
    public GravityWell To { get; private set; }
    public Vector3 Start => line.Length > 0 ? line[0] : transform.position;
    public Vector3 End => line.Length > 0 ? line[line.Length - 1] : transform.position;
    public WaterBody Body { get; private set; }

    private Vector3[] line = new Vector3[0];
    private float[] radii = new float[0];
    private float[] along = new float[0];
    private float radius, speed = 4.5f, nextSpray;
    private Bounds bounds;
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock block;
    private static Material material;
    private static int count;

    /// <summary>A column from start to end, bowed towards "bend" (a quadratic curve). radius = usual half-width (m).</summary>
    public static WaterStream Create(Transform parent, string name, GravityWell from, GravityWell to, Vector3 start, Vector3 bendPoint, Vector3 end, float radius)
    {
        var pts = new Vector3[3] { start, bendPoint, end };
        WaterStream s = Make(parent, name, null, radius, 4.5f);
        s.From = from; s.To = to;
        s.BuildFrom(pts, true);
        return s;
    }

    /// <summary>A column or fall through world points (smooth curve through them). speed > 0 flows from the first point
    /// to the last, speed &lt; 0 the other way (m/s).</summary>
    public static WaterStream CreatePath(Transform parent, string name, Vector3[] points, float radius, float speed, WaterBody body)
    {
        WaterStream s = Make(parent, name, body, radius, speed);
        s.BuildFrom(points, false);
        return s;
    }

    private static WaterStream Make(Transform parent, string name, WaterBody body, float radius, float speed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<WaterStream>();
        s.Body = body; s.radius = radius; s.speed = speed;
        count++;
        return s;
    }

    private void OnEnable() => WaterSystem.Register(this);
    private void OnDisable() => WaterSystem.Unregister(this);

    private void OnDestroy()
    {
        if (--count <= 0 && material != null) { if (Application.isPlaying) Destroy(material); else DestroyImmediate(material); material = null; count = 0; }
    }

    // ---------------- The line ----------------

    // Samples the curve every half metre: a quadratic through 3 points (bezier = true) or Catmull-Rom through all.
    private void BuildFrom(Vector3[] pts, bool bezier)
    {
        if (pts == null || pts.Length < 2) return;
        // Flowing backwards: the line runs the other way, so the streaks still run with the flow.
        if (speed < 0f) { System.Array.Reverse(pts); speed = -speed; }
        var list = new System.Collections.Generic.List<Vector3>();
        if (bezier && pts.Length == 3)
        {
            float length = Vector3.Distance(pts[0], pts[1]) + Vector3.Distance(pts[1], pts[2]);
            int n = Mathf.Clamp(Mathf.CeilToInt(length / 0.5f), 8, 120);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1), w = 1f - u;
                list.Add(w * w * pts[0] + 2f * w * u * pts[1] + u * u * pts[2]);
            }
        }
        else
        {
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.5f), 2, 80);
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    list.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            list.Add(pts[pts.Length - 1]);
        }
        line = list.ToArray();
        BuildMesh();
    }

    private void BuildMesh()
    {
        const int Round = 16;
        int rings = line.Length;
        transform.position = line[0];
        along = new float[rings];
        radii = new float[rings];
        for (int i = 1; i < rings; i++) along[i] = along[i - 1] + Vector3.Distance(line[i - 1], line[i]);
        float total = along[rings - 1];

        var vertices = new Vector3[rings * (Round + 1)];
        var normals = new Vector3[vertices.Length];
        var tangents = new Vector4[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var uv2 = new Vector2[vertices.Length];
        var uv3 = new System.Collections.Generic.List<Vector4>(vertices.Length);
        var triangles = new int[(rings - 1) * Round * 6];
        Vector3 origin = transform.position;
        Vector3 prevNormal = Vector3.zero;
        float seed = Random.value * 10f;
        bounds = new Bounds(line[0], Vector3.zero);
        for (int i = 0; i < rings; i++)
        {
            Vector3 t = (line[Mathf.Min(rings - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized;
            Vector3 n = i == 0 ? Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized
                               : Vector3.ProjectOnPlane(prevNormal, t).normalized;
            if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(t, Vector3.right).normalized;
            prevNormal = n;
            Vector3 b = Vector3.Cross(t, n);
            // Wavers along the length, narrows towards both ends.
            float u = along[i] / Mathf.Max(total, 0.01f);
            float r = radius * (1f + 0.25f * (Mathf.PerlinNoise(along[i] * 0.25f, seed) - 0.5f) * 2f);
            r *= Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 5f));
            radii[i] = r;
            bounds.Encapsulate(line[i]);
            for (int j = 0; j <= Round; j++)
            {
                float a = j / (float)Round * Mathf.PI * 2f;
                Vector3 dir = n * Mathf.Cos(a) + b * Mathf.Sin(a);
                int v = i * (Round + 1) + j;
                vertices[v] = line[i] + dir * r - origin;
                normals[v] = dir;
                tangents[v] = new Vector4(t.x, t.y, t.z, 1f);
                uv[v] = new Vector2(j / (float)Round, along[i]);
                uv2[v] = new Vector2(r, u);
                uv3.Add(new Vector4(n.x, n.y, n.z, seed * 0.1f));
            }
        }
        bounds.Expand(radius * 3f + 0.5f);
        int k = 0;
        for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < Round; j++)
            {
                int a = i * (Round + 1) + j, c = a + Round + 1;
                triangles[k++] = a; triangles[k++] = c; triangles[k++] = a + 1;
                triangles[k++] = a + 1; triangles[k++] = c; triangles[k++] = c + 1;
            }
        var mesh = new Mesh { name = "Water stream", hideFlags = HideFlags.DontSave };
        if (vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices; mesh.normals = normals; mesh.tangents = tangents; mesh.uv = uv; mesh.uv2 = uv2;
        mesh.SetUVs(2, uv3);
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one * (radius * 6f + 1.5f));

        if (material == null)
        {
            Shader shader = Shader.Find("Capstone/World/WaterRibbon");
            if (shader != null)
            {
                // Defaults live in the shader (ribbon shape, sway, wrinkles, toon look).
                material = new Material(shader) { name = "Water stream (runtime)" };
                material.SetFloat("_Speed", 4.5f);
            }
        }
        if (GetComponent<MeshFilter>() == null) gameObject.AddComponent<MeshFilter>();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>() != null ? GetComponent<MeshRenderer>() : gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        // Own speed or look (authored bodies) through a property block; the crack columns share the material as is.
        if (Body != null || Mathf.Abs(speed - 4.5f) > 0.01f)
        {
            block = new MaterialPropertyBlock();
            block.SetFloat("_Speed", speed);
            if (Body != null)
            {
                block.SetFloat("_Clarity", Body.clarity);
                block.SetColor("_TintColor", Body.tintColor);
                block.SetFloat("_TintDepth", Body.tintDepth);
            }
            meshRenderer.SetPropertyBlock(block);
        }
    }

    private Vector3 PointAt(float u)
    {
        if (line.Length == 0) return transform.position;
        float f = Mathf.Clamp01(u) * (line.Length - 1);
        int i = Mathf.Min(line.Length - 2, Mathf.FloorToInt(f));
        return Vector3.Lerp(line[i], line[i + 1], f - i);
    }

    // ---------------- Water volume (WaterSystem) ----------------

    public Bounds WaterBounds => bounds;
    public bool GenericContact => Body != null;
    public bool Swimmable => false;

    public bool SampleWater(Vector3 p, float margin, ref WaterSample s)
    {
        float best = float.MaxValue;
        int at = 0;
        float atU = 0f;
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Vector3 a = line[i], ab = line[i + 1] - a;
            float u = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            float d = (p - (a + ab * u)).sqrMagnitude;
            if (d < best) { best = d; at = i; atU = u; }
        }
        if (line.Length < 2) return false;
        float r = Mathf.Lerp(radii[at], radii[at + 1], atU);
        float dist = Mathf.Sqrt(best) - r;
        if (dist > margin) return false;
        s.inside = dist < 0f;
        s.depth = -dist;
        Vector3 tangent = (line[at + 1] - line[at]).normalized;
        s.toAxis = Vector3.Lerp(line[at], line[at + 1], atU) - p;
        s.flow = tangent * speed;
        s.gravity = Body != null ? Body.GravityAt(p) : Vector3.zero;
        s.timeDirection = Body != null ? Body.timeDirection : 0f;
        s.heat = Body != null ? Body.heat : 0f;
        return true;
    }

    /// <summary>A little spray near the end (called each frame by WaterTerrain, or by the owning WaterBody).</summary>
    public void Spray(WaterDrops drops, float time)
    {
        if (drops == null || line.Length < 2 || time < nextSpray) return;
        nextSpray = time + Random.Range(0.12f, 0.3f);
        if ((End - GravityWell.ViewPoint).sqrMagnitude > GravityWell.ShedDistance * GravityWell.ShedDistance) return;
        // Where the column pours into the target: about 85% of the way along.
        Vector3 at = PointAt(0.85f);
        Vector3 flow = (End - PointAt(0.8f)).normalized;
        Vector3 off = Random.insideUnitSphere;
        drops.Add(at + off * radius, -flow * Random.Range(0.6f, 1.6f) + off * 1.2f, Physics.gravity * 0.3f, Random.Range(0.4f, 0.8f), Random.Range(0.03f, 0.06f));
    }
}
