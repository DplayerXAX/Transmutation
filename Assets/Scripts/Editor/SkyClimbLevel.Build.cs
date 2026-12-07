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
        if (!File.Exists(before) && scene.path.EndsWith("Scene_World.unity"))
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
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(MeshFolder).Replace((char)92, '/'), Path.GetFileName(MeshFolder));
        foreach (string f in Directory.GetFiles(MeshFolder, "*.asset")) AssetDatabase.DeleteAsset(f.Replace((char)92, '/'));

        Layout();
        var group = new GameObject(GroupName).transform;
        SceneManager.MoveGameObjectToScene(group.gameObject, scene);
        group.SetParent(islands.transform.parent, true);
        Transform stones = Child(group, "Stones"), marks = Child(group, "Landmarks"), water = Child(group, "Water"), life = Child(group, "Creatures"), far = Child(group, "Outlying stones");

        foreach (Piece p in pieces) p.go = Stone(stones, p, islands);

        // Outlying stones: a few placed by hand (layout 2; the 18 scattered ones made the sky look untidy from the
        // ground), kept well clear of the route so they are no shortcut for feet.
        int decoys = 0;
        var ic = new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z);
        var placed = new List<Piece>(pieces);
        var outlying = new (Vector3 at, float r)[]
        {
            (new Vector3(-6f, 56f, -55f), 5.5f),     // beyond the dome, high: the first curve of the route points at it
            (new Vector3(-84f, 42f, -30f), 6.5f),    // low and wide under the spire's far side
            (new Vector3(-95f, 68f, 24f), 3f),       // west of the Spring
            (new Vector3(-110f, 91f, 64f), 4f),      // outside the rim arc
        };
        foreach ((Vector3 at, float r) in outlying)
        {
            if (WorldMapBuild.IslandRadial(at.x - ic.x, at.z - ic.y) < WorldMapTerrain.IslandRadius + 8f
                || at.y < WorldMapTerrain.Height(at.x, at.z) + 22f || placed.Any(q => Vector3.Distance(q.top, at) < q.r + r + 17f))
            {
                log.Add("outlying stone at " + at + " left out (too close to the island, the ground or the route)");
                continue;
            }
            var p = new Piece { name = "Outlying " + decoys, kind = Kind.Step, top = at, r = r, depth = r * R(1.6f, 2.4f) };
            p.go = Stone(far, p, islands);
            placed.Add(p); decoys++;
        }

        // Landmarks: each rest carries a cluster of leaning quartz horns, one more and taller the higher it is.
        // Rest 3's stand on its east side (the last ledge is on the south-east at 308 degrees, the slide leaves north); the Spring's on its west.
        var quartz = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/SkyIslandQuartz.mat");
        string[] rests = { "Start", "Rest 1", "Rest 2", "Rest 3", "Rest 4" };
        for (int i = 0; i < rests.Length; i++) Horns(marks, Get(rests[i]), 2 + i, 5f + i * 1.5f, quartz, islands, rests[i] == "Rest 3" ? 25f : (float?)null);

        Horns(marks, Get("Spring"), 3, 7f, quartz, islands, 170f);
        Water(water);
        Creatures(islands, life, log);
        Mushrooms(life, log);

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

    // facing: where on the stone the cluster stands (degrees from +x); none = beside the way to the next stone.
    private static void Horns(Transform parent, Piece rest, int count, float height, Material quartz, SkyIslands islands, float? facing = null)
    {
        Transform root = Child(parent, "Horns — " + rest.name);
        root.position = rest.top;
        root.gameObject.layer = 7;
        var v = new List<Vector3>();
        var t = new List<int>();
        // Beside the way through, not on it.
        Piece next = pieces.FirstOrDefault(q => q.from == rest.name);
        Vector3 way = next != null ? next.top - rest.top : Vector3.forward;
        float baseAngle = (facing.HasValue ? facing.Value * Mathf.Deg2Rad : Mathf.Atan2(way.z, way.x) + Mathf.PI * 0.5f) - (count - 1) * 0.21f;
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
        // The sink stream, the first water of the climb: a stream to ride (WaterRide) that pours off Rest 2's top and
        // carries the player down a bowed chute into the bowl (owner, 2026-12-07: the first water met must carry you
        // along; two floating drops did not). It bows to the south-west, away from the waterway's strands.
        Vector3 down = SinkEnd - SinkHead;
        down.y = 0f;
        down.Normalize();
        Vector3 bow = Vector3.Cross(down, Vector3.up);   // south-west of the straight line
        Stream(parent, "Sink stream (Rest 2 to the Sink bowl)", 0.45f, 6f, new[] { SinkHead, SinkHead + down * 4f + Vector3.down * 0.5f,
            Vector3.Lerp(SinkHead, SinkEnd, 0.5f) + bow * 2.5f + Vector3.down * 1f, SinkEnd - down * 5f + Vector3.up * 0.6f, SinkEnd });

        // The slide: a thin stream to ride from Rest 3's top, sagging over the catch shelf, to the Spring
        // stone's south rim. It ends over the stone, not in the pool: the Sky Fall takes whoever is in the pool.
        Vector3 flat = SlideEnd - SlideHead;
        flat.y = 0f;
        flat.Normalize();
        Stream(parent, "Water slide (Rest 3 to the Spring)", 0.4f, 5f, new[] { SlideHead, SlideHead + flat * 4.5f + Vector3.down * 0.3f,
            Vector3.Lerp(SlideHead, SlideEnd, 0.5f) + Vector3.down * 3.1f, SlideEnd - flat * 5f + Vector3.down * 0.5f, SlideEnd });

        // The ground waterway, on the Sink bowl where the first stream sets the player down: only its settings are
        // saved; it builds its water in Play once the player has been there.
        SpringWaterway way = Child(parent, "Ground waterway (opens at the Sink bowl)").gameObject.AddComponent<SpringWaterway>();
        way.transform.position = Get("Sink bowl").top;
        way.foot = WaterwayFoot; way.setDown = WaterwaySetDown; way.mouth = WaterwayMouth;
    }

    // A thin stream the player rides along its line (world points), from the first to the last.
    private static WaterBody Stream(Transform parent, string name, float radius, float flow, Vector3[] line)
    {
        WaterBody stream = Child(parent, name).gameObject.AddComponent<WaterBody>();
        stream.transform.position = line[0];
        stream.shape = WaterBody.Shape.Column;
        stream.points = line.Select(p => p - line[0]).ToList();
        stream.columnRadius = radius; stream.flowSpeed = flow; stream.gravityMode = WaterBody.GravityMode.None;
        stream.clarity = 0.75f; stream.tintDepth = 4f;
        return stream;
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

    private static (string stone, Vector3 at, Vector3 target) Toward(string stone, string toward, float share = 0.45f)
    {
        Piece s = Get(stone);
        Vector3 a = s.top, b = Get(toward).top, dir = b - a;
        dir.y = 0f;
        return (stone, a + dir.normalized * s.r * share + Vector3.up * 0.12f, Vector3.Lerp(a, b, 0.5f));
    }

    // A crossing that passes beside a tower: the bubbles hang clear of its wall (4.5 m out), a little past half way.
    private static (string stone, Vector3 at, Vector3 target) Beside(string stone, string toward, string tower)
    {
        var lane = Toward(stone, toward);
        Piece t = Get(tower);
        Vector3 hang = Vector3.Lerp(Get(stone).top, Get(toward).top, 0.55f);
        Vector3 off = hang - t.top;
        off.y = 0f;
        float keep = t.r + 4.5f;
        if (off.magnitude < keep) hang += off.normalized * (keep - off.magnitude);
        return (lane.stone, lane.at, hang);
    }

    // ---------------- Mushrooms (2026-12-07) ----------------

    // The later climb's mushroom pieces, all the Mushroom Tree prefab (Creatures/README):
    //   - a bounce cap on Rim a and on Rim e: a small static tree with a coral cap on the side of the next stone,
    //     which is too high to jump (Rim b 5 m up, Rim f 4.4 m up). Stepping on the cap throws about 8 m high.
    //   - a nursery tree on Rest 4: small, grown, solid plum cap, not static, so it makes essence and in time drops
    //     Bounce Shrooms to carry along the rim (the same piece as the mushroom basin's gate trees).
    private static void Mushrooms(Transform life, List<string> log)
    {
        int caps = 0;
        foreach ((string on, string to) in new[] { ("Rim a", "Rim b"), ("Rim e", "Rim f") })
        {
            Vector3 at = Toward(on, to, 0.55f).at;
            at.y = Get(on).top.y - 0.05f;
            if (Shroom(life, "Sky climb bounce cap — " + on, at, 1.2f, 1.3f, true, true)) caps++;
        }
        // At 40 degrees: clear of the horns (169 to 289), the way to Rim a and the coil (about 138), and the goo (190).
        Vector3 nurse = On("Rest 4", 40f * Mathf.Deg2Rad, 0.62f) + Vector3.down * 0.2f;
        bool nursery = Shroom(life, "Sky climb mushroom nursery — Rest 4", nurse, 1.7f, 1.3f, false, false);
        log.Add("bounce caps " + caps + ", nursery tree " + nursery);
    }

    private static bool Shroom(Transform parent, string name, Vector3 at, float height, float capRadius, bool bouncy, bool scenery)
    {
        GameObject go = Place("Assets/Prefabs/Creatures/MushroomTree.prefab", parent, at, name);
        if (go == null) return false;
        if (!go.TryGetComponent(out MushroomTree tree)) { Object.DestroyImmediate(go); return false; }
        // A turn of its own, without drawing from the stones' random numbers.
        go.transform.rotation = Quaternion.Euler(0f, Mathf.Abs(name.GetHashCode() % 360), 0f);
        var so = new SerializedObject(tree);
        so.FindProperty("isStatic").boolValue = scenery;
        so.ApplyModifiedPropertiesWithoutUndo();
        tree.Configure(height, capRadius, bouncy, 1f);
        EditorUtility.SetDirty(tree);
        return true;
    }

    private static void Creatures(SkyIslands islands, Transform life, List<string> log)
    {
        // Bubble flowers: the existing ones, on the near side of each crossing (their bubbles drift out over the gap)
        // and on each catch shelf (back up to the stone that was missed). The Spring's feeds the Sky Fall.
        var flowers = islands.GetComponentsInChildren<BubbleFlower>(true).ToList();
        var guide = islands.GetComponentInChildren<SkyIslandBubbleGuide>(true);
        var spots = new (string stone, Vector3 at, Vector3 target)[]
        {
            // None on Rest 2: the sink stream carries the player across there. Two on the upper spire (2026-12-07):
            // ledge 3 > 4 and ledge 5 > 6 are bubble crossings beside the Rest 3 tower.
            Toward("Rest 1", "Dome perch"), Toward("Fork", "Dome catch"), Toward("Sink catch", "Sink bowl"),
            Beside("Spire ledge 3", "Spire ledge 4", "Rest 3"), Beside("Spire ledge 5", "Spire ledge 6", "Rest 3"),
            Toward("Slide catch", "Spring"), Toward("Rim c", "Rim d"), Toward("Rim catch", "Rim c"),
            ("Spring", On("Spring", 60f * Mathf.Deg2Rad, 0.7f), RegionWater.FallSpring + Vector3.up * 3f),
        };
        var flowerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Creatures/Bubbles/BubbleFlower.prefab");
        while (flowers.Count > 0 && flowers.Count < spots.Length && flowerPrefab != null)
        {
            var made = (GameObject)PrefabUtility.InstantiatePrefab(flowerPrefab, flowers[0].transform.parent);
            BubbleFlower flower = made.GetComponent<BubbleFlower>();
            if (flower == null) { Object.DestroyImmediate(made); break; }
            flowers.Add(flower);
        }
        if (guide != null) guide.lanes.Clear();
        for (int i = 0; i < flowers.Count; i++)
        {
            bool used = i < spots.Length;
            flowers[i].gameObject.SetActive(used);
            EditorUtility.SetDirty(flowers[i].gameObject);
            if (!used) continue;
            flowers[i].name = "Bubble Flower — " + spots[i].stone;
            flowers[i].transform.position = spots[i].at;
            if (guide != null) guide.lanes.Add(new SkyIslandBubbleGuide.Lane { flower = flowers[i], target = spots[i].target });
            EditorUtility.SetDirty(flowers[i].transform);
        }
        if (guide != null) EditorUtility.SetDirty(guide);

        // Rewind coils, one per rest; the spare by the Spring's pool.
        var coils = Object.FindObjectsByType<RewindCoil>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.name.StartsWith("Rewind Coil (Sky Stone")).OrderBy(c => c.name).ToArray();
        string[] rests = { "Start", "Rest 1", "Rest 2", "Rest 3", "Rest 4" };
        for (int i = 0; i < coils.Length; i++)
        {
            coils[i].transform.position = (i < rests.Length ? On(rests[i], 2.4f, 0.3f) : On("Spring", 100f * Mathf.Deg2Rad, 0.5f)) + Vector3.up * 0.4f;
            EditorUtility.SetDirty(coils[i].transform);
        }

        // Tentacles hang under stones they can be taken from: before the dome, and under the hook over each later gate.
        // Only the climb's own ("Hanging tentacle ..."): other places hang tentacles too (the ruins' hearth lintel).
        var hanging = Object.FindObjectsByType<WorldMapHangingTentacle>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(h => h.name.StartsWith("Hanging tentacle")).OrderBy(h => h.name).ToArray();
        string[] hosts = { "Outer b", "Dome launch", "Dome perch", "Slide hook", "Rim hook" };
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

        // Goo before each bare wall (two in the bowl, for the spire's face); one spider on the rim arc before its gate.
        // The bowl's two stand on its west side (170 and 215 degrees), clear of the step to the spire and of the waterway's set-down and mouth.
        int goo = 0;
        foreach (string s in new[] { "Fork", "Rest 1", "Rest 1", "Rest 2", "Sink bowl", "Sink bowl", "Rest 3", "Rest 4" })
        {
            float angle = s == "Sink bowl" ? (goo == 4 ? 170f : 215f) * Mathf.Deg2Rad : 4f + goo * 0.8f;
            if (Place("Assets/Prefabs/Creatures/Traversal/GooCreature.prefab", life, On(s, angle, 0.55f) + Vector3.up * 0.4f, "Sky climb goo — " + s) != null) goo++;
        }
        // On Rim c since 2026-12-07 (it was over Rim b, which is now where the bounce from Rim a comes down).
        GameObject spider = Place("Assets/Prefabs/Creatures/Spiders/SkySpider.prefab", life, Get("Rim c").top + Vector3.up * 2.6f, "Sky climb spider");
        if (spider != null && spider.TryGetComponent(out SkySpider sky))
        {
            var so = new SerializedObject(sky);
            so.FindProperty("webScale").floatValue = 0.6f;   // the den web stays small: the crossing is the player's to spin
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        log.Add("flowers " + flowers.Count + " (spots " + spots.Length + "), coils " + coils.Length + ", hanging tentacles " + hanging.Length +
            " (hosts " + hosts.Length + "), goo " + goo + ", spider " + (spider != null));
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
