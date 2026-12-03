using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene_World's sky island underside, cracked open all round: the rock shell ("Giant ore gem") is hollow with
/// irregular gashes on every side and one core crystal in the middle; black and pale quartz grows only along the gashes.
/// Request file, no menu: Temp/SkyCore.request with Scene_World open, result in Temp/SkyCore.status.
///   state, build, check, capture, save, restore. Build replaces only "Sky core"; restore puts the whole old look back.
/// </summary>
[InitializeOnLoad]
public static class SkyCoreCrack
{
    private const string Request = "Temp/SkyCore.request", Status = "Temp/SkyCore.status";
    private const string RootName = "Sky core", QuartzName = "Quartz clusters", Folder = "Assets/Generated/WorldMap/SkyCore";
    private const string OldGem = "Assets/Generated/WorldMap/IslandOreGem.asset";
    private const string RockPath = "Assets/Materials/World/MAT_World_Inner.mat", QuartzPath = "Assets/Resources/SkyIslandQuartz.mat";

    // Metres from the gem's top centre. The shell is hollow: its inside is the outside shrunk towards Pivot by Inner.
    private static readonly Vector3 Out = new Vector3(-0.77f, 0f, -0.638f).normalized, Side = Vector3.Cross(Vector3.up, Out).normalized;
    private static readonly Vector3 Pivot = new Vector3(0f, -20f, 0f), CoreAt = new Vector3(0f, -27f, 0f);
    private const float Inner = 0.8f, Ref = 40f, Round = Ref * Mathf.PI * 2f, Ceiling = -14f;

    private static Vector2 V(float x, float y) => new Vector2(x, y);
    private static Vector2[] Moved(float x, float y, float sx, float sy, Vector2[] from) =>
        from.Select(q => V(x + q.x * sx, -28f + y + (q.y + 28f) * sy)).ToArray();

    // Gash outlines on the unrolled shell: (way round at radius Ref, height); x = 0 looks along Out.
    private static readonly Vector2[] Big =
    {
        V(5,-13.5f), V(8,-18), V(5,-20), V(14,-25), V(11,-28), V(17,-33), V(10,-38), V(13,-43), V(6,-47), V(4,-55),
        V(-3,-47), V(-10,-43), V(-7,-38), V(-16,-33), V(-12,-29), V(-18,-25), V(-9,-21.5f), V(-5,-23), V(0,-17),
    };
    private static readonly Vector2[] Tall =
    {
        V(-4,-12.5f), V(1,-17), V(-1,-20), V(9,-24), V(6,-29), V(12,-34), V(7,-40), V(9,-45), V(2,-54),
        V(-6,-46), V(-4,-41), V(-12,-36), V(-9,-31), V(-13,-27), V(-6,-23), V(-8,-19),
    };
    private static readonly Vector2[] Branch =
    {
        V(0,-28), V(7,-23.8f), V(11,-24.8f), V(18,-19.8f), V(23,-19.2f), V(29,-15.5f), V(23,-18.2f), V(17.5f,-18), V(11,-22.6f), V(6,-21.4f), V(0,-24),
    };
    private static readonly Vector2[][] Gash =
    {
        Moved(0f, 0f, 1.45f, 1f, Big), Moved(12f, 0f, 0.8f, 0.9f, Branch),
        Moved(47f, -1.5f, -1.65f, 0.95f, Tall), Moved(44f, -6f, -0.5f, -0.5f, Branch),
        Moved(99f, 1.5f, -1.5f, 0.95f, Big), Moved(110f, 2f, 0.6f, 0.8f, Branch),
        Moved(146f, -2f, 1.85f, 0.9f, Tall), Moved(140f, 1f, -0.6f, 0.9f, Branch),
        Moved(202f, 0f, 1.5f, 0.95f, Big), Moved(212f, -5f, 0.6f, -0.5f, Branch),
    };

    static SkyCoreCrack() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        var log = new List<string>();
        try
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.path.EndsWith("Scene_World.unity")) { File.WriteAllText(Status, "open Scene_World first"); return; }
            foreach (string c in command.Split(' '))
            {
                if (c == "state") log.Add("dirty " + scene.isDirty);
                else if (c == "build") Build(scene, log);
                else if (c == "check") Check(log);
                else if (c == "capture") Capture(log);
                else if (c == "save") { AssetDatabase.SaveAssets(); log.Add("saved " + EditorSceneManager.SaveScene(scene)); }
                else if (c == "restore") Restore(scene, log);
                else log.Add("unknown " + c);
            }
            File.WriteAllText(Status, "OK " + command + "\n" + string.Join("\n", log));
        }
        catch (System.Exception e) { File.WriteAllText(Status, "error " + command + "\n" + string.Join("\n", log) + "\n" + e); }
    }

    private static MeshRenderer FindGem() => Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .FirstOrDefault(r => r.name == SkyIslandUnderside.GemName && r.transform.parent != null
            && r.transform.parent.name.StartsWith(SkyIslandUnderside.GroupName));

    private static void SetGem(MeshRenderer gem, Mesh mesh, Material[] mats)
    {
        gem.GetComponent<MeshFilter>().sharedMesh = mesh;
        gem.GetComponent<MeshCollider>().sharedMesh = mesh;
        gem.sharedMaterials = mats;
    }

    private static void Restore(Scene scene, List<string> log)
    {
        MeshRenderer gem = FindGem();
        var rock = AssetDatabase.LoadAssetAtPath<Material>(RockPath);
        SetGem(gem, AssetDatabase.LoadAssetAtPath<Mesh>(OldGem), new[] { rock, rock });
        Transform group = gem.transform.parent, root = group.Find(RootName), quartz = group.Find(QuartzName);
        if (root != null) Object.DestroyImmediate(root.gameObject);
        if (quartz != null) quartz.gameObject.SetActive(true);
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add("old underside restored");
    }

    // ---------------- The gash ----------------

    private static Vector2 Flat(Vector3 p) =>
        new Vector2(Mathf.Repeat(Mathf.Atan2(Vector3.Dot(p, Side), Vector3.Dot(p, Out)) * Ref, Round), p.y);

    /// <summary>Metres to the gash outline seen from outside, negative inside it.</summary>
    private static float Sd(Vector3 p)
    {
        Vector2 q = Flat(p);
        float d = 50f;
        foreach (Vector2[] poly in Gash)
        {
            // Whichever way round is nearer to this outline.
            float x = poly[0].x + Mathf.Repeat(q.x - poly[0].x + Round * 0.5f, Round) - Round * 0.5f;
            d = Mathf.Min(d, PolygonSd(poly, new Vector2(x, q.y)));
        }
        return d;
    }

    private static float PolygonSd(Vector2[] poly, Vector2 p)
    {
        float d = float.MaxValue; bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], b = poly[i], ab = b - a;
            d = Mathf.Min(d, (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude);
            if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside ? -d : d;
    }

    private static float Rough(Vector3 p, float seed) =>
        Mathf.PerlinNoise(p.x * 0.31f + p.y * 0.17f + seed, p.z * 0.31f - p.y * 0.29f + seed) - 0.5f;

    private static Vector3 Sunk(Vector3 p, float amount)
    {
        Vector3 q = Vector3.Lerp(p, Pivot + (p - Pivot) * Inner, amount);
        return q + new Vector3(Rough(p, 11f), Rough(p, 47f), Rough(p, 83f)) * 2.4f * amount;
    }

    private struct T { public Vector3 a, b, c; }
    private struct RimPoint { public Vector3 at, normal, away; }

    /// <summary>Splits triangles near the gash (the rule depends on the edge alone, so neighbours stay joined).</summary>
    private static void Split(T t, List<T> result, int depth)
    {
        bool Long(Vector3 p, Vector3 q)
        {
            float l = (p - q).magnitude;
            if (l < 1.6f) return false;
            float sd = Sd((p + q) * 0.5f);
            return sd < 12f + l * 0.5f && l > 1.6f + 0.6f * Mathf.Max(0f, sd - l * 0.5f);
        }
        var edges = new[] { (t.a, t.b, t.c), (t.b, t.c, t.a), (t.c, t.a, t.b) };
        int best = -1; float longest = 0f;
        for (int i = 0; i < 3; i++)
        {
            float l = (edges[i].Item1 - edges[i].Item2).magnitude;
            if (l > longest && Long(edges[i].Item1, edges[i].Item2)) { longest = l; best = i; }
        }
        if (best < 0 || depth > 22) { result.Add(t); return; }
        var (p0, p1, p2) = edges[best];
        Vector3 m = (p0 + p1) * 0.5f;
        Split(new T { a = p0, b = m, c = p2 }, result, depth + 1);
        Split(new T { a = m, b = p1, c = p2 }, result, depth + 1);
    }

    /// <summary>Small side crystals of the shell that reach into the gash: cut open they would be loose scraps.</summary>
    private static HashSet<Vector3Int> Scraps(Mesh gem, out HashSet<Vector3Int> main)
    {
        Vector3[] v = gem.vertices; int[] t = gem.triangles;
        var parent = new Dictionary<Vector3Int, Vector3Int>();
        Vector3Int Find(Vector3Int k)
        {
            if (!parent.ContainsKey(k)) parent[k] = k;
            while (parent[k] != k) k = parent[k] = parent[parent[k]];
            return k;
        }
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3Int a = Find(Key(v[t[i]]));
            parent[Find(Key(v[t[i + 1]]))] = a;
            parent[Find(Key(v[t[i + 2]]))] = Find(a);
        }
        var bodies = parent.Keys.ToList().GroupBy(Find).ToList();
        int largest = bodies.Max(b => b.Count());
        main = new HashSet<Vector3Int>(bodies.First(b => b.Count() == largest));
        return new HashSet<Vector3Int>(bodies.Where(b => b.Count() < largest && b.Any(k => Sd((Vector3)k * 0.01f) < 0.5f)).SelectMany(b => b));
    }

    private static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 100f);

    private static Mesh CutGem(Mesh gem, List<RimPoint> rim)
    {
        Vector3[] v = gem.vertices;
        HashSet<Vector3Int> scraps = Scraps(gem, out HashSet<Vector3Int> main);
        var verts = new List<Vector3>(); var uvs = new List<Vector2>();
        var rock = new List<int>(); var broken = new List<int>();
        void Tri(List<int> list, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            list.Add(s); list.Add(s + 1); list.Add(s + 2);
        }
        float Depth(Vector3 p, float amount) => (p - Pivot).magnitude * (1f - Inner) * amount;
        bool hollow = false;
        Vector2 Away(Vector3 p) => new Vector2(Mathf.Clamp(Sd(p), 0f, 20f), hollow ? 0f : 1f);
        void Keep(Vector3 a, Vector3 b, Vector3 c)
        {
            Tri(rock, a, b, c, Away(a), Away(b), Away(c));
            if (!hollow || (a.y + b.y + c.y) / 3f > -11f) return;
            Tri(broken, Sunk(a, 1f), Sunk(c, 1f), Sunk(b, 1f), new Vector2(Depth(a, 1f), 0f), new Vector2(Depth(c, 1f), 0f), new Vector2(Depth(b, 1f), 0f));
        }
        void Wall(Vector3 p, Vector3 q)
        {
            const int steps = 5;
            for (int k = 0; k < steps; k++)
            {
                float s0 = k / (float)steps, s1 = (k + 1f) / steps;
                Vector3 a = Sunk(p, s0), b = Sunk(q, s0), c = Sunk(q, s1), d = Sunk(p, s1);
                Vector2 ua = new Vector2(Depth(p, s0), 0f), ub = new Vector2(Depth(q, s0), 0f),
                    uc = new Vector2(Depth(q, s1), 0f), ud = new Vector2(Depth(p, s1), 0f);
                Tri(broken, a, b, c, ua, ub, uc);
                Tri(broken, a, c, d, ua, uc, ud);
            }
        }
        for (int m = 0; m < gem.subMeshCount; m++)
        {
            int[] t = gem.GetTriangles(m);
            for (int i = 0; i < t.Length; i += 3)
            {
            if (scraps.Contains(Key(v[t[i]]))) continue;
            hollow = main.Contains(Key(v[t[i]]));
            var pieces = new List<T>();
            Split(new T { a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]] }, pieces, 0);
            foreach (T piece in pieces)
            {
                Vector3[] p = { piece.a, piece.b, piece.c };
                float[] d = { Sd(p[0]), Sd(p[1]), Sd(p[2]) };
                int inside = d.Count(x => x < 0f);
                if (inside == 0) { Keep(p[0], p[1], p[2]); continue; }
                if (inside == 3) continue;
                // Start at the corner that is alone on its side.
                int lone = inside == 1 ? System.Array.FindIndex(d, x => x < 0f) : System.Array.FindIndex(d, x => x >= 0f);
                Vector3 A = p[lone], B = p[(lone + 1) % 3], C = p[(lone + 2) % 3];
                float da = d[lone], db = d[(lone + 1) % 3], dc = d[(lone + 2) % 3];
                // Same end first for both triangles of an edge, so the cut matches exactly.
                Vector3 ab = Vector3.Lerp(A, B, da / (da - db)), ac = Vector3.Lerp(A, C, da / (da - dc));
                if (inside == 1) { Keep(ab, B, C); Keep(ab, C, ac); Wall(ab, ac); }
                else { Keep(A, ab, ac); Wall(ac, ab); }
                Vector3 at = (ab + ac) * 0.5f, n = Vector3.Cross(B - A, C - A).normalized;
                float e = 0.3f;
                Vector3 along = Vector3.Cross(Vector3.up, new Vector3(at.x, 0f, at.z)).normalized;
                Vector3 away = (along * (Sd(at + along * e) - Sd(at - along * e)) + Vector3.up * (Sd(at + Vector3.up * e) - Sd(at - Vector3.up * e))).normalized;
                rim.Add(new RimPoint { at = at, normal = n, away = away });
            }
            }
        }
        // Ceiling of the hollow, just under the island's slab.
        const int fan = 40;
        for (int i = 0; i < fan; i++)
        {
            Vector3 Edge(int k) { float g = k * Mathf.PI * 2f / fan; return new Vector3(Mathf.Cos(g) * 50f, Ceiling, Mathf.Sin(g) * 50f); }
            Vector3 hub = new Vector3(0f, Ceiling, 0f), e0 = Edge(i), e1 = Edge(i + 1);
            Tri(broken, hub, e0, e1, new Vector2(12f, 0f), new Vector2(30f, 0f), new Vector2(30f, 0f));
        }
        var mesh = new Mesh { name = "Sky core shell", indexFormat = IndexFormat.UInt32, subMeshCount = 2 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs);
        mesh.SetTriangles(rock, 0); mesh.SetTriangles(broken, 1);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return mesh;
    }

    // ---------------- Core and quartz ----------------

    /// <summary>Crooked faceted bodies grown into one another: one tall core and a few smaller ones.</summary>
    private static Mesh CoreMesh()
    {
        var random = new System.Random(812);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        var verts = new List<Vector3>(); var bary = new List<Vector3>(); var tris = new List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            bary.Add(Vector3.right); bary.Add(Vector3.up); bary.Add(Vector3.forward);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        }
        void Body(Vector3 at, Quaternion turn, float height, float radius, int sides)
        {
            (float y, float r)[] rings = { (-0.62f, 0.5f), (-0.16f, 0.95f), (0.2f, 1f), (0.6f, 0.52f) };
            var p = new Vector3[rings.Length, sides];
            var lean = new Vector3(R(-0.15f, 0.15f), 0f, R(-0.15f, 0.15f)) * radius;
            for (int k = 0; k < rings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = (i + R(-0.28f, 0.28f) + k * 0.12f) * Mathf.PI * 2f / sides, r = radius * rings[k].r * R(0.82f, 1.14f);
                    p[k, i] = at + turn * (new Vector3(Mathf.Cos(angle) * r, (rings[k].y + R(-0.08f, 0.08f)) * height, Mathf.Sin(angle) * r) + lean * k);
                }
            Vector3 low = at + turn * (new Vector3(R(-0.3f, 0.3f) * radius, -height, R(-0.3f, 0.3f) * radius) - lean);
            Vector3 high = at + turn * (new Vector3(R(-0.3f, 0.3f) * radius, height, R(-0.3f, 0.3f) * radius) + lean * 4f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Tri(low, p[0, i], p[0, j]);
                Tri(high, p[rings.Length - 1, j], p[rings.Length - 1, i]);
                for (int k = 0; k + 1 < rings.Length; k++) { Tri(p[k, i], p[k + 1, i], p[k + 1, j]); Tri(p[k, i], p[k + 1, j], p[k, j]); }
            }
        }
        Body(Vector3.zero, Quaternion.identity, 23f, 13.5f, 9);
        foreach (var (angle, y, tilt, h, r) in new[] { (10f, -7f, 38f, 12f, 4.4f), (75f, 5f, 130f, 10f, 4f), (140f, -10f, 30f, 11f, 3.8f),
            (200f, 1f, 62f, 12f, 4.2f), (265f, -8f, 34f, 9f, 3.4f), (320f, 6f, 124f, 11f, 3.8f) })
        {
            Quaternion turn = Quaternion.Euler(0f, angle, 0f);
            Body(turn * new Vector3(0f, y, 9f), turn * Quaternion.Euler(180f - tilt, 0f, 0f), h, r, 6);
        }
        var mesh = new Mesh { name = "Sky core crystal" };
        mesh.SetVertices(verts); mesh.SetUVs(0, bary); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Clear quartz along the gash only, uneven, leaning over the opening towards the core.</summary>
    private static Mesh RimQuartz(List<RimPoint> rim, out int count)
    {
        var random = new System.Random(4077);
        var verts = new List<Vector3>(); var tris = new List<int>();
        var placed = new List<Vector3>();
        foreach (RimPoint p in rim.OrderBy(_ => random.Next()))
        {
            Vector2 flat = Flat(p.at);
            float far = Mathf.Clamp01(Mathf.Abs(flat.y + 30f) / 20f);
            // Dense patches and bare stretches instead of an even fringe; branches stay almost bare.
            float density = Mathf.PerlinNoise(flat.x * 0.13f + 5f, flat.y * 0.13f + 9f);
            if (density < Mathf.Lerp(0.45f, 0.66f, far)) continue;
            if (placed.Any(q => (q - p.at).sqrMagnitude < 3.2f * 3.2f) || p.normal.y > 0.5f) continue;
            Vector3 up = (p.normal * 0.75f + (CoreAt - p.at).normalized * 0.15f + Vector3.down * 0.25f - p.away * 0.5f).normalized;
            float r = (float)random.NextDouble();
            float size = Mathf.Lerp(0.18f, 0.6f, r * r * r) * Mathf.Lerp(1.15f, 0.5f, far);
            SkyIslandUnderside.Cluster(verts, tris, p.at + p.away * 0.5f, up, size, random);
            placed.Add(p.at);
        }
        count = placed.Count;
        var mesh = new Mesh { name = "Sky core quartz", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    // ---------------- Build ----------------

    private static Mesh Save(Mesh mesh, string file)
    {
        Directory.CreateDirectory(Folder);
        string path = Folder + "/" + file + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static Material Mat(string shader, string path)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(mat, path); return mat; }
        // The look lives in the shader defaults: a build puts the material back to them.
        var fresh = new Material(Shader.Find(shader));
        mat.CopyPropertiesFromMaterial(fresh);
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Dark violet-grey quartz; facets that look at the core take its ember light.</summary>
    private static Material InkQuartz()
    {
        Material mat = Mat("Capstone/World/SkyCoreRock", "Assets/Materials/World/MAT_SkyCore_InkQuartz.mat");
        mat.SetFloat("_Lines", 0f);
        mat.SetFloat("_Flat", 1f);
        mat.SetColor("_Color", new Color(0.2f, 0.17f, 0.24f));
        mat.SetColor("_ShadowColor", new Color(0.018f, 0.014f, 0.026f));
        mat.SetFloat("_Warm", 0.9f);
        mat.SetFloat("_WarmReach", 60f);
        return mat;
    }

    private static GameObject Piece(string name, Transform parent, Vector3 local, Mesh mesh, Material mat)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static void Build(Scene scene, List<string> log)
    {
        MeshRenderer gem = FindGem();
        Transform group = gem.transform.parent, old = group.Find(RootName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Material wall = Mat("Capstone/World/SkyCoreWall", "Assets/Materials/World/MAT_SkyCore_Wall.mat");
        Material crystal = Mat("Capstone/World/SkyCoreCrystal", "Assets/Materials/World/MAT_SkyCore_Crystal.mat");
        wall.SetVector("_Core", gem.transform.position + CoreAt);
        EditorUtility.SetDirty(wall);

        var rim = new List<RimPoint>();
        Mesh shell = Save(CutGem(AssetDatabase.LoadAssetAtPath<Mesh>(OldGem), rim), "Shell");
        Material outside = Mat("Capstone/World/SkyCoreRock", "Assets/Materials/World/MAT_SkyCore_Rock.mat"), ink = InkQuartz();
        outside.SetVector("_Core", gem.transform.position + CoreAt);
        ink.SetVector("_Core", gem.transform.position + CoreAt);
        SetGem(gem, shell, new[] { outside, wall });
        Transform quartzOld = group.Find(QuartzName);
        if (quartzOld != null) quartzOld.gameObject.SetActive(false);

        var root = new GameObject(RootName).transform;
        root.SetParent(group, false);
        root.SetPositionAndRotation(gem.transform.position, Quaternion.identity);
        var core = Piece("Core crystal", root, CoreAt, Save(CoreMesh(), "Core"), crystal);
        core.transform.localRotation = Quaternion.AngleAxis(-7f, Out) * Quaternion.Euler(4f, 20f, 0f);
        core.AddComponent<MeshCollider>().sharedMesh = core.GetComponent<MeshFilter>().sharedMesh;
        core.layer = gem.gameObject.layer; core.tag = gem.gameObject.tag;
        Mesh quartz = Save(RimQuartz(rim, out int clusters), "Quartz");
        Piece("Rim quartz", root, Vector3.zero, quartz, ink);

        var lamp = new GameObject("Core light", typeof(Light));
        lamp.transform.SetParent(root, false);
        lamp.transform.localPosition = CoreAt + Vector3.down * 4f;
        var light = lamp.GetComponent<Light>();
        light.type = LightType.Point; light.shadows = LightShadows.None;
        light.color = new Color(1f, 0.36f, 0.1f); light.range = 75f; light.intensity = 60f;
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add($"shell {shell.vertexCount} vertices, rim pieces {rim.Count}, quartz clusters {clusters} ({quartz.vertexCount} vertices)");
    }

    /// <summary>How much of the core shows from all round (72 directions, level and from below) past the shell.</summary>
    private static void Check(List<string> log)
    {
        MeshRenderer gem = FindGem();
        var core = gem.transform.parent.Find(RootName + "/Core crystal").GetComponent<Collider>();
        Vector3 at = core.transform.position;
        Physics.SyncTransforms();
        foreach (float drop in new[] { 0f, 15f, 40f })
        {
            var seen = new List<float>();
            for (int k = 0; k < 72; k++)
            {
                Vector3 eye = at + Quaternion.Euler(0f, k * 5f, 0f) * Out * 95f + Vector3.down * drop, across = Vector3.Cross(Vector3.up, at - eye).normalized;
                int hits = 0, all = 0;
                for (int x = -2; x <= 2; x++)
                    for (int y = -3; y <= 3; y++)
                    {
                        var ray = new Ray(eye, at + across * (x * 4f) + Vector3.up * (y * 4f) - eye);
                        if (!core.Raycast(ray, out RaycastHit hit, 200f)) continue;
                        all++;
                        if (!gem.GetComponent<Collider>().Raycast(ray, out _, hit.distance - 0.1f)) hits++;
                    }
                seen.Add(all == 0 ? 0f : hits / (float)all);
            }
            log.Add($"eye {drop} m lower: seen on average {seen.Average():P0}, least {seen.Min():P0}, directions under 15%: {seen.Count(x => x < 0.15f)}/72");
        }
    }

    private static void Capture(List<string> log)
    {
        const string folder = "ArtCaptures/SkyCore";
        Directory.CreateDirectory(folder);
        Vector3 o = FindGem().transform.position, core = o + CoreAt;
        var shots = new (string name, Vector3 from, Vector3 look)[]
        {
            ("02_close", core + Out * 55f + Vector3.down * 14f + Side * 8f, core),
            ("03_below", core + Out * 22f + Vector3.down * 52f, core),
            ("04_from_climb", new Vector3(-72.8f, 62f, -8.2f), core),
            ("05_south", new Vector3(-30f, 70f, -150f), core),
            ("06_flowers", new Vector3(28f, 12f, 5f), core),
        };
        shots = shots.Concat(Enumerable.Range(0, 8).Select(k =>
            ("round_" + k, core + Quaternion.Euler(0f, k * 45f, 0f) * Out * 105f + Vector3.down * 12f, core))).ToArray();
        var go = new GameObject("Sky core camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        if (Camera.main != null) camera.CopyFrom(Camera.main);
        camera.nearClipPlane = 0.1f; camera.farClipPlane = 1200f; camera.fieldOfView = 60f;
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            foreach (var s in shots)
            {
                camera.transform.position = s.from; camera.transform.LookAt(s.look);
                camera.targetTexture = rt; camera.Render();
                RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
                File.WriteAllBytes(folder + "/" + s.name + ".png", image.EncodeToPNG());
            }
            log.Add("captured " + shots.Length);
        }
        finally
        {
            RenderTexture.active = null; camera.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(image);
        }
    }
}
