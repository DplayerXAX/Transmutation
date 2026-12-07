using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Small shared helpers for creatures whose skin is a code-built mesh rebuilt each frame
/// (Echo Bat, Flash Bloom). Materials use the same line shaders as the Tentacle Creature.
/// </summary>
public static class OrganicMesh
{
    /// <summary>A dynamic mesh with fixed bounds, so renderer culling works without recalculating them.</summary>
    public static Mesh NewDynamic(string name, Vector3[] vertices, List<int> triangles, Bounds bounds)
    {
        var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.bounds = bounds;
        return mesh;
    }

    /// <summary>Writes new vertex positions and keeps the fixed bounds.</summary>
    public static void Push(Mesh mesh, Vector3[] vertices, Bounds bounds)
    {
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.bounds = bounds;
    }

    public static MeshRenderer AddRenderer(string name, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    /// <summary>Opaque wet skin with drifting tears; back faces show the coloured inner flesh.</summary>
    public static Material Membrane(string name, Color skin, Color inner, float tears, float tearScale, float ringsPerMetre)
    {
        var shader = Shader.Find("Capstone/Creatures/Membrane");
        if (shader == null) return Plain(name, skin);
        var m = new Material(shader) { name = name };
        m.SetFloat("_Cull", 0f);
        m.SetColor("_BaseColor", skin);
        m.SetColor("_InnerColor", inner);
        m.SetColor("_LineColor", Color.white);
        m.SetFloat("_TearAmount", tears);
        m.SetFloat("_TearScale", tearScale);
        m.SetFloat("_RingFrequency", ringsPerMetre);
        m.SetFloat("_RingKeep", 0.5f);
        m.SetFloat("_LineOpacity", 0.8f);
        m.SetFloat("_RimBrightness", 0.35f);
        return m;
    }

    /// <summary>Pale bone with thin dark contour rings (the tentacle joints' look).</summary>
    public static Material Bone(string name, Color color, Color lines, float ringsPerMetre)
    {
        var shader = Shader.Find("Capstone/Creatures/TentacleLines");
        if (shader == null) return Plain(name, color);
        var m = new Material(shader) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetColor("_LineColor", lines);
        m.SetFloat("_RingFrequency", ringsPerMetre);
        return m;
    }

    /// <summary>Unlit HDR glow, not fogged (always included: it lives in a Resources folder).</summary>
    public static Material Glow(string name, Color color)
    {
        var shader = Shader.Find("Capstone/Cave/Glow");
        var m = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        if (shader != null) { m.SetFloat("_Core", 0.8f); m.SetFloat("_Rim", 1.6f); }
        m.SetColor("_Color", color);
        m.SetColor("_BaseColor", color);
        return m;
    }

    /// <summary>Additive vertex-colour lines; black vertices are invisible.</summary>
    public static Material GlowLine(string name)
    {
        var shader = Shader.Find("Capstone/Cave/GlowLine");
        var m = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        if (shader != null) m.SetFloat("_Glow", 1.5f);
        return m;
    }

    static Material Plain(string name, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        return m;
    }

    /// <summary>
    /// Quads between rows of vertices (index = start + row * cols + col).
    /// Default order faces along cross(column step, row step); flip reverses it. Wrap closes each row into a ring.
    /// </summary>
    public static void Strip(List<int> triangles, int start, int rows, int cols, bool wrap, bool flip)
    {
        int quads = wrap ? cols : cols - 1;
        for (int r = 0; r < rows - 1; r++)
        for (int c = 0; c < quads; c++)
        {
            int a = start + r * cols + c;
            int b = start + r * cols + (c + 1) % cols;
            int d = a + cols;
            int e = b + cols;
            if (!flip) { triangles.Add(a); triangles.Add(b); triangles.Add(d); triangles.Add(b); triangles.Add(e); triangles.Add(d); }
            else { triangles.Add(a); triangles.Add(d); triangles.Add(b); triangles.Add(b); triangles.Add(d); triangles.Add(e); }
        }
    }

    /// <summary>Unit directions of a sphere with single pole vertices, and outward triangles.</summary>
    public static Vector3[] Sphere(int latitudes, int longitudes, List<int> triangles, int start)
    {
        var directions = new List<Vector3> { Vector3.up };
        for (int i = 1; i < latitudes; i++)
        {
            float theta = Mathf.PI * i / latitudes;
            for (int j = 0; j < longitudes; j++)
            {
                float phi = 2f * Mathf.PI * j / longitudes;
                directions.Add(new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi)));
            }
        }
        directions.Add(Vector3.down);
        Vector3[] d = directions.ToArray();
        void Outward(int a, int b, int c)
        {
            bool outward = Vector3.Dot(Vector3.Cross(d[b] - d[a], d[c] - d[a]), d[a] + d[b] + d[c]) > 0f;
            triangles.Add(start + a); triangles.Add(start + (outward ? b : c)); triangles.Add(start + (outward ? c : b));
        }
        int bottom = d.Length - 1;
        for (int j = 0; j < longitudes; j++)
        {
            int next = (j + 1) % longitudes;
            Outward(0, 1 + j, 1 + next);
            for (int i = 0; i < latitudes - 2; i++)
            {
                int a = 1 + i * longitudes + j, b = 1 + i * longitudes + next;
                Outward(a, a + longitudes, b);
                Outward(b, a + longitudes, b + longitudes);
            }
            int lastRow = 1 + (latitudes - 2) * longitudes;
            Outward(bottom, lastRow + next, lastRow + j);
        }
        return d;
    }

    /// <summary>Moves a point that is inside an ellipsoid out onto its surface (keeps skin from clipping into a body).</summary>
    public static Vector3 PushOut(Vector3 point, Vector3 centre, Vector3 radii)
    {
        Vector3 q = new Vector3((point.x - centre.x) / radii.x, (point.y - centre.y) / radii.y, (point.z - centre.z) / radii.z);
        float m = q.sqrMagnitude;
        if (m >= 1f) return point;
        q = m > 1e-8f ? q / Mathf.Sqrt(m) : Vector3.up;
        return centre + Vector3.Scale(q, radii);
    }

    /// <summary>Damped spring step; slightly under-damped settings give a soft, living overshoot.</summary>
    public static void Spring(ref float value, ref float velocity, float target, float stiffness, float damping, float deltaTime)
    {
        velocity += (stiffness * (target - value) - damping * velocity) * deltaTime;
        value += velocity * deltaTime;
    }

    /// <summary>Rings around a centre-line: one ring of `sides` points per centre point, frames carried along without twist.</summary>
    public static void Tube(Vector3[] vertices, int start, Vector3[] centres, int count, int sides, System.Func<float, float> radiusAt)
    {
        Vector3 tangent = (centres[Mathf.Min(1, count - 1)] - centres[0]).normalized;
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.up;
        Vector3 normal = Vector3.Cross(tangent, Vector3.up);
        if (normal.sqrMagnitude < 1e-4f) normal = Vector3.Cross(tangent, Vector3.right);
        normal.Normalize();
        for (int r = 0; r < count; r++)
        {
            Vector3 along = centres[Mathf.Min(r + 1, count - 1)] - centres[Mathf.Max(r - 1, 0)];
            if (along.sqrMagnitude > 1e-10f) tangent = along.normalized;
            Vector3 projected = Vector3.ProjectOnPlane(normal, tangent);
            if (projected.sqrMagnitude > 1e-8f) normal = projected.normalized;
            Vector3 binormal = Vector3.Cross(tangent, normal);
            float radius = radiusAt(r / (float)Mathf.Max(1, count - 1));
            for (int s = 0; s < sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                vertices[start + r * sides + s] = centres[r] + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * radius;
            }
        }
    }
}

/// <summary>
/// A simple hanging or trailing chain (Verlet): point 0 is pinned to a root, the rest swing, lag and settle.
/// Used for tentacles, feelers and roots that should follow the body a little later.
/// </summary>
public sealed class SoftChain
{
    public readonly Vector3[] Points, Previous;
    public readonly float Link;

    public SoftChain(int count, float link)
    {
        Points = new Vector3[count];
        Previous = new Vector3[count];
        Link = link;
    }

    public void Reset(Vector3 root, Vector3 direction)
    {
        for (int i = 0; i < Points.Length; i++) Points[i] = Previous[i] = root + direction * (Link * i);
    }

    /// <summary>One step. Stiffness pulls each point toward its rest place along restDirection; floorY keeps points above a height.</summary>
    public void Step(Vector3 root, Vector3 restDirection, Vector3 acceleration, float stiffness, float damping, float deltaTime, float floorY = float.NegativeInfinity)
    {
        if ((Points[0] - root).sqrMagnitude > 9f) Reset(root, restDirection); // teleported
        Points[0] = Previous[0] = root;
        float dt2 = deltaTime * deltaTime;
        for (int i = 1; i < Points.Length; i++)
        {
            Vector3 velocity = (Points[i] - Previous[i]) * damping;
            Previous[i] = Points[i];
            Vector3 rest = root + restDirection * (Link * i);
            Points[i] += velocity + (acceleration + (rest - Points[i]) * stiffness) * dt2;
        }
        for (int pass = 0; pass < 2; pass++)
            for (int i = 1; i < Points.Length; i++)
            {
                Vector3 delta = Points[i] - Points[i - 1];
                float length = delta.magnitude;
                if (length > 1e-5f) Points[i] = Points[i - 1] + delta * (Link / length);
                if (Points[i].y < floorY) Points[i].y = floorY;
            }
    }

    /// <summary>Gives every point a push (a flinch).</summary>
    public void Kick(Vector3 velocityChange)
    {
        for (int i = 1; i < Points.Length; i++) Previous[i] -= velocityChange * (i / (float)(Points.Length - 1));
    }

    /// <summary>Smooth curve through the points (Catmull-Rom), written into output in the given space.</summary>
    public void Sample(Vector3[] output, Matrix4x4 worldToLocal)
    {
        int n = Points.Length;
        for (int r = 0; r < output.Length; r++)
        {
            float x = r / (float)(output.Length - 1) * (n - 1);
            int i = Mathf.Min((int)x, n - 2);
            float t = x - i;
            Vector3 p0 = Points[Mathf.Max(i - 1, 0)], p1 = Points[i], p2 = Points[i + 1], p3 = Points[Mathf.Min(i + 2, n - 1)];
            Vector3 p = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
            output[r] = worldToLocal.MultiplyPoint3x4(p);
        }
    }
}
