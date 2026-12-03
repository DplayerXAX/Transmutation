using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tools > Capstone > Level Kit > Build Structure Kit Prefabs.
/// Real-model platforming pieces with crisp edges that marching-cubes terrain cannot give (slabs, beams, pillars,
/// steps, ledges, ring platforms, a gate) in the Strata concrete look, plus two rock platforms in the decor stone.
/// Each prefab has a baked `Model` child (mesh assets in Assets/Models/LevelKit/, visible in Edit mode) and a
/// MeshCollider on the Ground layer, so the player can stand, jump and climb on it. Rerunning overwrites the meshes
/// and prefabs in place (GUIDs and scene references are kept). Place them with the Level Editor's Place tab.
/// For big landforms that should blend into the ground (islands, arches, mesas), use terrain stamps instead.
/// </summary>
public static class LevelKitBuilder
{
    public const string PrefabFolder = "Assets/Prefabs/LevelKit";
    public const string MeshFolder = "Assets/Models/LevelKit";
    private const string Concrete = "Assets/Materials/Strata/MAT_Strata_Monolith.mat";
    private const string ConcreteDark = "Assets/Materials/Strata/MAT_Strata_MonolithDark.mat";
    private const string Stone = "Assets/Materials/World/MAT_Decor_Stone.mat";
    private const int GroundLayer = 7;

    [MenuItem("Tools/Capstone/Level Kit/Build Structure Kit Prefabs")]
    public static void Build()
    {
        LevelLayerTools.EnsureFolder(PrefabFolder);
        LevelLayerTools.EnsureFolder(MeshFolder);
        var concrete = AssetDatabase.LoadAssetAtPath<Material>(Concrete);
        var dark = AssetDatabase.LoadAssetAtPath<Material>(ConcreteDark) ?? concrete;
        var stone = AssetDatabase.LoadAssetAtPath<Material>(Stone) ?? concrete;

        var pieces = new List<(string name, KitMesh mesh, Material material)>
        {
            ("Kit_Slab_4x4", Slab(4f, 4f), concrete),
            ("Kit_Slab_8x8", Slab(8f, 8f), concrete),
            ("Kit_Beam_2x12", Beam(2f, 12f), concrete),
            ("Kit_Pillar_8m", Pillar(1f, 8f), dark),
            ("Kit_Pillar_16m", Pillar(1.4f, 16f), dark),
            ("Kit_Steps_6", Steps(6, 3f, 0.5f, 0.8f), concrete),
            ("Kit_Ledge_3m", Ledge(3f, 1.4f), concrete),
            ("Kit_Ring_Platform", Ring(5f, 3.4f, 0.6f, 24), concrete),
            ("Kit_Gate", Gate(6f, 6f, 1f), dark),
            ("Kit_Rock_Platform", Rock(3.6f, 4.5f, 11), stone),
            ("Kit_Stepping_Stone", Rock(1.4f, 1.6f, 23), stone),
        };
        try
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Level Kit", pieces[i].name, (float)i / pieces.Count);
                Save(pieces[i].name, pieces[i].mesh, pieces[i].material);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        AssetDatabase.SaveAssets();
        Debug.Log(pieces.Count + " level kit prefabs saved in " + PrefabFolder + ". Place them with Tools > Capstone > Terrain > Level Editor (Place tab).");
    }

    private static void Save(string name, KitMesh shape, Material material)
    {
        Mesh mesh = shape.ToMesh(name);
        string meshPath = MeshFolder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing == null) AssetDatabase.CreateAsset(mesh, meshPath);
        else
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            mesh = existing;
            EditorUtility.SetDirty(existing);
        }

        var root = new GameObject(name) { layer = GroundLayer };
        GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        var model = new GameObject("Model") { layer = GroundLayer };
        model.transform.SetParent(root.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        var meshRenderer = model.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.On;
        root.AddComponent<MeshCollider>().sharedMesh = mesh;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
    }

    // ---------------- Pieces (pivot on the walking surface or the base) ----------------

    /// <summary>A floor slab: top face at y = 0, a thinner inset underneath.</summary>
    private static KitMesh Slab(float width, float depth)
    {
        var m = new KitMesh();
        m.Box(new Vector3(0f, -0.3f, 0f), new Vector3(width, 0.6f, depth));
        m.Box(new Vector3(0f, -0.8f, 0f), new Vector3(width - 0.8f, 0.4f, depth - 0.8f));
        return m;
    }

    /// <summary>A long walkable span along z with low curbs.</summary>
    private static KitMesh Beam(float width, float length)
    {
        var m = new KitMesh();
        m.Box(new Vector3(0f, -0.35f, 0f), new Vector3(width, 0.7f, length));
        m.Box(new Vector3(-width * 0.5f + 0.1f, 0.12f, 0f), new Vector3(0.2f, 0.24f, length));
        m.Box(new Vector3(width * 0.5f - 0.1f, 0.12f, 0f), new Vector3(0.2f, 0.24f, length));
        return m;
    }

    /// <summary>An octagonal column standing on y = 0 with a foot and a cap plate.</summary>
    private static KitMesh Pillar(float radius, float height)
    {
        var m = new KitMesh();
        m.Prism(new Vector3(0f, 0.25f, 0f), radius * 1.35f, 0.5f, 8);
        m.Prism(new Vector3(0f, height * 0.5f, 0f), radius, height - 0.6f, 8);
        m.Prism(new Vector3(0f, height - 0.2f, 0f), radius * 1.45f, 0.4f, 8);
        return m;
    }

    /// <summary>A flight of steps rising along +z from y = 0.</summary>
    private static KitMesh Steps(int count, float width, float rise, float run)
    {
        var m = new KitMesh();
        for (int i = 0; i < count; i++)
        {
            float top = (i + 1) * rise;
            m.Box(new Vector3(0f, top * 0.5f, (i + 0.5f) * run), new Vector3(width, top, run));
        }
        return m;
    }

    /// <summary>A shelf that sticks out of a wall along +z: top at y = 0, back face at z = 0.</summary>
    private static KitMesh Ledge(float width, float depth)
    {
        var m = new KitMesh();
        m.Box(new Vector3(0f, -0.2f, depth * 0.5f), new Vector3(width, 0.4f, depth));
        // Wedge support under the shelf.
        Vector3 a = new Vector3(-width * 0.4f, -0.4f, 0f), b = new Vector3(width * 0.4f, -0.4f, 0f);
        Vector3 c = new Vector3(width * 0.4f, -0.4f, depth * 0.8f), d = new Vector3(-width * 0.4f, -0.4f, depth * 0.8f);
        Vector3 e = new Vector3(-width * 0.4f, -1.6f, 0f), f = new Vector3(width * 0.4f, -1.6f, 0f);
        m.Quad(e, f, c, d);  // sloped underside
        m.Quad(a, b, f, e);  // back
        m.Triangle(a, e, d);
        m.Triangle(b, c, f);
        return m;
    }

    /// <summary>A flat ring to walk round, top at y = 0.</summary>
    private static KitMesh Ring(float outer, float inner, float thickness, int segments)
    {
        var m = new KitMesh();
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 o0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), o1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 down = Vector3.down * thickness;
            m.Quad(o0 * inner, o1 * inner, o1 * outer, o0 * outer);                         // top
            m.Quad(o0 * outer + down, o1 * outer + down, o1 * inner + down, o0 * inner + down); // bottom
            m.Quad(o0 * outer, o1 * outer, o1 * outer + down, o0 * outer + down);           // outside
            m.Quad(o1 * inner, o0 * inner, o0 * inner + down, o1 * inner + down);           // inside
        }
        return m;
    }

    /// <summary>A square gate: two posts and a lintel, standing on y = 0, opening along z.</summary>
    private static KitMesh Gate(float width, float height, float thickness)
    {
        var m = new KitMesh();
        float x = width * 0.5f - thickness * 0.5f;
        m.Box(new Vector3(-x, height * 0.5f, 0f), new Vector3(thickness, height, thickness));
        m.Box(new Vector3(x, height * 0.5f, 0f), new Vector3(thickness, height, thickness));
        m.Box(new Vector3(0f, height + thickness * 0.5f, 0f), new Vector3(width + thickness, thickness, thickness * 1.3f));
        return m;
    }

    /// <summary>A floating rock with a flat top at y = 0 and a rough point hanging below.</summary>
    private static KitMesh Rock(float radius, float depth, int seed)
    {
        var m = new KitMesh();
        var random = new System.Random(seed);
        const int sides = 12, rings = 4;
        var points = new Vector3[rings + 1, sides];
        for (int r = 0; r <= rings; r++)
        {
            float t = (float)r / rings;
            float ringRadius = radius * Mathf.Sqrt(1f - t * t * 0.96f) * (r == 0 ? 1f : 0.9f);
            float y = r == 0 ? 0f : -depth * Mathf.Pow(t, 1.3f);
            for (int s = 0; s < sides; s++)
            {
                float angle = (s + (r % 2) * 0.5f) * Mathf.PI * 2f / sides;
                float jitter = 1f + ((float)random.NextDouble() - 0.5f) * (r == 0 ? 0.12f : 0.35f);
                points[r, s] = new Vector3(Mathf.Cos(angle) * ringRadius * jitter, y + (r == 0 ? 0f : ((float)random.NextDouble() - 0.5f) * 0.3f), Mathf.Sin(angle) * ringRadius * jitter);
            }
        }
        Vector3 tip = new Vector3(((float)random.NextDouble() - 0.5f) * radius * 0.3f, -depth - radius * 0.2f, ((float)random.NextDouble() - 0.5f) * radius * 0.3f);
        for (int s = 0; s < sides; s++)
        {
            int n = (s + 1) % sides;
            m.Triangle(Vector3.zero, points[0, n], points[0, s]);  // flat top
            for (int r = 0; r < rings; r++) m.Quad(points[r, s], points[r, n], points[r + 1, n], points[r + 1, s]);
            m.Triangle(points[rings, s], points[rings, n], tip);
        }
        return m;
    }

    /// <summary>Flat-shaded mesh builder (each face has its own vertices, so edges stay crisp).</summary>
    private sealed class KitMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            for (int i = 0; i < 3; i++) normals.Add(normal);
            uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f)); uvs.Add(new Vector2(0.5f, 0.5f));
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
        }

        /// <summary>A quad a-b-c-d, wound so its front faces where (b - a) x (c - a) points.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal == Vector3.zero) normal = Vector3.Cross(c - a, d - a).normalized;
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int i = 0; i < 4; i++) normals.Add(normal);
            uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f)); uvs.Add(new Vector2(0f, 0.5f));
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        public void Box(Vector3 centre, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));     // top
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)); // bottom
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));     // +z
            Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1)); // -z
            Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));     // +x
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1)); // -x
        }

        public void Prism(Vector3 centre, float radius, float height, int sides)
        {
            float half = height * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i + 0.5f) * Mathf.PI * 2f / sides, a1 = (i + 1.5f) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius, p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Vector3 top = centre + Vector3.up * half, bottom = centre - Vector3.up * half;
                Quad(bottom + p1, bottom + p0, top + p0, top + p1);
                Triangle(top, top + p1, top + p0);
                Triangle(bottom, bottom + p0, bottom + p1);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
