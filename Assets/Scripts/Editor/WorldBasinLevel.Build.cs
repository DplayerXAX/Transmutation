using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class WorldBasinLevel
{
    private const string MeshFolder = "Assets/Generated/WorldMap/BasinLevel";
    private const string Backup = "Backups/basin-level-2026-12-05";
    private const string AlienFolder = "Assets/Generated/WorldMap/AlienGrove/";

    /// <summary>One piece of the climb: a fungus bracket (or rock) grown out of the wall at an angle round the basin.</summary>
    private sealed class Step
    {
        public string name; public float angle, top, width, depth, thickness = 1.1f; public bool rock;
        public GameObject go; public Vector3 topCentre;
    }

    // North climb, floor (about -35) to the rim (about +12). Gate 1: the terrace is 16 m up (a planted tree's bounce
    // cap, or goo hands). Gate 2: steps about 5.5-6 m apart (a jump boosted by essence, or a carried shroom; a plain
    // jump with the lip pull reaches about 3.9 m). Essence comes from the small trees on the terrace and the balcony.
    private static List<Step> NorthSteps() => new List<Step>
    {
        new Step { name = "Terrace (gate 1: planted tree or goo)", angle = 84f, top = -19f, width = 9f, depth = 5.5f, thickness = 1.6f },
        new Step { name = "Step 1", angle = 92f, top = -13.2f, width = 4.6f, depth = 3.6f },
        new Step { name = "Step 2", angle = 98f, top = -7.6f, width = 4.4f, depth = 3.4f },
        new Step { name = "Balcony", angle = 91f, top = -2f, width = 7.5f, depth = 5f, thickness = 1.4f },
        new Step { name = "Step 3", angle = 86f, top = 3.6f, width = 4.4f, depth = 3.4f },
        new Step { name = "Step 4", angle = 89.5f, top = 8.8f, width = 4.6f, depth = 3.6f },
    };

    private static Material cap, bounce, stalk, rockMat;

    private static void Build(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        if (world == null) return;
        Transform parent = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name.StartsWith(ParentName));
        if (parent == null) { log.Add("no " + ParentName); return; }
        Transform old = parent.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject(GroupName).transform;
        group.SetParent(parent, false);
        Directory.CreateDirectory(MeshFolder);
        foreach (string f in Directory.GetFiles(MeshFolder, "*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));

        cap = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Cap.mat");
        bounce = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Bounce.mat");
        stalk = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Stalk.mat");
        rockMat = new SerializedObject(world).FindProperty("surfaceMaterial").objectReferenceValue as Material;
        var rng = new System.Random(5);

        // ---- North climb ----
        var north = new GameObject("North climb to the rim lookout").transform;
        north.SetParent(group, false);
        List<Step> steps = NorthSteps();
        foreach (Step s in steps) Place(north, s, rng, log);
        Step terrace = steps[0], balcony = steps[3];
        GateTree(north, "Terrace essence tree", terrace, -0.32f, rng, log);
        GateTree(north, "Balcony essence tree", balcony, 0.32f, rng, log);
        Lookout(north, rng, log);
        Hang(north, steps, rng);

        // ---- Lake: a Recycle colony (eats the dead, grows flowers that drop goo) ----
        var lake = new GameObject("Lake shore recycle (goo for climbing)").transform;
        lake.SetParent(group, false);
        Colony(lake, new Vector2(88f, 21f), log);

        // ---- Switched off: ready-made stairs and the old floating exit ----
        var off = new List<string>();
        Transform hollow = parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Fungal Hollow");
        if (hollow != null)
            foreach (Transform t in hollow.GetComponentsInChildren<Transform>(true))
            {
                bool lowShelf = t.name.StartsWith("Shelf Fungus ") && int.TryParse(t.name.Substring(13).Split(' ')[0], out int n) && n >= LowestShelfOff;
                bool chimney = t.name == "Chimney Top (exit)" || t.name.StartsWith("Relic — Chimney Top");
                if ((lowShelf || chimney) && t.gameObject.activeSelf) { t.gameObject.SetActive(false); off.Add(t.name); }
            }
        // East stair: the low bracket a carried shroom reaches; essence from there to the first remaining shelf.
        var east = new GameObject("East stair low bracket").transform;
        east.SetParent(group, false);
        EastBracket(east, hollow, rng, log);

        Directory.CreateDirectory(Backup);
        File.AppendAllLines(Backup + "/restore.txt", off);
        log.Add("switched off: " + string.Join(", ", off));
        EditorSceneManagerMarkDirty(scene);
    }

    /// <summary>Marcus's east shelf stair: this shelf and every lower one are switched off.</summary>
    private const int LowestShelfOff = 5;

    private static void EditorSceneManagerMarkDirty(Scene scene) => UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);

    // ---------------- Pieces ----------------

    /// <summary>Wall face at a height along an angle: a ray from inside the basin outward.</summary>
    private static bool Wall(float angle, float y, out RaycastHit hit)
    {
        Vector2 from = Polar(angle, 40f), dir = (Polar(angle, 41f) - from).normalized;
        return Physics.Raycast(new Vector3(from.x, y, from.y), new Vector3(dir.x, 0f, dir.y), out hit, 90f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore);
    }

    private static void Place(Transform parent, Step s, System.Random rng, List<string> log)
    {
        // Wall face half a metre under the top (the bracket sits in the wall there).
        if (!Wall(s.angle, s.top - 0.5f, out RaycastHit face)) { log.Add("no wall for " + s.name); return; }
        Vector2 inward = (Centre - new Vector2(face.point.x, face.point.z)).normalized;
        Vector3 origin = new Vector3(face.point.x, s.top, face.point.z);
        Quaternion yaw = Quaternion.LookRotation(new Vector3(inward.x, 0f, inward.y));
        Mesh mesh = Bracket(s.name, s.width, s.depth, 1.6f, s.thickness, rng);
        var go = new GameObject(s.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(origin, yaw);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = s.rock ? rockMat : cap;
        var mc = go.GetComponent<MeshCollider>();
        mc.sharedMesh = mesh; mc.convex = true;
        go.layer = 0;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        s.go = go;
        s.topCentre = origin + yaw * new Vector3(0f, 0f, s.depth * 0.45f);
        log.Add($"{s.name}: top {s.top:0.0} at {s.topCentre.x:0.0},{s.topCentre.z:0.0} (wall r {Vector2.Distance(Centre, new Vector2(face.point.x, face.point.z)):0.0})");
    }

    /// <summary>
    /// A shelf fungus: a lobed half-lens. Local +z points out of the wall, y = 0 is the top; the back part is
    /// buried in the wall. Flat enough on top to stand on, rounded underneath.
    /// </summary>
    private static Mesh Bracket(string name, float width, float depth, float back, float thickness, System.Random rng, string folder = MeshFolder)
    {
        const int N = 48;
        float seed = (float)rng.NextDouble() * 6.28f, lobes = 3 + rng.Next(3), lobe = 0.06f + (float)rng.NextDouble() * 0.05f;
        var outline = new Vector2[N];
        for (int i = 0; i < N; i++)
        {
            float t = i / (float)N * Mathf.PI * 2f, c = Mathf.Cos(t);
            float front = Mathf.Clamp01((c + 0.2f) / 0.6f);
            float rho = 1f + front * lobe * Mathf.Sin(lobes * t + seed);
            outline[i] = new Vector2(Mathf.Sin(t) * width * 0.5f * rho, (c > 0f ? c * depth : c * back) * rho);
        }
        float[] topS = { 1f, 0.82f, 0.55f, 0.25f }, topY = { -0.22f, 0.02f, 0.1f, 0.14f };
        float[] botS = { 1f, 0.75f, 0.42f, 0.15f }, botY = { -0.3f, -0.6f, -0.9f, -1f };
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        void Ring(float s, float y)
        {
            foreach (Vector2 p in outline) { v.Add(new Vector3(p.x * s, y, p.y * s)); uv.Add(new Vector2(p.x * s / width + 0.5f, p.y * s / depth * 0.5f + 0.5f)); }
        }
        void Join(int a, int b, bool flip)
        {
            for (int i = 0; i < N; i++)
            {
                int j = (i + 1) % N, a0 = a + i, a1 = a + j, b0 = b + i, b1 = b + j;
                if (!flip) { tri.Add(a0); tri.Add(b0); tri.Add(a1); tri.Add(a1); tri.Add(b0); tri.Add(b1); }
                else { tri.Add(a0); tri.Add(a1); tri.Add(b0); tri.Add(a1); tri.Add(b1); tri.Add(b0); }
            }
        }
        for (int k = 0; k < topS.Length; k++) Ring(topS[k], topY[k]);
        int topCentre = v.Count; v.Add(new Vector3(0f, 0.15f, depth * 0.1f)); uv.Add(new Vector2(0.5f, 0.55f));
        for (int k = 0; k < botS.Length; k++) Ring(botS[k], botY[k] * thickness);
        int botCentre = v.Count; v.Add(new Vector3(0f, -thickness, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
        int bot0 = topCentre + 1;
        for (int k = 0; k < topS.Length - 1; k++) Join(k * N, (k + 1) * N, true);
        for (int i = 0; i < N; i++) { tri.Add((topS.Length - 1) * N + i); tri.Add((topS.Length - 1) * N + (i + 1) % N); tri.Add(topCentre); }
        Join(0, bot0, false); // rim: top ring 0 to bottom ring 0
        for (int k = 0; k < botS.Length - 1; k++) Join(bot0 + k * N, bot0 + (k + 1) * N, false);
        for (int i = 0; i < N; i++) { tri.Add(bot0 + (botS.Length - 1) * N + i); tri.Add(botCentre); tri.Add(bot0 + (botS.Length - 1) * N + (i + 1) % N); }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, folder + "/" + Safe(name) + ".asset");
        return mesh;
    }

    private static string Safe(string s) => new string(s.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    /// <summary>A small grown Mushroom Tree with a solid cap: it makes essence (and, left alone, a BounceShroom).</summary>
    private static void GateTree(Transform parent, string name, Step on, float side, System.Random rng, List<string> log)
    {
        if (on.go == null) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Creatures/MushroomTree.prefab");
        Transform t = on.go.transform;
        Vector3 at = t.position + t.rotation * new Vector3(on.width * side, 0.1f, on.depth * 0.35f);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
        var tree = go.GetComponent<MushroomTree>();
        var so = new SerializedObject(tree);
        so.FindProperty("solidCapMaterial").objectReferenceValue = cap;
        so.FindProperty("bounceCapMaterial").objectReferenceValue = bounce;
        so.ApplyModifiedPropertiesWithoutUndo();
        tree.Configure(1.7f, 1.3f, false, 1f);
        var stalkRenderer = go.transform.Find("Stalk")?.GetComponentInChildren<Renderer>();
        if (stalkRenderer != null && stalk != null) stalkRenderer.sharedMaterial = stalk;
        EditorUtility.SetDirty(tree);
        log.Add(name + " at " + at.ToString("0.0"));
    }

    /// <summary>The way out on the north rim: a rock spur leaning over the slope down to the canyon.</summary>
    private static void Lookout(Transform parent, System.Random rng, List<string> log)
    {
        Vector2 p = Polar(90f, 91f);
        if (!Ground(p.x, p.y, out RaycastHit h, 80f)) { log.Add("no ground for the lookout"); return; }
        var s = new Step { name = "Rim lookout", angle = 90f, top = h.point.y + 1.4f, width = 7f, depth = 6f, thickness = 3f, rock = true };
        Mesh mesh = Bracket(s.name, s.width, s.depth, 2.5f, s.thickness, rng);
        var go = new GameObject(s.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        go.transform.SetParent(parent, false);
        // Faces north, away from the basin.
        go.transform.SetPositionAndRotation(new Vector3(p.x, s.top, p.y), Quaternion.LookRotation(Vector3.forward));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
        var mc = go.GetComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
        Decor(parent, "Decor_GlowSacs_2", go.transform.position + new Vector3(-2.6f, -0.2f, -1f), 0.8f, rng);
        Decor(parent, "Decor_Mushrooms_3", go.transform.position + new Vector3(2.8f, -0.3f, -1.5f), 0.9f, rng);
        log.Add("lookout top " + s.top.ToString("0.0") + " at " + go.transform.position.ToString("0"));
    }

    /// <summary>Hanging veils and glow sacs under the brackets, creepers on the wall between them.</summary>
    private static void Hang(Transform parent, List<Step> steps, System.Random rng)
    {
        var decor = new GameObject("Bracket decor (no colliders)").transform;
        decor.SetParent(parent, false);
        foreach (Step s in steps)
        {
            if (s.go == null) continue;
            Transform t = s.go.transform;
            Decor(decor, "Decor_HangingVeils_" + rng.Next(6), t.position + t.rotation * new Vector3(0f, -s.thickness, s.depth * 0.3f), 0.55f, rng);
            Decor(decor, "Decor_Creepers_" + rng.Next(6), t.position + t.rotation * new Vector3(s.width * 0.55f, -2.5f, 0.2f), 0.7f, rng);
        }
    }

    private static void Decor(Transform parent, string prefabName, Vector3 at, float scale, System.Random rng)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WorldDecor/" + prefabName + ".prefab");
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
        go.transform.localScale = Vector3.one * scale;
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
    }

    private static void Colony(Transform parent, Vector2 p, List<string> log)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Creatures/Compost/CompostCreature.prefab");
        if (prefab == null || !Ground(p.x, p.y, out RaycastHit h)) { log.Add("no recycle placed"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = "Recycle — lake shore";
        go.transform.position = h.point;
        log.Add("recycle at " + h.point.ToString("0.0"));
    }

    /// <summary>One bracket below the lowest remaining east shelf: a carried shroom reaches it, essence the shelf above.</summary>
    private static void EastBracket(Transform parent, Transform hollow, System.Random rng, List<string> log)
    {
        Transform first = hollow?.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Shelf Fungus " + (LowestShelfOff - 1) + " "));
        if (first == null) { log.Add("no east shelf " + (LowestShelfOff - 1)); return; }
        Bounds b = first.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
        float shelfTop = b.max.y;
        Vector2 at = new Vector2(b.center.x, b.center.z);
        float angle = Mathf.Atan2(at.y - Centre.y, at.x - Centre.x) * Mathf.Rad2Deg - 5.5f;
        // Gate 1 (above the walkable foot): 6.9-9 m, so a carried shroom (about 9.2 m with the lip pull) reaches it but
        // a jump boosted by essence (about 6.9 m) does not. Gate 2 (to the shelf): 4.6-6.2 m, essence or a shroom.
        Vector2 spot = Polar(angle, Vector2.Distance(Centre, at) - 1.5f);
        float ground = Walkable(new Bounds(new Vector3(spot.x, shelfTop, spot.y), new Vector3(3f, 0f, 3f)), 5f);
        float top = Mathf.Clamp(ground + 7.6f, shelfTop - 6.2f, shelfTop - 4.6f);
        log.Add($"east: walkable foot {ground:0.0}");
        var s = new Step { name = "East low bracket", angle = angle, top = top, width = 4.4f, depth = 3.4f };
        Place(parent, s, rng, log);
        log.Add($"east: shelf {LowestShelfOff - 1} top {shelfTop:0.0}, bracket top {s.top:0.0}");
    }

    // ---------------- Check, capture, restore ----------------

    private static void Check(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        Transform group = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == GroupName);
        if (group == null) { log.Add("not built"); return; }
        var pieces = group.GetComponentsInChildren<MeshCollider>(true).Where(c => c.convex && c.GetComponent<MeshRenderer>() != null).ToList();
        Bounds? prev = null;
        foreach (MeshCollider c in pieces)
        {
            Bounds b = c.bounds;
            // What is under the front edge (floor or the previous piece), and headroom over the top.
            Vector3 frontTop = new Vector3(b.center.x, b.max.y + 0.3f, b.center.z);
            bool head = Physics.CheckSphere(frontTop + Vector3.up * 1.4f, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            float below = Physics.Raycast(new Vector3(b.center.x, b.min.y - 0.2f, b.center.z), Vector3.down, out RaycastHit h, 60f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : float.NaN;
            string gap = prev.HasValue ? $" rise {b.max.y - prev.Value.max.y:0.0} edge gap {EdgeGap(prev.Value, b):0.0}" : "";
            log.Add($"{c.name}: top {b.max.y:0.0}, walkable ground near {Walkable(b, 6f):0.0}{gap}{(head ? " HEADROOM BLOCKED" : "")}");
            if (c.transform.parent.name.StartsWith("North")) prev = b;
        }
        Transform hollow = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Fungal Hollow");
        if (hollow != null)
            foreach (Transform t in hollow.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Shelf Fungus ")))
            {
                var rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                log.Add($"{t.name} [{(t.gameObject.activeInHierarchy ? "on" : "off")}]: top {b.max.y:0.0} at {b.center.x:0},{b.center.z:0}, walkable ground near {Walkable(b, 6f):0.0}");
            }
        foreach (Transform t in group.GetComponentsInChildren<Transform>(true).Where(t => t.GetComponent<Creature>() != null))
            log.Add(t.name + " at " + t.position.ToString("0.0"));
    }

    /// <summary>
    /// Highest terrain a player can stand on (slope up to 40 degrees) under or within <paramref name="reach"/> of a
    /// piece's footprint and below its top: the real height of the gate up to it.
    /// </summary>
    private static float Walkable(Bounds b, float reach)
    {
        float best = float.NegativeInfinity;
        for (float x = b.min.x - reach; x <= b.max.x + reach; x += 1f)
        for (float z = b.min.z - reach; z <= b.max.z + reach; z += 1f)
        {
            // The ground itself, not marcus's shelves and ledges (they share the terrain layer).
            RaycastHit h = Physics.RaycastAll(new Vector3(x, b.max.y - 0.5f, z), Vector3.down, 60f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore)
                .Where(r => r.collider.transform.IsChildOf(world.transform)).OrderBy(r => r.distance).FirstOrDefault();
            if (h.collider == null) continue;
            if (h.normal.y < Mathf.Cos(40f * Mathf.Deg2Rad)) continue;
            // A patch counts only with walkable ground round it (not a lone flat triangle on the wall).
            int ok = 0;
            for (int k = 0; k < 4; k++)
            {
                Vector3 side = new Vector3(x, h.point.y + 1.2f, z) + Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward * 1.2f;
                if (Physics.Raycast(side, Vector3.down, out RaycastHit s, 3f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore) && s.normal.y >= 0.7f) ok++;
            }
            if (ok >= 3) best = Mathf.Max(best, h.point.y);
        }
        return best;
    }

    /// <summary>Horizontal distance between the two boxes' footprints (0 when they overlap).</summary>
    private static float EdgeGap(Bounds a, Bounds b)
    {
        float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
        float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static void Capture(List<string> log)
    {
        EnsureTerrain(log);
        Directory.CreateDirectory("ArtCaptures/BasinLevel");
        var shots = new (string name, Vector3 from, Vector3 look)[]
        {
            ("01_north_wall_from_floor", new Vector3(118f, -31f, 70f), new Vector3(125f, -8f, 106f)),
            ("02_north_wall_side", new Vector3(92f, -14f, 86f), new Vector3(127f, -10f, 106f)),
            ("03_from_terrace_up", new Vector3(132f, -16f, 98f), new Vector3(124f, 4f, 116f)),
            ("04_lookout_north", new Vector3(125f, 16f, 124f), new Vector3(110f, -5f, 175f)),
            ("05_basin_from_lookout", new Vector3(125f, 18f, 128f), new Vector3(125f, -30f, 40f)),
            ("06_east_stair", new Vector3(150f, -30f, 20f), new Vector3(180f, -24f, 8f)),
            ("07_lake_recycle", new Vector3(80f, -30f, 40f), new Vector3(92f, -38f, 20f)),
            ("08_maze_overhead", new Vector3(125f, 45f, 0f), new Vector3(125f, -36f, 42f)),
            ("09_maze_eye_south", new Vector3(126f, -33.5f, 4f), new Vector3(122f, -32f, 40f)),
            ("10_maze_eye_west", new Vector3(92f, -33f, 50f), new Vector3(125f, -31f, 45f)),
            ("11_outskirts_wide", new Vector3(10f, 70f, -60f), new Vector3(110f, -10f, 50f)),
            ("12_outskirts_west_rim", new Vector3(30f, 8f, 30f), new Vector3(80f, -5f, 45f)),
        };
        var go = new GameObject("Basin level camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        if (Camera.main != null) camera.CopyFrom(Camera.main);
        camera.nearClipPlane = 0.1f; camera.farClipPlane = 1200f; camera.fieldOfView = 64f;
        const int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            foreach (var s in shots)
            {
                camera.transform.position = s.from; camera.transform.LookAt(s.look);
                camera.targetTexture = rt; camera.Render();
                RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
                File.WriteAllBytes("ArtCaptures/BasinLevel/" + s.name + ".png", image.EncodeToPNG());
            }
            log.Add("captured " + shots.Length);
        }
        finally
        {
            RenderTexture.active = null; camera.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(image);
        }
    }

    /// <summary>Removes the group and switches marcus's pieces back on.</summary>
    private static void Restore(Scene scene, List<string> log)
    {
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        Transform group = all.FirstOrDefault(t => t.name == GroupName);
        if (group != null) { Object.DestroyImmediate(group.gameObject); log.Add("group removed"); }
        string file = Backup + "/restore.txt";
        if (!File.Exists(file)) return;
        var names = new HashSet<string>(File.ReadAllLines(file));
        Transform hollow = all.FirstOrDefault(t => t != null && t.name == "Fungal Hollow");
        int on = 0;
        if (hollow != null)
            foreach (Transform t in hollow.GetComponentsInChildren<Transform>(true))
                if (names.Contains(t.name) && !t.gameObject.activeSelf) { t.gameObject.SetActive(true); on++; }
        File.Delete(file);
        log.Add("switched back on " + on);
        EditorSceneManagerMarkDirty(scene);
    }
}
