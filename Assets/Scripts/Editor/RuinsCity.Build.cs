using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the ruins city into the open scene: towers (saved meshes + colliders), balconies, street walls, the hearth
// shaft and the creatures the gates need.
public static partial class RuinsCity
{
    private static System.Random rng;
    private static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
    private static Material stoneMat, glazeMat;
    private const int Sides = 30;

    private static void Build(Scene scene, List<string> log)
    {
        rng = new System.Random(51205);
        Directory.CreateDirectory(Backup);
        string copyPath = Backup + "/Scene_World_before_build.unity";
        if (!File.Exists(copyPath))
        {
            // The scene as it is in memory (unsaved edits included), before the first build.
            const string copy = "Assets/Scene_World_RuinsCityBackup.unity";
            if (!EditorSceneManager.SaveScene(scene, copy, true)) { log.Add("backup failed, nothing built"); return; }
            File.Copy(copy, copyPath, true);
            AssetDatabase.DeleteAsset(copy);
            log.Add("backed up the scene to " + copyPath);
        }
        Transform old = Group(scene);
        Transform parent = old != null ? old.parent : AsuraParent(scene);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Generated/WorldMap", "RuinsCity");
        foreach (string f in Directory.GetFiles(MeshFolder, "*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        Materials();

        Layout();
        var group = new GameObject(GroupName).transform;
        SceneManager.MoveGameObjectToScene(group.gameObject, scene);
        if (parent != null) group.SetParent(parent, true);
        Transform towerRoot = Child(group, "Towers"), slabRoot = Child(group, "Balconies and ledges"), wallRoot = Child(group, "Street walls"), life = Child(group, "Creatures and tools");

        foreach (Tower t in towers) Place(t);
        // The hearth tower's collar sits a little above the gate balcony, so a bubble from the balcony can reach it.
        Tower hearthTower = T("Hearth tower");
        hearthTower.collars = new[] { T("Gate tower").foot + S("Gate balcony").y + 0.8f - hearthTower.foot };
        foreach (Tower t in towers) t.go = TowerObject(towerRoot, t);
        foreach (Slab s in slabs) s.go = SlabObject(slabRoot, s);
        foreach (Wall w in walls) WallObject(wallRoot, w);
        Hearth(T("Hearth tower"), group, log);
        Creatures(group, life, log);
        Physics.SyncTransforms();
        DecorOut(scene, group, log);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add("built " + towers.Count + " towers, " + slabs.Count + " balconies, " + walls.Count + " walls under " + (parent != null ? parent.name : "scene root"));
    }

    // Region decor pieces (WorldDecor "Ruins") standing inside the new towers, walls or ledges are switched off
    // (renamed with DecorOff; `remove` brings them back).
    private static void DecorOut(Scene scene, Transform group, List<string> log)
    {
        int off = 0;
        foreach (Transform t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList())
        {
            if (t.parent == null || t.parent.name != "Ruins" || t.parent.parent == null || !t.parent.parent.name.StartsWith("09 Region decor")) continue;
            if (!t.gameObject.activeSelf || t.name.EndsWith(DecorOff)) continue;
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            if (!InDistrict(b.center, 10f) || Hits(group, b, 0.5f) == null) continue;
            t.gameObject.SetActive(false);
            t.name += DecorOff;
            off++;
        }
        log.Add("region decor pieces switched off inside the district: " + off);
    }

    private static Transform AsuraParent(Scene scene)
    {
        Transform asura = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name.StartsWith("14 Asura"));
        return asura != null ? asura.parent : null;
    }

    private static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    // After a script reload the layout is gone: rebuild it and find the built towers by name.
    private static void Relink(Transform group)
    {
        Layout();
        foreach (Tower t in towers)
        {
            Place(t);
            Transform found = group.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Ruin tower — " + t.name);
            t.go = found != null ? found.gameObject : null;
        }
        foreach (Slab s in slabs) s.top = SlabTop(s);
    }

    private static void Materials()
    {
        string stonePath = MeshFolder + "/MAT_RuinStone.mat", glazePath = MeshFolder + "/MAT_RuinGlaze.mat";
        stoneMat = AssetDatabase.LoadAssetAtPath<Material>(stonePath);
        if (stoneMat == null)
        {
            stoneMat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Landmarks/MAT_Landmark_SpireStone.mat"));
            // Plain worn masonry: no carved script, no glitch, no glow pulse; faint block joints.
            Set(stoneMat, "_ScriptChance", 0f); Set(stoneMat, "_ScriptChanceInside", 0f); Set(stoneMat, "_GlitchAmount", 0f);
            Set(stoneMat, "_GlowStrength", 0f); Set(stoneMat, "_ScriptGlowBase", 0f); Set(stoneMat, "_JointStrength", 0.45f);
            AssetDatabase.CreateAsset(stoneMat, stonePath);
        }
        // Worn, not built of tidy bricks: faint joints in tall courses, hatching for the shade.
        Set(stoneMat, "_JointStrength", 0.12f); Set(stoneMat, "_CourseHeight", 2.4f);
        EditorUtility.SetDirty(stoneMat);
        glazeMat = AssetDatabase.LoadAssetAtPath<Material>(glazePath);
        if (glazeMat == null)
        {
            // Smooth dark stone with long vertical streaks: reads as "nothing to hold" against the pale rough stone.
            glazeMat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Landmarks/MAT_Landmark_SpireGlazeInk.mat"));
            Set(glazeMat, "_GlowStrength", 0f); Set(glazeMat, "_GlitchAmount", 0f); Set(glazeMat, "_ScriptGlowBase", 0f);
            if (glazeMat.HasProperty("_Color")) glazeMat.SetColor("_Color", new Color(0.12f, 0.12f, 0.13f));
            if (glazeMat.HasProperty("_ShadowColor")) glazeMat.SetColor("_ShadowColor", new Color(0.03f, 0.03f, 0.035f));
            AssetDatabase.CreateAsset(glazeMat, glazePath);
        }
    }

    private static void Set(Material m, string name, float value) { if (m.HasProperty(name)) m.SetFloat(name, value); }

    // ---------------- Tower shape ----------------

    private static void Place(Tower t)
    {
        // The foot sits at the lowest ground round the tower, so no side floats; uphill sides are buried.
        float low = float.MaxValue;
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f;
            low = Mathf.Min(low, WorldMapTerrain.Height(t.at.x + Mathf.Cos(a) * t.r * 1.3f, t.at.y + Mathf.Sin(a) * t.r * 1.3f));
        }
        t.foot = Mathf.Min(low, WorldMapTerrain.Height(t.at.x, t.at.y)) - 0.3f;
        // Drums of uneven height (0.6 to 1.45 of the tower's drum), so no two towers stack alike.
        t.drum = 7.5f + t.seed % 3;
        var seams = new List<float> { 0f };
        for (int k = 0; seams[seams.Count - 1] < t.height - 0.01f; k++)
        {
            float next = seams[seams.Count - 1] + t.drum * Mathf.Lerp(0.6f, 1.45f, Hash(t, k, 11));
            if (t.height - next < t.drum * 0.45f) next = t.height;
            seams.Add(Mathf.Min(next, t.height));
        }
        t.seams = seams.ToArray();
    }

    /// <summary>A repeatable random 0..1 per tower, drum and purpose.</summary>
    private static float Hash(Tower t, int k, int salt)
    {
        unchecked
        {
            uint h = (uint)(t.seed * 73856093) ^ (uint)(k * 19349663) ^ (uint)(salt * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; h *= 0x27d4eb2d; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    private static int Drums(Tower t) => t.seams.Length - 1;
    private static float DrumStart(Tower t, int k) => t.seams[k];
    private static float DrumLength(Tower t, int k) => t.seams[k + 1] - t.seams[k];

    private static int DrumOf(Tower t, float y)
    {
        float yy = Mathf.Min(y, t.height - 0.01f);
        int k = 0;
        while (k + 1 < Drums(t) && t.seams[k + 1] <= yy) k++;
        return k;
    }

    private static bool GlazeDrum(Tower t, int k) => t.glazeTop > 0f && t.seams[k + 1] <= t.glazeTop + 0.01f;

    // Stacked drums are pushed off one another, except hollow towers (their shaft stays straight) and glaze.
    private static Vector3 Shift(Tower t, int k)
    {
        if (k == 0 || t.hollow || GlazeDrum(t, k)) return Vector3.zero;
        return new Vector3(Hash(t, k, 21) - 0.5f, 0f, Hash(t, k, 22) - 0.5f) * 1.3f;
    }

    /// <summary>World point on the tower's axis at height y above its foot (drum k, or the drum at y).
    /// The axis leans, and bows sideways a little on the way up.</summary>
    private static Vector3 Spine(Tower t, float y, int k = -1)
    {
        if (k < 0) k = DrumOf(t, y);
        float s = Mathf.Clamp01(y / t.height), f = Mathf.Pow(s, 1.6f);
        Vector2 side = t.lean.sqrMagnitude > 0.01f ? new Vector2(-t.lean.y, t.lean.x).normalized : Vector2.right;
        float bow = (Hash(t, 0, 9) - 0.5f) * 6f * Mathf.Sin(s * Mathf.PI);
        return new Vector3(t.at.x + t.lean.x * f + side.x * bow, t.foot + y, t.at.y + t.lean.y * f + side.y * bow) + Shift(t, k);
    }

    /// <summary>Plain radius at height y: a flared foot tapering to 72% at the crown.</summary>
    private static float RadiusAt(Tower t, float y) =>
        t.r * (1f + 0.32f * Mathf.Exp(-Mathf.Max(0f, y) / 3f)) * Mathf.Lerp(1f, 0.72f, Mathf.Clamp01(y / t.height));

    private static Vector3 Crown(Tower t) => Spine(t, t.height) + Vector3.up * 0.15f;

    // Drum profile (share of the plain radius) by height within the drum: each drum has its own inset just above
    // the seam, belly (or neck) and flared rim, like stacked vertebrae; every seam is a ledge to stand on or hold.
    private static readonly float[] RoughU = { 0f, 0.1f, 0.22f, 0.36f, 0.5f, 0.64f, 0.78f, 0.85f, 0.9f, 0.955f, 1f };
    private static readonly float[] GlazeU = { 0f, 0.34f, 0.67f, 1f };

    private static float Profile(Tower t, int k, float u)
    {
        if (GlazeDrum(t, k)) return 1f + 0.012f * Mathf.Sin(u * Mathf.PI);
        float inset = Mathf.Lerp(0.8f, 0.92f, Hash(t, k, 1)), belly = Mathf.Lerp(-0.12f, 0.2f, Hash(t, k, 2)), flare = Mathf.Lerp(1.05f, 1.17f, Hash(t, k, 3));
        if (u < 0.85f) return Mathf.Lerp(inset, 1f, Mathf.SmoothStep(0f, 1f, u / 0.25f)) + belly * Mathf.Sin(Mathf.PI * u / 0.85f);
        if (u < 0.955f) return Mathf.Lerp(1f, flare, Mathf.SmoothStep(0f, 1f, (u - 0.85f) / 0.105f));
        return flare - 0.02f * (u - 0.955f) / 0.045f;
    }

    private struct Row { public float y; public int k; public float u; public float extra; public bool top; }

    private const float CollarWidth = 2.8f;

    private static List<Row> Rows(Tower t, IEnumerable<float> extra)
    {
        var rows = new List<Row> { new Row { y = -6f, k = 0, u = 0f } };
        for (int k = 0; k < Drums(t); k++)
        {
            float y0 = DrumStart(t, k), length = DrumLength(t, k);
            foreach (float u in GlazeDrum(t, k) ? GlazeU : RoughU)
            {
                float y = y0 + u * length + (u == 0f && k > 0 ? 0.08f : 0f);
                if (y > t.height + 0.01f) break;
                rows.Add(new Row { y = Mathf.Min(y, t.height), k = k, u = u });
            }
        }
        foreach (float y in extra)
        {
            if (rows.Any(r => Mathf.Abs(r.y - y) < 0.05f)) continue;
            int k = DrumOf(t, y);
            rows.Add(new Row { y = y, k = k, u = Mathf.Clamp01((y - DrumStart(t, k)) / DrumLength(t, k)) });
        }
        // Collars: a flat underside out to CollarWidth, an upright rim, a nearly flat top back to the wall.
        foreach (float c in t.collars)
        {
            rows.RemoveAll(r => r.y > c - 0.15f && r.y < c + 1.75f);
            int k = DrumOf(t, c);
            float[] dy = { -0.02f, 0f, 1.1f, 1.25f, 1.6f };
            float[] wide = { 0f, CollarWidth, CollarWidth, CollarWidth - 0.35f, 0f };
            for (int i = 0; i < dy.Length; i++)
                rows.Add(new Row { y = c + dy[i], k = k, u = Mathf.Clamp01((c + dy[i] - DrumStart(t, k)) / DrumLength(t, k)), extra = wide[i] });
        }
        // Keep seam pairs (top of one drum, inset start of the next) in order.
        rows = rows.OrderBy(r => r.y).ThenBy(r => r.k).ToList();
        Row last = rows[rows.Count - 1];
        last.top = true;
        rows[rows.Count - 1] = last;
        return rows;
    }

    private static Vector3 OuterPoint(Tower t, Row row, int j)
    {
        float a = j * Mathf.PI * 2f / Sides;
        float phase = GlazeDrum(t, row.k) ? t.seed : Hash(t, row.k, 4) * 6.28f;
        float lobes = 0.09f * Mathf.Sin(2f * a + phase) + 0.06f * Mathf.Sin(3f * a + phase * 1.7f)
            + 0.22f * (Mathf.PerlinNoise(t.seed * 0.3f + Mathf.Cos(a) * 1.3f + row.y * 0.07f, t.seed * 0.7f + Mathf.Sin(a) * 1.3f + row.y * 0.05f) - 0.5f);
        if (t.hollow) lobes *= 0.5f;
        // Collar rims are eroded too: wider here, narrower there.
        float collar = row.extra > 0f ? row.extra * Mathf.Lerp(0.7f, 1.15f, Mathf.PerlinNoise(t.seed + Mathf.Cos(a) * 1.6f, Mathf.Sin(a) * 1.6f + row.k)) : 0f;
        float rr = RadiusAt(t, row.y) * Profile(t, row.k, row.u) * (1f + lobes) + collar;
        Vector3 p = Spine(t, row.y, row.k) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr;
        // A broken crown: the top edge rises and falls round the tower.
        if (row.top) p.y += Mathf.Clamp((Mathf.PerlinNoise(t.seed * 1.9f + Mathf.Cos(a) * 1.1f, t.seed * 0.4f + Mathf.Sin(a) * 1.1f) - 0.5f) * 9f,
            t.hollow ? -1f : -2.6f, t.hollow ? 0.8f : 1.8f);
        return p;
    }

    private static float InnerRadius(Tower t, float y) => RadiusAt(t, Mathf.Max(y, 4f)) * 0.55f;

    private static Vector3 InnerPoint(Tower t, Row row, int j)
    {
        float a = j * Mathf.PI * 2f / Sides;
        return Spine(t, row.y, row.k) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * InnerRadius(t, row.y);
    }

    private sealed class Opening { public float angle, half, y0, y1; }

    private static List<Opening> Openings(Tower t)
    {
        var list = new List<Opening>();
        if (!t.hollow) return list;
        Vector3 doorDir = new Vector3(Mathf.Cos(t.doorAngle), 0f, Mathf.Sin(t.doorAngle));
        Vector3 doorAt = new Vector3(t.at.x, 0f, t.at.y) + doorDir * t.r * 1.4f;
        float sill = Mathf.Max(0f, WorldMapTerrain.Height(doorAt.x, doorAt.z) - t.foot) - 1f;
        list.Add(new Opening { angle = t.doorAngle, half = 1.7f / t.r, y0 = sill, y1 = sill + 5.2f });
        list.Add(new Opening { angle = t.windowAngle, half = 1.4f / t.r, y0 = t.windowY, y1 = t.windowY + 3.4f });
        return list;
    }

    private static float ShaftTop(Tower t) => t.windowY + 5.5f;

    private static bool Open(List<Opening> openings, float midY, int j)
    {
        float a = (j + 0.5f) * 360f / Sides;
        foreach (Opening o in openings)
            if (midY > o.y0 && midY < o.y1 && Mathf.Abs(Mathf.DeltaAngle(a, o.angle * Mathf.Rad2Deg)) < o.half * Mathf.Rad2Deg) return true;
        return false;
    }

    private sealed class MeshParts
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> rough = new List<int>(), glaze = new List<int>();
    }

    private static GameObject TowerObject(Transform parent, Tower t)
    {
        var parts = new MeshParts();
        List<Opening> openings = Openings(t);
        var extra = new List<float>();
        foreach (Opening o in openings) { extra.Add(o.y0); extra.Add(o.y1); }
        if (t.hollow) extra.Add(ShaftTop(t));
        if (t.glazeTop > 0f) extra.Add(t.glazeTop);
        List<Row> rows = Rows(t, extra);
        Vector3 origin = new Vector3(t.at.x, t.foot, t.at.y);
        float seedUv = (float)rng.NextDouble();

        int[] outer = new int[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            outer[i] = parts.v.Count;
            for (int j = 0; j < Sides; j++) { parts.v.Add(OuterPoint(t, rows[i], j) - origin); parts.uv.Add(new Vector2(rows[i].y / t.height, seedUv)); }
        }
        int shaftRows = t.hollow ? rows.FindLastIndex(r => r.y <= ShaftTop(t) + 0.01f) : -1;
        int[] inner = new int[Mathf.Max(0, shaftRows + 1)];
        for (int i = 0; i <= shaftRows; i++)
        {
            inner[i] = parts.v.Count;
            for (int j = 0; j < Sides; j++) { parts.v.Add(InnerPoint(t, rows[i], j) - origin); parts.uv.Add(new Vector2(rows[i].y / t.height, seedUv)); }
        }

        bool IsOpen(int i, int j) => i >= 0 && i < rows.Count - 1 && t.hollow && i < shaftRows && Open(openings, (rows[i].y + rows[i + 1].y) * 0.5f, (j + Sides) % Sides);
        for (int i = 0; i + 1 < rows.Count; i++)
        {
            bool glazed = GlazeDrum(t, rows[i].k) && GlazeDrum(t, rows[i + 1].k) && rows[i].extra == 0f && rows[i + 1].extra == 0f;
            for (int j = 0; j < Sides; j++)
            {
                if (IsOpen(i, j)) continue;
                int jn = (j + 1) % Sides;
                int a = outer[i] + j, b = outer[i] + jn, c = outer[i + 1] + j, d = outer[i + 1] + jn;
                (glazed ? parts.glaze : parts.rough).AddRange(new[] { a, c, b, b, c, d });
            }
        }
        if (t.hollow)
        {
            for (int i = 0; i < shaftRows; i++)
                for (int j = 0; j < Sides; j++)
                {
                    if (IsOpen(i, j)) continue;
                    int jn = (j + 1) % Sides;
                    int a = inner[i] + j, b = inner[i] + jn, c = inner[i + 1] + j, d = inner[i + 1] + jn;
                    parts.glaze.AddRange(new[] { a, b, c, b, d, c });
                }
            // Jambs, sills and lintels round the openings (both sides drawn).
            for (int i = 0; i < shaftRows; i++)
                for (int j = 0; j < Sides; j++)
                {
                    if (!IsOpen(i, j)) continue;
                    int jn = (j + 1) % Sides;
                    if (!IsOpen(i, j - 1)) Quad(parts.rough, outer[i] + j, outer[i + 1] + j, inner[i] + j, inner[i + 1] + j);
                    if (!IsOpen(i, j + 1)) Quad(parts.rough, outer[i] + jn, outer[i + 1] + jn, inner[i] + jn, inner[i + 1] + jn);
                    if (!IsOpen(i - 1, j)) Quad(parts.rough, outer[i] + j, outer[i] + jn, inner[i] + j, inner[i] + jn);
                    if (!IsOpen(i + 1, j)) Quad(parts.rough, outer[i + 1] + j, outer[i + 1] + jn, inner[i + 1] + j, inner[i + 1] + jn);
                }
            // The shaft's ceiling, facing down.
            int centre = parts.v.Count;
            parts.v.Add(Spine(t, ShaftTop(t)) + Vector3.up * 0.6f - origin); parts.uv.Add(new Vector2(ShaftTop(t) / t.height, seedUv));
            for (int j = 0; j < Sides; j++) parts.rough.AddRange(new[] { centre, inner[shaftRows] + j, inner[shaftRows] + (j + 1) % Sides });
        }
        // Crown: a flat, slightly domed top.
        int top = rows.Count - 1, c0 = parts.v.Count;
        parts.v.Add(Spine(t, t.height) + Vector3.up * 0.15f - origin); parts.uv.Add(new Vector2(1f, seedUv));
        for (int j = 0; j < Sides; j++) parts.rough.AddRange(new[] { c0, outer[top] + (j + 1) % Sides, outer[top] + j });

        var root = new GameObject("Ruin tower — " + t.name) { layer = 7 };
        root.transform.SetParent(parent, false);
        root.transform.position = origin;
        Piece(root.transform, t.name + " stone", parts.v, parts.uv, parts.rough, stoneMat, false);
        if (parts.glaze.Count > 0) Piece(root.transform, t.name + " glaze", parts.v, parts.uv, parts.glaze, glazeMat, true);
        if (t.hollow) CrownTeeth(root.transform, t);
        return root;
    }

    private static void Quad(List<int> into, int a, int b, int c, int d)
    {
        into.AddRange(new[] { a, b, c, b, d, c });
        into.AddRange(new[] { a, c, b, b, c, d });
    }

    /// <summary>A child with its own compacted mesh asset, renderer and collider (glaze = SlipperySurface).</summary>
    private static GameObject Piece(Transform parent, string name, List<Vector3> v, List<Vector2> uv, List<int> tris, Material material, bool slippery)
    {
        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new List<int>(tris.Count);
        foreach (int i in tris)
        {
            if (!map.TryGetValue(i, out int k)) { k = nv.Count; map[i] = k; nv.Add(v[i]); nuv.Add(uv[i]); }
            nt.Add(k);
        }
        var mesh = new Mesh { name = name, indexFormat = nv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(nv); mesh.SetUVs(0, nuv); mesh.SetTriangles(nt, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/" + name + ".asset");
        var go = new GameObject(name) { layer = 7 };
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        if (slippery) go.AddComponent<SlipperySurface>();
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
        return go;
    }

    // Broken teeth round the crown rim, leaving gaps; on the hearth tower a lintel stands over the crown instead.
    private static void CrownTeeth(Transform root, Tower t)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        Vector3 origin = root.position, crown = Crown(t) - origin;
        float rim = RadiusAt(t, t.height) * 0.86f;
        if (t.hollow)
        {
            // Two posts and a lintel across the crown (a tentacle hangs under it).
            Vector3 across = new Vector3(Mathf.Cos(t.windowAngle + 1.2f), 0f, Mathf.Sin(t.windowAngle + 1.2f));
            Quaternion turn = Quaternion.LookRotation(Vector3.Cross(across, Vector3.up));
            // Worn and a little askew: the posts lean, the lintel sits crooked and one end has broken off short.
            for (int side = -1; side <= 1; side += 2)
                Box(v, uv, tris, crown + across * side * 2.1f + Vector3.up * 1.9f, new Vector3(1.1f, 4.4f, 1.2f), turn * Quaternion.Euler(R(-4f, 4f), 0f, side * 6f));
            Box(v, uv, tris, crown + Vector3.up * 4.5f + across * 0.4f, new Vector3(5.2f, 1f, 1.4f), Quaternion.LookRotation(Vector3.Cross(Vector3.up, across)) * Quaternion.Euler(0f, 7f, -5f));
        }
        else
        {
            int teeth = 4 + t.seed % 3;
            for (int i = 0; i < teeth; i++)
            {
                float a = (i + R(-0.2f, 0.2f)) / teeth * Mathf.PI * 2f;
                float tall = R(1.2f, 3.6f), wide = R(0.8f, 1.6f);
                Vector3 at = crown + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rim + Vector3.up * (tall * 0.5f - 0.3f);
                Box(v, uv, tris, at, new Vector3(wide, tall, R(0.7f, 1.1f)), Quaternion.Euler(R(-6f, 6f), -a * Mathf.Rad2Deg + 90f, R(-6f, 6f)));
            }
        }
        var go = Piece(root, t.name + " crown", v, uv, tris, stoneMat, false);
        if (t.hollow) go.name = t.name + " lintel";
    }

    private static void Box(List<Vector3> v, List<Vector2> uv, List<int> tris, Vector3 centre, Vector3 size, Quaternion rot)
    {
        Vector3 h = size * 0.5f;
        Vector3[] c =
        {
            new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
            new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
        };
        // A rough top: corners lifted or dropped a little.
        for (int i = 2; i < 8; i++) if (i == 2 || i == 3 || i == 6 || i == 7) c[i].y += R(-0.25f, 0.25f) * Mathf.Min(1f, size.y * 0.2f);
        int[][] faces = { new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 4, 7, 3 }, new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 }, new[] { 0, 1, 5, 4 } };
        foreach (int[] f in faces)
        {
            int s = v.Count;
            foreach (int k in f) { v.Add(centre + rot * c[k]); uv.Add(new Vector2(0.5f, 0.5f)); }
            tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }
    }

    // ---------------- Balconies and ledges ----------------

    private static Vector3 SlabTop(Slab s)
    {
        Tower t = T(s.tower);
        Vector3 dir = new Vector3(Mathf.Cos(Deg(s.angle)), 0f, Mathf.Sin(Deg(s.angle)));
        return Spine(t, s.y) + dir * (RadiusAt(t, s.y) + s.r * 0.45f);
    }

    private static GameObject SlabObject(Transform parent, Slab s)
    {
        s.top = SlabTop(s);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        const int N = 16;
        float seedA = R(0f, 50f), seedB = R(0f, 50f);
        float[] depth = { 0f, 0.35f, s.depth * 0.45f, s.depth * 0.85f };
        float[] share = { 1f, 0.97f, 0.78f, 0.32f };
        v.Add(new Vector3(0f, 0.05f, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
        for (int row = 0; row < depth.Length; row++)
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                float rr = s.r * share[row] * (1f + 0.25f * (Mathf.PerlinNoise(seedA + Mathf.Cos(a), seedB + Mathf.Sin(a) + row * 0.4f) - 0.5f));
                v.Add(new Vector3(Mathf.Cos(a) * rr, -depth[row], Mathf.Sin(a) * rr)); uv.Add(new Vector2(0.5f, 0.5f));
            }
        for (int i = 0; i < N; i++) tris.AddRange(new[] { 0, 1 + (i + 1) % N, 1 + i });
        for (int row = 0; row + 1 < depth.Length; row++)
            for (int i = 0; i < N; i++)
            {
                int a = 1 + row * N + i, b = 1 + row * N + (i + 1) % N, c = a + N, d = b + N;
                tris.AddRange(new[] { a, b, c, b, d, c });
            }
        int tip = v.Count, last = 1 + (depth.Length - 1) * N;
        v.Add(new Vector3(0f, -s.depth, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < N; i++) tris.AddRange(new[] { last + i, last + (i + 1) % N, tip });
        var holder = new GameObject("Ruin ledge — " + s.name) { layer = 7 };
        holder.transform.SetParent(parent, false);
        holder.transform.position = s.top;
        GameObject piece = Piece(holder.transform, s.name, v, uv, tris, stoneMat, false);
        piece.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
        return holder;
    }

    // ---------------- Street walls ----------------

    private static void WallObject(Transform parent, Wall w)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        Vector2 dir2 = (w.b - w.a).normalized;
        float length = Vector2.Distance(w.a, w.b);
        Vector3 mid = new Vector3((w.a.x + w.b.x) * 0.5f, 0f, (w.a.y + w.b.y) * 0.5f);
        mid.y = WorldMapTerrain.Height(mid.x, mid.z);
        Quaternion rot = Quaternion.LookRotation(new Vector3(dir2.x, 0f, dir2.y));
        float archFrom = w.archAt >= 0f ? w.archAt * length - 1.8f : -1f, archTo = archFrom + 3.6f;
        for (float d = 0f; d < length;)
        {
            float step = R(2f, 3.2f);
            float centre = d + step * 0.5f;
            Vector2 p2 = w.a + dir2 * centre;
            float ground = Mathf.Min(WorldMapTerrain.Height(p2.x - dir2.x * step * 0.5f, p2.y - dir2.y * step * 0.5f),
                WorldMapTerrain.Height(p2.x + dir2.x * step * 0.5f, p2.y + dir2.y * step * 0.5f)) - 1.5f;
            float tall = w.height * R(0.75f, 1.12f) * (rng.NextDouble() < 0.12 ? 0.55f : 1f);
            float thick = R(1.6f, 2.2f);
            Vector3 local(float along, float y) => new Vector3(p2.x, y, p2.y) - mid;
            if (archFrom >= 0f && centre > archFrom && centre < archTo)
            {
                // The passage: only the stones above a lintel at 4.8 m.
                float top = ground + 1.5f + w.height * 1.05f, bottom = ground + 1.5f + 4.8f;
                Box(v, uv, tris, local(0f, (top + bottom) * 0.5f), new Vector3(thick, top - bottom, step + 0.1f), rot);
            }
            else Box(v, uv, tris, local(0f, ground + (tall + 1.5f) * 0.5f), new Vector3(thick, tall + 1.5f, step + 0.05f), rot * Quaternion.Euler(0f, R(-3f, 3f), 0f));
            d += step;
        }
        var holder = new GameObject("Ruin wall — " + w.name) { layer = 7 };
        holder.transform.SetParent(parent, false);
        holder.transform.position = mid;
        Piece(holder.transform, w.name, v, uv, tris, stoneMat, false);
    }

    // ---------------- Hearth ----------------

    private static void Hearth(Tower t, Transform group, List<string> log)
    {
        Transform root = t.go.transform;
        Vector3 origin = root.position;
        Opening door = Openings(t)[0];
        float floorY = door.y0 + 1f + 0.25f;
        Vector3 centre = Spine(t, floorY);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        // A floor disc filling the shaft, and the hearth slab on it.
        float ri = InnerRadius(t, floorY) + 0.4f;
        Box(v, uv, tris, centre - origin + Vector3.down * 1.5f, new Vector3(ri * 1.9f, 3f, ri * 1.9f), Quaternion.identity);
        Box(v, uv, tris, centre - origin + Vector3.up * 0.3f, new Vector3(3.6f, 0.6f, 3.6f), Quaternion.Euler(0f, 20f, 0f));
        GameObject hearth = Piece(root, t.name + " hearth", v, uv, tris, stoneMat, false);

        var draftGo = new GameObject("Hearth draft") { layer = 2 };
        draftGo.transform.SetParent(root, false);
        float top = t.windowY + 2f, bottom = floorY + 0.6f;
        draftGo.transform.position = Spine(t, (top + bottom) * 0.5f);
        var box = draftGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(InnerRadius(t, top) * 1.5f, top - bottom, InnerRadius(t, top) * 1.5f);
        var draft = draftGo.AddComponent<ShaftDraft>();
        draft.maxFallSpeed = 7f;
        var heat = draftGo.AddComponent<RuinHearth>();
        heat.heatProbe = centre + Vector3.up * 1.2f;

        var lightGo = new GameObject("Hearth ember");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.position = centre + Vector3.up * 1.5f;
        var ember = lightGo.AddComponent<Light>();
        ember.type = LightType.Point; ember.color = new Color(1f, 0.42f, 0.12f); ember.range = 12f; ember.intensity = 0f; ember.shadows = LightShadows.None;
        heat.ember = ember;
        log.Add("hearth at " + centre.ToString("0.0") + ", draft " + bottom.ToString("0") + ".." + top.ToString("0") + " above the foot");
    }

    // ---------------- Creatures and tools ----------------

    private static void Creatures(Transform group, Transform life, List<string> log)
    {
        // Goo is climbing time: two blobs on a block at the gate tower's foot, one on each landing after that.
        const string Goo = "Assets/Prefabs/Creatures/Traversal/GooCreature.prefab";
        Tower gate = T("Gate tower");
        Vector3 gateFoot = Spine(gate, 0f) + new Vector3(Mathf.Cos(Deg(200f)), 0f, Mathf.Sin(Deg(200f))) * (RadiusAt(gate, 0f) + 2.4f);
        gateFoot.y = WorldMapTerrain.Height(gateFoot.x, gateFoot.z);
        Vector3 block = Block(group.Find("Street walls"), "Goo block — gate foot", gateFoot, new Vector3(2.6f, 1.6f, 2f));
        var gooSpots = new (string name, Vector3 at)[]
        {
            ("gate foot 1", block + new Vector3(0.5f, 0.45f, 0.2f)), ("gate foot 2", block + new Vector3(-0.6f, 0.45f, -0.3f)),
            ("gate balcony", S("Gate balcony").top + Vector3.up * 0.5f),
            ("hearth sill", S("Hearth window sill").top + Vector3.up * 0.5f),
            ("pair perch", S("Pair perch").top + Vector3.up * 0.5f),
        };
        int goo = 0;
        foreach (var g0 in gooSpots) if (Place(Goo, life, g0.at, "Ruins goo — " + g0.name) != null) goo++;

        // Fire in the dead-end pocket behind the hearth tower, on a low block (it stays where it is set).
        Vector3 pocket = new Vector3(-78f, 0f, 273f);
        pocket.y = WorldMapTerrain.Height(pocket.x, pocket.z);
        Vector3 plinth = Block(group.Find("Street walls"), "Fire block — pocket", pocket, new Vector3(2.2f, 2.2f, 2.2f));
        GameObject fire = Place("Assets/Prefabs/Creatures/Fire/FireSource.prefab", life, plinth + Vector3.up * 0.9f, "Ruins fire — pocket");

        // On the hearth tower's crown: a tentacle hanging under the lintel, and a bubble flower facing the pair.
        Tower hearth = T("Hearth tower");
        Transform lintel = hearth.go.transform.Find(hearth.name + " lintel");
        bool tentacle = false;
        var hanging = Object.FindObjectsByType<WorldMapHangingTentacle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        WorldMapHangingTentacle model = hanging.FirstOrDefault(h => h.gameObject.activeSelf && !h.transform.IsChildOf(group));
        if (lintel != null)
        {
            // The ray from under the stone's position must hit the lintel: put a marker at the lintel's middle.
            var hook = new GameObject("Lintel hook") { layer = 7 }.transform;
            hook.SetParent(hearth.go.transform, false);
            hook.position = Crown(hearth) + Vector3.up * 4.4f;
            var col = hook.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(1.2f, 1f, 1.2f);
            WorldMapHangingTentacle t = null;
            if (model != null) t = Object.Instantiate(model, life);
            else
            {
                GameObject made = Place("Assets/Prefabs/Creatures/TentacleCreature.prefab", life, hook.position, "tentacle");
                if (made != null) t = made.AddComponent<WorldMapHangingTentacle>();
            }
            if (t != null)
            {
                t.name = "Ruins tentacle — hearth lintel";
                t.gameObject.SetActive(true);
                t.Islands = null;
                t.Stone = hook;
                t.transform.position = hook.position + Vector3.down * 1.85f;
                tentacle = true;
            }
        }

        // Bubble flowers whose bubbles drift out over the two gaps (SkyIslandBubbleGuide lanes).
        var guide = group.gameObject.AddComponent<SkyIslandBubbleGuide>();
        int flowers = 0;
        void Flower(string name, Vector3 standOn, float standR, Vector3 toward, Vector3 target)
        {
            Vector3 dir = toward - standOn; dir.y = 0f; dir.Normalize();
            GameObject f = Place("Assets/Prefabs/Creatures/Bubbles/BubbleFlower.prefab", life, standOn + dir * standR * 0.5f + Vector3.up * 0.15f, "Ruins bubble flower — " + name);
            if (f == null) return;
            guide.lanes.Add(new SkyIslandBubbleGuide.Lane { flower = f.GetComponent<BubbleFlower>(), target = target });
            flowers++;
        }
        Vector3 hc = Crown(hearth), perch = S("Pair perch").top, balcony = S("Gate balcony").top;
        Vector3 collar = CollarPoint(hearth, hearth.collars[0], balcony);
        Flower("gate balcony", balcony, S("Gate balcony").r, collar, Vector3.Lerp(balcony, collar, 0.55f) + Vector3.up * 1.5f);
        Flower("hearth crown", hc, RadiusAt(hearth, hearth.height), perch, Vector3.Lerp(hc, perch, 0.5f) + Vector3.up * 2f);
        log.Add("goo " + goo + ", fire " + (fire != null) + ", tentacle " + tentacle + " (model " + (model != null) + "), bubble flowers " + flowers);
    }

    /// <summary>Point on top of a collar, on the side facing a world point.</summary>
    private static Vector3 CollarPoint(Tower t, float c, Vector3 toward)
    {
        Vector3 axis = Spine(t, c + 1.6f), dir = toward - axis; dir.y = 0f; dir.Normalize();
        return axis + dir * (RadiusAt(t, c) + CollarWidth * 0.5f);
    }

    /// <summary>A plain stone block sunk into the ground (top = returned point), for creatures to sit on.</summary>
    private static Vector3 Block(Transform parent, string name, Vector3 ground, Vector3 size)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        Box(v, uv, tris, Vector3.zero, size + Vector3.up * 1.5f, Quaternion.Euler(0f, R(0f, 90f), 0f));
        var holder = new GameObject(name) { layer = 7 };
        holder.transform.SetParent(parent, false);
        holder.transform.position = ground + Vector3.up * ((size.y + 1.5f) * 0.5f - 1.5f);
        Piece(holder.transform, name, v, uv, tris, stoneMat, false);
        return ground + Vector3.up * size.y;
    }

    private static GameObject Place(string path, Transform parent, Vector3 at, string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = at;
        go.name = name;
        return go;
    }
}
