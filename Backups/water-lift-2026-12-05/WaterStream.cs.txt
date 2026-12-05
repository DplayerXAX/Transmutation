using UnityEngine;

/// <summary>
/// A flowing water column: a tube mesh along a smooth line through given points, drawn with
/// Capstone/World/WaterRibbon (2026-12-01): the shader flattens it into a twisting, swaying ribbon of glassy water with
/// wrinkles running along it, lipped edges and broken-up ends (toon by default, like the other water).
/// An end that lies in a gravity blob is joined to it instead: the blob's surface flares out along the stream (FindNeck)
/// and the stream, round and still there, fades in over that neck (2026-12-02). Its width wavers
/// along the length and narrows towards both ends. A little spray leaves near the end. Before 2026-12-01 it used the
/// round RisingWater tube (backup in Backups/stream-flora-2026-12-01).
/// Used for the columns between blobs in the crack region (WaterTerrain, bent line from blob to blob) and for the
/// Column and Fall shapes of WaterBody (any points, flow either way). As a water volume it reports its flow along the
/// line; the WaterSystem carries creatures along it, and the player can ride the thin ones (WaterRide).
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
    private float radius, speed = 4.5f, nextSpray, seed;
    private bool visualOnly;
    private float[] room;   // 0..1 per sample: how freely the ribbon may sway (rock close by = less)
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
        if (from != null) from.Attach(s);
        if (to != null) to.Attach(s);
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

    /// <summary>Only the look (ribbon and blob joins) along the given points; not a water volume of its own.</summary>
    public static WaterStream CreateVisual(Transform parent, string name, Vector3[] points, float radius, float speed)
    {
        WaterStream s = Make(parent, name, null, radius, speed);
        s.visualOnly = true;
        WaterSystem.Unregister(s);
        s.BuildFrom(points, false);
        return s;
    }

    private static WaterStream Make(Transform parent, string name, WaterBody body, float radius, float speed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<WaterStream>();
        s.Body = body; s.radius = radius; s.speed = speed; s.seed = Random.value * 10f;
        count++;
        return s;
    }

    private void OnEnable() { if (!visualOnly) WaterSystem.Register(this); if (Application.isPlaying) StartCoroutine(WaitForBlobs()); }
    private void OnDisable() => WaterSystem.Unregister(this);

    // An authored column (CreatePath) whose end lies in a blob joins it too. Looked for after everything is built.
    private System.Collections.IEnumerator WaitForBlobs()
    {
        yield return new WaitForSeconds(1f);
        FindBlobs();
        // Then the line is moved off the rock, one pass a frame (the shafts and decor are there by now).
        var world = FindFirstObjectByType<ProceduralWorld>();
        if (world == null || line.Length < 3) yield break;
        bool moved = false;
        for (int k = 0; k < 8; k++)
        {
            yield return null;
            if (!AvoidPass(world)) break;
            moved = true;
        }
        yield return null;
        MeasureRoom(1 << world.TerrainLayer);
        if (moved || room != null) BuildMesh();
    }

    // Space the ribbon needs round its centre line (wide axis and sway in the shader).
    private float Clearance => Mathf.Max(0.5f, radius * 2.3f);

    // Pushes every sample that is closer than Clearance to rock, or runs into a blob it does not belong to, away from it
    // and smooths the line. Ends stay. True when something moved.
    private bool AvoidPass(ProceduralWorld world)
    {
        int mask = 1 << world.TerrainLayer, n = line.Length;
        float need = Clearance;
        var push = new Vector3[n];
        bool any = false;
        for (int i = 1; i < n - 1; i++)
        {
            Vector3 p = line[i], d = Vector3.zero;
            foreach (GravityWell w in GravityWell.All)
            {
                if (w == null || w == From || w == To) continue;
                float close = w.Distance(p);
                if (close < need) d += w.Normal(p) * Mathf.Min(need - close, 1f);
            }
            if (Physics.CheckSphere(p, need, mask, QueryTriggerInteraction.Ignore) || world.SampleDensity(p) > 0f)
            {
                if (world.SampleDensity(p) > 0f)
                {
                    const float e = 0.6f;
                    var g = new Vector3(world.SampleDensity(p + Vector3.right * e) - world.SampleDensity(p - Vector3.right * e),
                        world.SampleDensity(p + Vector3.up * e) - world.SampleDensity(p - Vector3.up * e),
                        world.SampleDensity(p + Vector3.forward * e) - world.SampleDensity(p - Vector3.forward * e));
                    d += (g.sqrMagnitude > 1e-6f ? -g.normalized : Vector3.up) * 1.2f;
                }
                else
                {
                    Vector3 t = (line[i + 1] - line[i - 1]).normalized;
                    Vector3 a = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(t, a);
                    for (int k = 0; k < 8; k++)
                    {
                        float angle = k * Mathf.PI * 0.25f;
                        Vector3 dir = a * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                        if (Physics.Raycast(p, dir, out RaycastHit hit, need, mask, QueryTriggerInteraction.Ignore)) d -= dir * (need - hit.distance) * 0.6f;
                    }
                }
            }
            if (d.sqrMagnitude < 1e-4f) continue;
            push[i] = Vector3.ClampMagnitude(d, 1.5f);
            any = true;
        }
        if (!any) return false;
        // Spread along the line so it bends instead of kinking; the ends (about 2 m) stay in what they pour from and into.
        for (int pass = 0; pass < 4; pass++)
        {
            var soft = new Vector3[n];
            for (int i = 1; i < n - 1; i++)
            {
                Vector3 mean = push[i - 1] * 0.25f + push[i] * 0.5f + push[i + 1] * 0.25f;
                soft[i] = mean.sqrMagnitude > push[i].sqrMagnitude ? mean : Vector3.Lerp(push[i], mean, 0.5f);
            }
            push = soft;
        }
        float total = along[n - 1];
        for (int i = 1; i < n - 1; i++)
            line[i] += push[i] * Mathf.SmoothStep(0f, 1f, Mathf.Min(along[i], total - along[i]) / 2f);
        for (int pass = 0; pass < 2; pass++)
        {
            Vector3 last = line[0];
            for (int i = 1; i < n - 1; i++)
            {
                Vector3 here = line[i];
                line[i] = last * 0.25f + here * 0.5f + line[i + 1] * 0.25f;
                last = here;
            }
        }
        for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector3.Distance(line[i - 1], line[i]);
        return true;
    }

    private void MeasureRoom(int mask)
    {
        room = new float[line.Length];
        for (int i = 0; i < line.Length; i++)
        {
            room[i] = 1f;
            for (int k = 3; k >= 1; k--)
                if (Physics.CheckSphere(line[i], Mathf.Lerp(radius * 1.1f, Clearance, k / 3f), mask, QueryTriggerInteraction.Ignore)) room[i] = (k - 1) / 3f;
        }
        // The narrowest place holds the ribbon still a little before and after it.
        for (int pass = 0; pass < 4; pass++)
            for (int i = 1; i < room.Length - 1; i++) room[i] = Mathf.Min(room[i], (room[i - 1] + room[i + 1]) * 0.5f + 0.1f);
    }

    private void FindBlobs()
    {
        if (line.Length < 2 || (From != null && To != null)) return;
        bool changed = false;
        if (From == null && (From = BlobAt(line[0])) != null) { From.Attach(this); changed = true; }
        if (To == null && (To = BlobAt(line[line.Length - 1])) != null) { To.Attach(this); changed = true; }
        if (changed) BuildMesh();
    }

    private static GravityWell BlobAt(Vector3 p)
    {
        foreach (GravityWell w in GravityWell.All)
            if (w.WaterBounds.Contains(p) && w.Distance(p) < 0f) return w;
        return null;
    }

    // ---------------- Join with a blob ----------------

    private static readonly int JoinId = Shader.PropertyToID("_Join"), GuideId = Shader.PropertyToID("_Guide");
    private float joinStart = -1f, joinEnd = -1f, joinLength = 1.5f;

    /// <summary>The neck this stream draws out of a blob it starts or ends in: base inside the blob, tip out along the
    /// stream (xyz, radius w). False when the line does not cross the blob's surface.</summary>
    public bool FindNeck(GravityWell well, out Vector4 from, out Vector4 to)
    {
        from = to = Vector4.zero;
        if (line.Length < 2) return false;
        bool atEnd = well == To;
        float total = along[along.Length - 1], half = total * 0.5f;
        // First sample (from that end) outside the water, then the crossing in between.
        int n = line.Length, step = atEnd ? -1 : 1, k = atEnd ? n - 1 : 0;
        float at = -1f, last = well.Distance(line[k]);
        if (last < 0f)
        {
            for (int i = k + step; i >= 0 && i < n; i += step)
            {
                float m = atEnd ? total - along[i] : along[i];
                if (m > half) break;
                float d = well.Distance(line[i]);
                if (d >= 0f)
                {
                    float m0 = atEnd ? total - along[i - step] : along[i - step];
                    at = Mathf.Lerp(m0, m, -last / Mathf.Max(d - last, 1e-4f));
                    break;
                }
                last = d;
            }
        }
        if (atEnd) joinEnd = at; else joinStart = at;
        joinLength = Mathf.Min(Mathf.Clamp(radius * 9f, 2.4f, 4.5f), total * 0.3f);
        PushJoin();
        if (at < 0f) return false;
        Vector3 a = AtMetres(atEnd ? total - at + 1f : at - 1f);
        Vector3 b = AtMetres(atEnd ? total - at - joinLength : at + joinLength);
        from = new Vector4(a.x, a.y, a.z, Mathf.Max(0.5f, radius * 2.6f));
        to = new Vector4(b.x, b.y, b.z, radii[Nearest(b, atEnd)] * 1.38f);
        return true;
    }

    private int Nearest(Vector3 p, bool fromEnd)
    {
        int best = fromEnd ? line.Length - 1 : 0;
        for (int i = 0; i < line.Length; i++) if ((line[i] - p).sqrMagnitude < (line[best] - p).sqrMagnitude) best = i;
        return best;
    }

    private Vector3 AtMetres(float m)
    {
        if (m <= 0f) return line[0];
        for (int i = 1; i < line.Length; i++)
            if (along[i] >= m) return Vector3.Lerp(line[i - 1], line[i], (m - along[i - 1]) / Mathf.Max(along[i] - along[i - 1], 1e-4f));
        return line[line.Length - 1];
    }

    // x, y = metres from the start / end where the water surface is crossed (-1 = free end), z = neck length, w = total.
    private void PushJoin()
    {
        if (meshRenderer == null) return;
        block ??= new MaterialPropertyBlock();
        block.SetFloat(GuideId, Ridable ? 1f : 0f);
        block.SetVector(JoinId, new Vector4(joinStart, joinEnd, joinLength, along.Length > 0 ? along[along.Length - 1] : 1f));
        meshRenderer.SetPropertyBlock(block);
    }

    private void OnDestroy()
    {
        if (From != null) From.Detach(this);
        if (To != null) To.Detach(this);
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
            // Free ends only: an end in a blob keeps its width and meets the blob's neck.
            float taper = Mathf.Min(From != null ? 1f : u * 5f, To != null ? 1f : (1f - u) * 5f);
            r *= Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, taper));
            radii[i] = r;
            bounds.Encapsulate(line[i]);
            for (int j = 0; j <= Round; j++)
            {
                float a = j / (float)Round * Mathf.PI * 2f;
                Vector3 dir = n * Mathf.Cos(a) + b * Mathf.Sin(a);
                int v = i * (Round + 1) + j;
                vertices[v] = line[i] + dir * r - origin;
                normals[v] = dir;
                tangents[v] = new Vector4(t.x, t.y, t.z, room != null ? room[i] : 1f);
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
        Mesh old = GetComponent<MeshFilter>().sharedMesh;
        if (old != null) { if (Application.isPlaying) Destroy(old); else DestroyImmediate(old); }
        GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>() != null ? GetComponent<MeshRenderer>() : gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        // Own speed or look (authored bodies) through a property block; the crack columns share the material as is.
        if (Body != null || Mathf.Abs(speed - 4.5f) > 0.01f)
        {
            block ??= new MaterialPropertyBlock();
            block.SetFloat("_Speed", speed);
            if (Body != null)
            {
                block.SetFloat("_Clarity", Body.clarity);
                block.SetColor("_TintColor", Body.tintColor);
                block.SetFloat("_TintDepth", Body.tintDepth);
            }
            meshRenderer.SetPropertyBlock(block);
        }
        PushJoin();
    }

    /// <summary>Length of the centre line (m), and the flow along it (m/s, negative = towards the first point).</summary>
    public float Metres => along.Length == 0 ? 0f : along[along.Length - 1];
    public float Speed => speed;

    /// <summary>A point of the centre line, u = 0..1.</summary>
    public Vector3 PointAt(float u)
    {
        if (line.Length == 0) return transform.position;
        float f = Mathf.Clamp01(u) * (line.Length - 1);
        int i = Mathf.Min(line.Length - 2, Mathf.FloorToInt(f));
        return Vector3.Lerp(line[i], line[i + 1], f - i);
    }

    // ---------------- Water volume (WaterSystem) ----------------

    public Bounds WaterBounds => bounds;
    public bool GenericContact => Ridable || Body != null;   // creatures are carried by every thin stream too

    // ---------------- Riding (WaterRide) ----------------

    /// <summary>The player can ride it: the thin columns, not the two reverse waterfalls.</summary>
    public bool Ridable => !visualOnly && line.Length > 2 && (Body == null || Body.shape == WaterBody.Shape.Column);
    /// <summary>Metres along where it leaves its first blob, and where a ride ends.</summary>
    public float MouthAt => Mathf.Max(0f, joinStart);
    public float ExitAt => along.Length == 0 ? 0f : along[along.Length - 1] - Mathf.Max(0.3f, joinEnd);

    /// <summary>The nearest point of the centre line: metres along, direction of the flow, radius there.</summary>
    public void Locate(Vector3 p, out float metres, out Vector3 axis, out Vector3 tangent, out float r)
    {
        float best = float.MaxValue;
        metres = 0f; axis = line[0]; tangent = Vector3.up; r = radius;
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Vector3 ab = line[i + 1] - line[i];
            float u = Mathf.Clamp01(Vector3.Dot(p - line[i], ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            Vector3 q = line[i] + ab * u;
            float d = (p - q).sqrMagnitude;
            if (d >= best) continue;
            best = d; axis = q; metres = Mathf.Lerp(along[i], along[i + 1], u);
            tangent = ab.normalized; r = Mathf.Lerp(radii[i], radii[i + 1], u);
        }
    }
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
