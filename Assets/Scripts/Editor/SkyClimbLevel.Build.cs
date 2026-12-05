using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Builds the sky climb into the open scene: stones (saved meshes + colliders), landmarks, water, creatures.
public static partial class SkyClimbLevel
{
    private static System.Random rng;
    private static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

    private static void Build(Scene scene, List<string> log)
    {
        SkyIslands islands = Islands();
        if (islands == null) { log.Add("no SkyIslands"); return; }
        rng = new System.Random(71203);
        Directory.CreateDirectory(Backup);
        string before = Backup + "/stones_before.txt";
        if (!File.Exists(before))
        {
            // The scene as it is in memory (unsaved edits included), and the old stones.
            const string copy = "Assets/Scene_World_SkyClimbBackup.unity";
            if (!EditorSceneManager.SaveScene(scene, copy, true)) { log.Add("backup failed, nothing built"); return; }
            File.Copy(copy, Backup + "/Scene_World_in_memory.unity", true);
            AssetDatabase.DeleteAsset(copy);
            if (File.Exists(copy)) { File.Delete(copy); if (File.Exists(copy + ".meta")) File.Delete(copy + ".meta"); }
            File.WriteAllLines(before, Enumerable.Range(0, islands.stones.Length).Select(i => string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4}", islands.stones[i].x, islands.stones[i].y, islands.stones[i].z, islands.radii[i], islands.scenery[i] ? 1 : 0)));
            log.Add("backed up, " + islands.stones.Length + " old stones");
        }
        Transform old = Group(scene);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Generated/WorldMap", "SkyClimb");
        foreach (string f in Directory.GetFiles(MeshFolder, "*.asset")) AssetDatabase.DeleteAsset(f.Replace((char)92, '/'));

        Layout();
        var group = new GameObject(GroupName).transform;
        SceneManager.MoveGameObjectToScene(group.gameObject, scene);
        group.SetParent(islands.transform.parent, true);
        Transform stones = Child(group, "Stones"), marks = Child(group, "Landmarks"), water = Child(group, "Water"), life = Child(group, "Creatures"), far = Child(group, "Outlying stones");

        foreach (Piece p in pieces) p.go = Stone(stones, p, islands);

        // Outlying stones, kept well clear of the route so they are no shortcut for feet.
        int decoys = 0;
        var ic = new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z);
        var placed = new List<Piece>(pieces);
        for (int k = 0; k < 600 && decoys < 18; k++)
        {
            Piece near = pieces[rng.Next(pieces.Count)];
            if (near.top.y < 20f) continue;
            float r = rng.NextDouble() < 0.3 ? R(5f, 8f) : R(1.5f, 3.6f);
            Vector3 at = near.top + new Vector3(R(-42f, 42f), R(-12f, 14f), R(-42f, 42f));
            if (WorldMapBuild.IslandRadial(at.x - ic.x, at.z - ic.y) < WorldMapTerrain.IslandRadius + 8f) continue;
            if (at.y < WorldMapTerrain.Height(at.x, at.z) + 22f || placed.Any(q => Vector3.Distance(q.top, at) < q.r + r + 17f)) continue;
            var p = new Piece { name = "Outlying " + decoys, kind = Kind.Step, top = at, r = r, depth = r * R(1.6f, 2.4f) };
            p.go = Stone(far, p, islands);
            placed.Add(p); decoys++;
        }

        // Landmarks: each rest carries a cluster of leaning quartz horns, one more and taller the higher it is.
        var quartz = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/SkyIslandQuartz.mat");
        string[] rests = { "Start", "Rest 1", "Rest 2", "Rest 3", "Rest 4" };
        for (int i = 0; i < rests.Length; i++) Horns(marks, Get(rests[i]), 2 + i, 5f + i * 1.5f, quartz, islands);

        Horns(marks, Get("Spring"), 3, 7f, quartz, islands);
        Water(water);
        Creatures(islands, life, log);
        SpringCreatures(islands, life, log);

        // The old generated stones give way; the altar stays.
        int last = islands.stones.Length - 1;
        islands.stones = new[] { islands.stones[last] };
        islands.radii = new[] { islands.radii[last] };
        islands.scenery = new[] { false };
        islands.Rebuild();
        EditorUtility.SetDirty(islands);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add("built " + pieces.Count + " stones, " + decoys + " outlying, quartz " + (quartz != null));
    }

    private static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    // ---------------- Stones ----------------

    private static GameObject Stone(Transform parent, Piece p, SkyIslands islands)
    {
        var go = new GameObject("Sky Climb — " + p.name) { layer = 7 };
        go.transform.SetParent(parent, false);
        go.transform.position = p.top;
        Mesh mesh = StoneMesh(p);
        mesh.name = p.name;
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/" + p.name + ".asset");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        Material under = islands.underMaterial != null ? islands.underMaterial : islands.topMaterial;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { islands.topMaterial, under };
        go.AddComponent<MeshCollider>().sharedMesh = mesh;

        // Growths keep off the middle, so landings stay clear; domes stay bare (their shape says "nothing to hold").
        if (p.kind != Kind.Dome && p.r > 2f && islands.topDecor.Length > 0)
            for (int g = 0, n = p.r > 4f ? 5 : 2; g < n; g++)
            {
                float a = R(0f, 6.28f), d = p.r * R(0.6f, 0.75f);
                Decor(islands.topDecor[rng.Next(islands.topDecor.Length)], go.transform,
                    p.top + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.45f, 0.9f));
            }
        if (p.depth > 4f && islands.hangingDecor.Length > 0)
            for (int v = 0; v < 2; v++)
            {
                float a = R(0f, 6.28f);
                Decor(islands.hangingDecor[rng.Next(islands.hangingDecor.Length)], go.transform,
                    p.top + new Vector3(Mathf.Cos(a) * p.r * 0.3f, -p.depth * 0.6f, Mathf.Sin(a) * p.r * 0.3f), Quaternion.Euler(180f, R(0f, 360f), 0f), R(0.7f, 1.3f));
            }
        return go;
    }

    private static void Decor(GameObject prefab, Transform parent, Vector3 at, Quaternion rotation, float scale)
    {
        if (prefab == null) return;
        var made = PrefabUtility.IsPartOfPrefabAsset(prefab) ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent) : Object.Instantiate(prefab, parent);
        made.transform.SetPositionAndRotation(at, rotation);
        made.transform.localScale = prefab.transform.localScale * scale;
        // Decor does not change where hands and feet fit.
        foreach (Collider c in made.GetComponentsInChildren<Collider>(true)) c.enabled = false;
    }

    // Rows of (depth below the top, radius). Submesh 0 = rough ground top, 1 = dark smooth rock.
    private static Mesh StoneMesh(Piece p)
    {
        int sides = p.r > 4f ? 22 : 15;
        float seedA = R(0f, 100f), seedB = R(0f, 100f), stretch = R(0.88f, 1.12f), turn = R(0f, 360f);
        var rows = new List<Vector2>();
        float d = p.depth, r = p.r;
        bool dome = p.kind == Kind.Dome;
        if (dome)   // bare crown, then a brow with nothing flat to hold
        {
            float s = r / 7.5f;
            rows.AddRange(new[] { new Vector2(0f, r * 0.29f), new Vector2(1.5f * s, r * 0.48f), new Vector2(3.8f * s, r * 0.73f), new Vector2(7.5f * s, r),
                new Vector2(d * 0.5f, r * 0.94f), new Vector2(d * 0.75f, r * 0.62f), new Vector2(d * 0.92f, r * 0.25f) });
        }
        else
        {
            // Undersides differ from stone to stone: a blunt slab, a crooked spike, a hanging root, a craggy column.
            int form = p.kind == Kind.Tower ? 3 : rng.Next(0, 3);
            rows.Add(new Vector2(0f, r));
            rows.Add(new Vector2(0.4f, r * 0.97f));
            const int N = 8;
            for (int k = 1; k <= N; k++)
            {
                float t = k / (N + 0.6f);
                float shape = form == 0 ? Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow(t, 2.2f))) : form == 1 ? Mathf.Pow(1f - t, 0.8f)
                    : form == 2 ? Mathf.Max(0.16f, 1f - t * 1.9f) * (1f - 0.3f * t) : Mathf.Pow(1f - Mathf.Pow(t, 3.2f), 0.8f);
                rows.Add(new Vector2(Mathf.Lerp(0.4f, d, t), r * Mathf.Max(0.08f, shape * R(0.82f, 1.14f))));
            }
        }
        var drift = new Vector3[rows.Count];
        for (int k = 2; k < rows.Count; k++)
            drift[k] = drift[k - 1] + (dome ? Vector3.zero : new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * r * 0.11f);
        float lobeA = R(0f, 6.28f), lobeB = R(0f, 6.28f);

        Quaternion spin = Quaternion.Euler(0f, turn, 0f);
        Vector3 At(int i, int row)
        {
            float a = i * Mathf.PI * 2f / sides;
            float noise = Mathf.PerlinNoise(seedA + Mathf.Cos(a) * 1.4f, seedB + Mathf.Sin(a) * 1.4f + (dome ? 0f : row * 0.35f)) - 0.5f;
            float crag = dome || row < 2 ? 0f : (Mathf.PerlinNoise(seedB + a * 1.9f, seedA + row * 0.9f) - 0.5f) * Mathf.Sin(a * 0.5f);
            float lobes = dome ? 0f : 0.1f * Mathf.Sin(2f * a + lobeA) + 0.07f * Mathf.Sin(3f * a + lobeB);
            float rr = rows[row].y * (1f + lobes + noise * (dome ? 0.12f : row < 2 ? 0.3f : 0.6f) + crag * 0.7f);
            return spin * new Vector3(Mathf.Cos(a) * rr * stretch, -rows[row].x, Mathf.Sin(a) * rr / stretch) + drift[row];
        }
        var v = new List<Vector3> { new Vector3(0f, 0.08f, 0f) };
        var top = new List<int>();
        var under = new List<int>();
        for (int i = 0; i < sides; i++) v.Add(At(i, 0));
        for (int i = 0; i < sides; i++) top.AddRange(new[] { 0, 1 + (i + 1) % sides, 1 + i });
        // The rough edge keeps its own vertices (a hard lip); below it the sides are smooth.
        int start = v.Count;
        for (int i = 0; i < sides; i++) v.Add(At(i, 0));
        for (int i = 0; i < sides; i++) v.Add(At(i, 1));
        Band(start, start + sides, sides, dome ? under : top);
        start = v.Count;
        for (int row = 1; row < rows.Count; row++)
            for (int i = 0; i < sides; i++) v.Add(At(i, row));
        for (int row = 0; row + 2 < rows.Count; row++) Band(start + row * sides, start + (row + 1) * sides, sides, under);
        int low = v.Count - sides;
        Vector3 tip = Vector3.zero;
        for (int i = 0; i < sides; i++) tip += v[low + i] / sides;
        v.Add(new Vector3(tip.x, -d, tip.z));
        for (int i = 0; i < sides; i++) under.AddRange(new[] { low + i, low + (i + 1) % sides, v.Count - 1 });
        var mesh = new Mesh { subMeshCount = 2 };
        mesh.SetVertices(v);
        mesh.SetTriangles(top, 0);
        mesh.SetTriangles(under, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Band(int a, int b, int sides, List<int> into)
    {
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            into.AddRange(new[] { a + i, a + j, b + i, a + j, b + j, b + i });
        }
    }

    private static void Horns(Transform parent, Piece rest, int count, float height, Material quartz, SkyIslands islands)
    {
        Transform root = Child(parent, "Horns — " + rest.name);
        root.position = rest.top;
        root.gameObject.layer = 7;
        var v = new List<Vector3>();
        var t = new List<int>();
        // Beside the way through, not on it.
        Piece next = pieces.FirstOrDefault(q => q.from == rest.name);
        Vector3 way = next != null ? next.top - rest.top : Vector3.forward;
        float baseAngle = Mathf.Atan2(way.z, way.x) + Mathf.PI * 0.5f - (count - 1) * 0.21f;
        for (int h = 0; h < count; h++)
        {
            float a = baseAngle + h * 0.42f, tall = height * R(0.6f, 1.1f), thick = R(0.35f, 0.7f);
            Vector3 foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rest.r * 0.68f + Vector3.down * 0.4f;
            Vector3 inward = new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a));
            const int Rings = 7, Sides = 7;
            int s = v.Count;
            for (int k = 0; k <= Rings; k++)
            {
                float f = k / (float)Rings;
                Vector3 c = foot + Vector3.up * tall * f + inward * (tall * 0.35f * f * f - 0.6f * Mathf.Sin(f * Mathf.PI));
                for (int i = 0; i < Sides; i++)
                {
                    float b = i * Mathf.PI * 2f / Sides;
                    v.Add(c + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * thick * (1f - f * 0.94f));
                }
            }
            for (int k = 0; k < Rings; k++)
                for (int i = 0; i < Sides; i++)
                {
                    int j = (i + 1) % Sides, p0 = s + k * Sides, p1 = p0 + Sides;
                    t.AddRange(new[] { p0 + i, p1 + i, p0 + j, p0 + j, p1 + i, p1 + j });
                }
        }
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/Horns " + rest.name + ".asset");
        root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = quartz != null ? quartz : islands.underMaterial;
    }

    // ---------------- Water ----------------

    private static void Water(Transform parent)
    {
        Transform landing = Child(parent, "Landing on the islet");
        landing.position = Get("Water islet").top + Vector3.up * 1.2f;
        WaterBody a = Blob(parent, "Broken water 1", new Vector3(-27f, 45.2f, -16f), 2.2f);
        WaterBody b = Blob(parent, "Broken water 2", new Vector3(-33.5f, 48.5f, -18.5f), 1.9f);
        a.next = b;
        a.gravityMode = WaterBody.GravityMode.Direction;
        a.gravityDirection = (b.transform.position - a.transform.position).normalized;
        b.landing = landing;
        b.gravityMode = WaterBody.GravityMode.Direction;
        b.gravityDirection = (landing.position - b.transform.position).normalized;
    }

    private static WaterBody Blob(Transform parent, string name, Vector3 at, float r)
    {
        var w = Child(parent, name).gameObject.AddComponent<WaterBody>();
        w.transform.position = at;
        w.shape = WaterBody.Shape.Blob;
        w.lobes = new List<Vector4> { new Vector4(0f, 0f, 0f, r), new Vector4(r * 0.7f, r * 0.3f, r * 0.4f, r * 0.6f), new Vector4(-r * 0.5f, -r * 0.4f, r * 0.3f, r * 0.55f) };
        w.tintDepth = 10f;
        return w;
    }

    // ---------------- Creatures ----------------

    private static Vector3 On(string stone, float angle, float share)
    {
        Piece p = Get(stone);
        return p.top + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * p.r * share + Vector3.up * 0.15f;
    }

    private static void Creatures(SkyIslands islands, Transform life, List<string> log)
    {
        // Bubble flowers: the existing ones, on the near side of each crossing; their bubbles drift out over the gap.
        var flowers = islands.GetComponentsInChildren<BubbleFlower>(true);
        var guide = islands.GetComponentInChildren<SkyIslandBubbleGuide>(true);
        var spots = new (string stone, string toward)[] { ("Rest 1", "Dome perch"), ("Rest 2", "Water perch"), ("Water islet", "Rest 3 brow"),
            ("West top", "Twin hook"), ("Shard c", "Shard d"), ("Fork", "Dome catch") };
        if (guide != null) guide.lanes.Clear();
        for (int i = 0; i < flowers.Length; i++)
        {
            bool used = i < spots.Length;
            flowers[i].gameObject.SetActive(used);
            EditorUtility.SetDirty(flowers[i].gameObject);
            if (!used) continue;
            Vector3 a = Get(spots[i].stone).top, b = Get(spots[i].toward).top, dir = b - a;
            dir.y = 0f;
            flowers[i].transform.position = a + dir.normalized * Get(spots[i].stone).r * 0.45f + Vector3.up * 0.12f;
            if (guide != null) guide.lanes.Add(new SkyIslandBubbleGuide.Lane { flower = flowers[i], target = Vector3.Lerp(a, b, 0.5f) });
            EditorUtility.SetDirty(flowers[i].transform);
        }
        if (guide != null) EditorUtility.SetDirty(guide);

        // Rewind coils, one per rest (the spare on the islet).
        var coils = Object.FindObjectsByType<RewindCoil>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.name.StartsWith("Rewind Coil (Sky Stone")).OrderBy(c => c.name).ToArray();
        string[] rests = { "Start", "Rest 1", "Rest 2", "Rest 3", "Rest 4" };
        for (int i = 0; i < coils.Length; i++)
        {
            coils[i].transform.position = On(i < rests.Length ? rests[i] : "Water islet", 2.4f, 0.3f) + Vector3.up * 0.4f;
            EditorUtility.SetDirty(coils[i].transform);
        }

        // Tentacles hang under stones they can be taken from.
        var hanging = Object.FindObjectsByType<WorldMapHangingTentacle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        string[] hosts = { "Outer b", "Dome launch", "Dome perch", "Water perch", "Twin step b", "Twin hook", "Shard hook", "Rest 4" };
        for (int i = 0; i < hanging.Length; i++)
        {
            bool used = i < hosts.Length;
            hanging[i].gameObject.SetActive(used);
            EditorUtility.SetDirty(hanging[i].gameObject);
            if (!used) continue;
            Piece h = Get(hosts[i]);
            hanging[i].Stone = h.go.transform;
            hanging[i].transform.position = h.top + Vector3.down * (h.depth + 1.35f);
            hanging[i].name = "Hanging tentacle — " + h.name;
            EditorUtility.SetDirty(hanging[i]);
            EditorUtility.SetDirty(hanging[i].transform);
        }

        // Goo before each bare wall; one spider at its den.
        int goo = 0;
        foreach (string s in new[] { "Fork", "Rest 1", "Rest 1", "Rest 2", "Water islet", "Rest 3", "West top", "Rest 4" })
            if (Place("Assets/Prefabs/Creatures/Traversal/GooCreature.prefab", life, On(s, 4f + goo * 0.8f, 0.4f) + Vector3.up * 0.4f, "Sky climb goo — " + s) != null) goo++;
        GameObject spider = Place("Assets/Prefabs/Creatures/Spiders/SkySpider.prefab", life, Get("Spider den").top + Vector3.up * 2.6f, "Sky climb spider");
        if (spider != null && spider.TryGetComponent(out SkySpider sky))
        {
            var so = new SerializedObject(sky);
            so.FindProperty("webScale").floatValue = 0.6f;   // the den web stays small: the crossing is the player's to spin
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        log.Add("flowers " + flowers.Length + " (spots " + spots.Length + "), coils " + coils.Length + ", hanging tentacles " + hanging.Length +
            " (hosts " + hosts.Length + "), goo " + goo + ", spider " + (spider != null));
    }

    // ---------------- The spring branch (2026-12-05) ----------------

    // Adds (or rebuilds) only the "Spring ..." stones and their creatures in the existing group; the rest stays as it is.
    private static void Spring(Scene scene, List<string> log)
    {
        SkyIslands islands = Islands();
        Transform group = Group(scene);
        if (islands == null || group == null) { log.Add("no SkyIslands or no climb group: run build"); return; }
        rng = new System.Random(51205);
        Layout();
        Transform stones = group.Find("Stones"), marks = group.Find("Landmarks"), life = group.Find("Creatures");
        int made = 0;
        foreach (Piece p in pieces)
        {
            Transform old = stones.Find("Sky Climb — " + p.name);
            if (!p.name.StartsWith("Spring")) { if (old != null) p.go = old.gameObject; continue; }
            if (old != null) Object.DestroyImmediate(old.gameObject);
            AssetDatabase.DeleteAsset(MeshFolder + "/" + p.name + ".asset");
            p.go = Stone(stones, p, islands);
            made++;
        }
        Transform horns = marks.Find("Horns — Spring");
        if (horns != null) Object.DestroyImmediate(horns.gameObject);
        AssetDatabase.DeleteAsset(MeshFolder + "/Horns Spring.asset");
        Horns(marks, Get("Spring"), 3, 7f, AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/SkyIslandQuartz.mat"), islands);
        SpringCreatures(islands, life, log);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        log.Add("spring stones " + made);
    }

    private static void SpringCreatures(SkyIslands islands, Transform life, List<string> log)
    {
        // Two of the switched-off bubble flowers: one on Spring b facing the brow, one on the spring stone beside the
        // pool, whose bubbles the rising fall catches.
        var guide = islands.GetComponentInChildren<SkyIslandBubbleGuide>(true);
        var flowers = islands.GetComponentsInChildren<BubbleFlower>(true);
        var free = flowers.Where(f => f.name.StartsWith("Bubble Flower — Spring") || !f.gameObject.activeSelf).OrderByDescending(f => f.name.StartsWith("Bubble Flower — Spring")).ToList();
        Vector3 pool = RegionWater.FallSpring;
        var spots = new (string name, Vector3 at, Vector3 target)[]
        {
            ("Spring b", On("Spring b", Angle("Spring b", "Spring brow"), 0.45f), Vector3.Lerp(Get("Spring b").top, Get("Spring brow").top, 0.5f) + Vector3.up * 2f),
            ("Spring", On("Spring", Angle("Spring", "Spring brow"), 0.5f), pool + Vector3.up * 3f),
        };
        for (int i = 0; i < spots.Length && i < free.Count; i++)
        {
            BubbleFlower f = free[i];
            f.gameObject.SetActive(true);
            f.name = "Bubble Flower — " + spots[i].name;
            f.transform.position = spots[i].at;
            if (guide != null)
            {
                guide.lanes.RemoveAll(l => l.flower == f);
                guide.lanes.Add(new SkyIslandBubbleGuide.Lane { flower = f, target = spots[i].target });
            }
            EditorUtility.SetDirty(f.gameObject);
            EditorUtility.SetDirty(f.transform);
        }
        if (guide != null) EditorUtility.SetDirty(guide);

        // A tentacle under the hook over the gap; Shard hook had none (only six tentacles were in the scene).
        var hanging = Object.FindObjectsByType<WorldMapHangingTentacle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        WorldMapHangingTentacle model = hanging.FirstOrDefault(h => h.gameObject.activeSelf);
        int tentacles = 0;
        foreach (string host in new[] { "Spring hook", "Shard hook" })
        {
            Piece h = Get(host);
            if (h.go == null || model == null) continue;
            string name = "Hanging tentacle — " + host;
            WorldMapHangingTentacle t = hanging.FirstOrDefault(x => x.name == name);
            if (t == null)
            {
                t = Object.Instantiate(model, model.transform.parent);
                t.name = name;
            }
            t.gameObject.SetActive(true);
            t.Stone = h.go.transform;
            t.transform.position = h.top + Vector3.down * (h.depth + 1.35f);
            EditorUtility.SetDirty(t);
            EditorUtility.SetDirty(t.transform);
            tentacles++;
        }

        // Goo for the bare brow, at the start of the branch.
        int goo = 0;
        if (life != null && life.Find("Sky climb goo — Spring a") == null
            && Place("Assets/Prefabs/Creatures/Traversal/GooCreature.prefab", life, On("Spring a", 1f, 0.4f) + Vector3.up * 0.4f, "Sky climb goo — Spring a") != null) goo++;
        log.Add("spring: flowers " + Mathf.Min(spots.Length, free.Count) + ", tentacles " + tentacles + ", new goo " + goo);
    }

    private static float Angle(string from, string toward)
    {
        Vector3 d = Get(toward).top - Get(from).top;
        return Mathf.Atan2(d.z, d.x);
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
