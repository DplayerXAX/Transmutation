using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Maze feel on the basin floor (Daniel 2026-12-05: denser fungal colonies, every place a little intricate, like
/// exploring a maze). Three wobbling rings of rock ridges round the crown, broken by gaps, with short spurs that make
/// dead-end nooks; ridges are 4.5-6.5 m high (over a plain jump, under an essence jump), some ends ramp down so their
/// tops are a second, higher path. Dense mushroom colonies grow along every ridge. Nothing is placed where marcus's
/// caps and pads, the creatures, the lake or the climb feet are. Command `maze` (rebuilds the child group "Maze"),
/// `paths` (flood fill from the floor: which key places a walking player can still reach).
/// </summary>
public static partial class WorldBasinLevel
{
    private const string MazeName = "Maze ridges and colonies";
    private const float FloorTopY = -30f; // the floor is below this; the wall rises above it
    /// <summary>Colony density (Daniel 2026-12-05: twice as dense as the first pass) and mushroom size.</summary>
    private const float Density = 2f, SizeScale = 1f;

    /// <summary>Hard = a gameplay piece, key place or route (ridges keep off); soft = a decor stem (ridges may grow round it).</summary>
    private struct Clear { public Vector2 p; public float r; public bool hard; public Clear(Vector2 p, float r, bool hard = true) { this.p = p; this.r = r; this.hard = hard; } }

    /// <summary>Key places a walking player must reach from the floor (and the climbs start from).</summary>
    private static readonly (string name, Vector2 p)[] KeyPlaces =
    {
        ("north climb foot", new Vector2(128f, 92f)), ("east stair foot", new Vector2(178f, 9f)),
        ("lake recycle", new Vector2(90f, 23f)), ("hub nursery", new Vector2(137f, 13f)),
        ("crown spiral start", new Vector2(113.8f, 49f)), ("west slope foot", new Vector2(72f, 30f)),
        ("south arrival foot", new Vector2(125f, -10f)), ("young tree 1", new Vector2(117f, -2f)),
        ("young tree 2", new Vector2(145f, -6f)), ("young tree 3", new Vector2(91f, 74f)), ("young tree 4", new Vector2(155f, 72f)),
        ("west pad", new Vector2(103f, 68f)), ("east pad", new Vector2(164.5f, 35f)),
    };

    private static Material stemMat, capPale, coreMat;

    private static void Maze(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        if (world == null) return;
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        Transform group = all.FirstOrDefault(t => t.name == GroupName);
        if (group == null) { log.Add("build first"); return; }
        Transform old = group.Find(MazeName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        foreach (string f in System.IO.Directory.GetFiles(MeshFolder, "Maze_*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        // Each build's merged meshes carry a build stamp, so a scene saved from an older build never draws a newer
        // build's meshes under the same GUID.
        BuildStamp = System.DateTime.Now.ToString("MMddHHmm");
        Physics.SyncTransforms();

        cap = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Cap.mat");
        capPale = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_CapPale.mat");
        stemMat = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Stem.mat");
        coreMat = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Core.mat");
        rockMat = new SerializedObject(world).FindProperty("surfaceMaterial").objectReferenceValue as Material;
        var hood = new[] { "AlienHoodA", "AlienHoodB", "AlienTerraceA", "AlienTerraceB" }
            .Select(n => AssetDatabase.LoadAssetAtPath<Mesh>(AlienFolder + n + ".asset")).Where(m => m != null).ToArray();

        var maze = new GameObject(MazeName).transform;
        maze.SetParent(group, false);
        List<Clear> clears = Clears(all, log);
        var rng = new System.Random(23);

        // ---- Ridges: three rings, gaps, spurs ----
        var runs = new List<List<Vector2>>();
        int whyGap = 0, whyBlocked = 0, whyFloor = 0;
        float[] radii = { 25f, 38f, 50f };
        for (int ring = 0; ring < radii.Length; ring++)
        {
            float s1 = (float)rng.NextDouble() * 6.28f, s2 = (float)rng.NextDouble() * 6.28f;
            // Chosen gaps (arc metres wide) so every ring can be passed in several places.
            int gapCount = 3 + ring;
            var gaps = Enumerable.Range(0, gapCount).Select(i => (i + 0.2f + 0.6f * (float)rng.NextDouble()) / gapCount * 360f).ToList();
            float gapHalf = 4.5f / (radii[ring] * Mathf.Deg2Rad); // about 9 m of arc
            var run = new List<Vector2>();
            for (float a = 0f; a < 360f; a += 1.2f)
            {
                float r = radii[ring] + 3.2f * Mathf.Sin(a * Mathf.Deg2Rad * 3f + s1) + 2f * Mathf.Sin(a * Mathf.Deg2Rad * 7f + s2);
                Vector2 p = Polar(a, r);
                bool gapHere = gaps.Any(g => Mathf.Abs(Mathf.DeltaAngle(a, g)) < gapHalf), blocked = Blocked(p, clears, 1.8f, true), floor = FloorAt(p);
                if (gapHere) whyGap++; else if (blocked) whyBlocked++; else if (!floor) whyFloor++;
                bool open = gapHere || blocked || !floor;
                if (open) { if (run.Count > 0) runs.Add(run); run = new List<Vector2>(); }
                else run.Add(p);
            }
            if (run.Count > 0) runs.Add(run);
        }
        log.Add($"ring samples open: gap {whyGap}, blocked {whyBlocked}, not floor {whyFloor}");
        if (TerrainY(Centre + new Vector2(20f, 0f), out float ty, out Vector3 tn)) log.Add($"terrain at r20 east: {ty:0.0} n {tn.y:0.00}");
        // Spurs: short radial ridges off the rings (inward or outward), ending in nooks.
        var spurs = new List<List<Vector2>>();
        foreach (var run in runs.ToList())
        {
            if (Length(run) < 14f) continue;
            for (float along = 6f; along < Length(run) - 6f; along += 16f + (float)rng.NextDouble() * 10f)
            {
                Vector2 at = PointAt(run, along), tangent = (PointAt(run, along + 1f) - at).normalized;
                Vector2 dir = new Vector2(-tangent.y, tangent.x) * (rng.Next(2) == 0 ? 1f : -1f);
                float len = 5f + (float)rng.NextDouble() * 3.5f, bend = ((float)rng.NextDouble() - 0.5f) * 0.6f;
                var spur = new List<Vector2>();
                bool ok = true;
                for (float d = 0f; d <= len && ok; d += 1f)
                {
                    Vector2 p = at + dir * d + new Vector2(-dir.y, dir.x) * bend * d * d * 0.15f;
                    ok = !Blocked(p, clears, 1.8f, true) && FloorAt(p);
                    if (ok) spur.Add(p);
                }
                if (spur.Count >= 5) spurs.Add(spur);
            }
        }
        runs = runs.Where(r => Length(r) >= 8f).ToList();
        int ridges = 0;
        var tops = new List<(List<Vector2> line, float height)>();
        foreach (var line in runs.Concat(spurs))
        {
            float h = 4.5f + (float)rng.NextDouble() * 2f, w = 3f + (float)rng.NextDouble() * 1.5f;
            bool rampStart = rng.Next(3) == 0, rampEnd = rng.Next(3) == 0;
            if (spurs.Contains(line)) { h = 4.5f + (float)rng.NextDouble() * 0.8f; rampStart = false; rampEnd = false; }
            Ridge(maze, "Ridge " + (++ridges), line, h, w, rampStart, rampEnd, rng);
            tops.Add((line, h));
        }
        log.Add($"ridges {ridges} ({runs.Count} ring runs, {spurs.Count} spurs), total {runs.Concat(spurs).Sum(Length):0} m");

        // ---- Colonies along the ridges and in the open ----
        var colonies = new GameObject("Colonies").transform;
        colonies.SetParent(maze, false);
        int caps = Colonies(colonies, tops, clears, hood, rng);
        log.Add($"giant canopy mushrooms {giantCount}");
        log.Add("colony mushrooms " + caps + ", medium cap objects " + colonies.GetComponentsInChildren<MeshFilter>().Count(f => f.name == "Colony cap"));
        EditorSceneManagerMarkDirty(scene);
    }

    // ---------------- Keep clear ----------------

    private static List<Clear> Clears(List<Transform> all, List<string> log)
    {
        var list = new List<Clear>();
        // Every collider of the basin's gameplay pieces and creatures (marcus's caps, pads, heroes' stems...).
        foreach (Transform t in all)
        {
            if (t == null || t.IsChildOf(world.transform)) continue;
            var c = t.GetComponent<Collider>();
            if (c == null || !c.enabled || !t.gameObject.activeInHierarchy || c.isTrigger) continue;
            Bounds b = c.bounds;
            Vector2 p = new Vector2(b.center.x, b.center.z);
            // Only what reaches down to ridge height (caps high up on their stems do not block a ridge under them).
            if ((p - Centre).magnitude > 66f || b.min.y > -29f || b.max.y < -45f) continue;
            float r = Mathf.Max(b.extents.x, b.extents.z);
            if (r > 30f) continue; // the terrain-sized things
            // marcus's gameplay pieces get room round them; decor stems only their own footprint.
            bool gameplay = t.GetComponentsInParent<Transform>(true).Any(a => a.name == GroupName || a.name.StartsWith("Crown") || a.name.StartsWith("East")
                || a.name.StartsWith("West") || a.name.StartsWith("Bog") || a.name.StartsWith("Carryable") || a.name.StartsWith("Young"));
            list.Add(new Clear(p, r + (gameplay ? 2.5f : 0.4f), gameplay));
        }
        foreach (Creature cr in Object.FindObjectsByType<Creature>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector2 p = new Vector2(cr.transform.position.x, cr.transform.position.z);
            if ((p - Centre).magnitude < 66f) list.Add(new Clear(p, 5f));
        }
        foreach (var k in KeyPlaces) list.Add(new Clear(k.p, 6f));
        list.Add(new Clear(new Vector2(103f, 28f), 16f)); // lake
        list.Add(new Clear(new Vector2(130f, 96f), 10f)); // under the terrace (a tree is planted here)
        list.Add(new Clear(new Vector2(180f, 8f), 9f));   // east stair foot
        list.Add(new Clear(new Vector2(70f, 30f), 9f));   // west way down
        log.Add("keep-clear areas " + list.Count);
        return list;
    }

    private static bool Blocked(Vector2 p, List<Clear> clears, float pad, bool hardOnly = false) =>
        clears.Any(c => (!hardOnly || c.hard) && (c.p - p).sqrMagnitude < (c.r + pad) * (c.r + pad));

    /// <summary>Basin floor (not the wall, not the lake hollow).</summary>
    private static bool FloorAt(Vector2 p)
    {
        if (!TerrainY(p, out float y, out Vector3 n)) return false;
        return y < FloorTopY && y > -41f && n.y > 0.8f;
    }

    private static bool TerrainY(Vector2 p, out float y, out Vector3 normal)
    {
        RaycastHit h = Physics.RaycastAll(new Vector3(p.x, 30f, p.y), Vector3.down, 100f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore)
            .Where(r => r.collider.transform.IsChildOf(world.transform)).OrderBy(r => r.distance).FirstOrDefault();
        y = h.point.y; normal = h.normal;
        return h.collider != null;
    }

    private static float Length(List<Vector2> line)
    {
        float l = 0f;
        for (int i = 1; i < line.Count; i++) l += Vector2.Distance(line[i - 1], line[i]);
        return l;
    }

    private static Vector2 PointAt(List<Vector2> line, float along)
    {
        for (int i = 1; i < line.Count; i++)
        {
            float d = Vector2.Distance(line[i - 1], line[i]);
            if (along <= d) return Vector2.Lerp(line[i - 1], line[i], d > 0f ? along / d : 0f);
            along -= d;
        }
        return line[line.Count - 1];
    }

    // ---------------- Ridge mesh ----------------

    /// <summary>
    /// A rounded rock ridge swept along a line, sunk 1.5 m into the ground, its top following the ground plus h.
    /// Steep sides (not walkable); ramp ends taper over 9 m (about 30 degrees), other ends over 2.5 m.
    /// </summary>
    private static void Ridge(Transform parent, string name, List<Vector2> line, float h, float w, bool rampStart, bool rampEnd, System.Random rng)
    {
        // Resample at 1 m.
        float total = Length(line);
        var pts = new List<Vector2>();
        for (float d = 0f; d <= total; d += 1f) pts.Add(PointAt(line, d));
        if (pts.Count < 3) return;
        const int Across = 11;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float seed = (float)rng.NextDouble() * 100f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 p = pts[i], t = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
            Vector2 side = new Vector2(-t.y, t.x);
            float d = i, toEnd = pts.Count - 1 - i;
            float endA = rampStart ? 9f : 3.5f, endB = rampEnd ? 9f : 3.5f;
            // Ramp ends slope evenly; the others round off like a dome.
            float taperA = rampStart ? Mathf.SmoothStep(0f, 1f, d / endA) : Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(1f - Mathf.Clamp01(d / endA), 2f)));
            float taperB = rampEnd ? Mathf.SmoothStep(0f, 1f, toEnd / endB) : Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(1f - Mathf.Clamp01(toEnd / endB), 2f)));
            float hh = h * Mathf.Min(taperA, taperB) * (1f + 0.12f * (Mathf.PerlinNoise(seed, d * 0.15f) - 0.5f));
            float ww = w * (0.85f + 0.3f * Mathf.PerlinNoise(seed + 7f, d * 0.2f)) * Mathf.Lerp(0.35f, 1f, Mathf.Min(taperA, taperB));
            TerrainY(p, out float ground, out _);
            for (int k = 0; k < Across; k++)
            {
                float s = k / (Across - 1f) * 2f - 1f; // -1..1 across
                // Flat-ish top, steep sides, and the edge rows go 1.5 m into the ground.
                float profile = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(s), 3f)), 0.45f);
                float bulge = 1f + 0.18f * (Mathf.PerlinNoise(seed + s * 3f, d * 0.3f) - 0.5f);
                Vector2 q = p + side * s * ww * 0.5f * bulge;
                TerrainY(q, out float gq, out _);
                float y = (k == 0 || k == Across - 1) ? gq - 1.5f : Mathf.Max(ground, gq) + hh * profile - 0.2f;
                v.Add(new Vector3(q.x, y, q.y));
                uv.Add(new Vector2(s * 0.5f + 0.5f, d / 8f));
            }
            if (i > 0)
                for (int k = 0; k < Across - 1; k++)
                {
                    int a = (i - 1) * Across + k, b = i * Across + k;
                    tri.Add(a); tri.Add(a + 1); tri.Add(b); tri.Add(a + 1); tri.Add(b + 1); tri.Add(b);
                }
        }
        Vector3 origin = v[v.Count / 2];
        for (int i = 0; i < v.Count; i++) v[i] -= origin;
        var mesh = new Mesh { name = "Maze_" + BuildStamp + "_" + Safe(name), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        // The sweep can wind either way; make the faces point up.
        mesh.RecalculateNormals();
        if (mesh.normals.Count(n => n.y > 0f) < v.Count / 2) { tri.Reverse(); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); }
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/" + mesh.name + ".asset");
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        go.transform.SetParent(parent, false);
        go.transform.position = origin;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
        go.GetComponent<MeshCollider>().sharedMesh = mesh;
        go.layer = world.TerrainLayer; // hands, decor and creatures treat it as ground and wall
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    // ---------------- Colonies ----------------

    private sealed class Pile { public readonly List<CombineInstance> parts = new List<CombineInstance>(); }

    /// <summary>
    /// Mushroom colonies: medium hoods/terraces (own objects so the cap pattern keeps its scale), small pale caps and
    /// stems merged per ridge, glowing beads. Along both sides and the top of every ridge, plus clumps in the open.
    /// </summary>
    private static int giantCount;
    private static string BuildStamp = "0";

    private static int Colonies(Transform parent, List<(List<Vector2> line, float height)> ridges, List<Clear> clears, Mesh[] capMeshes, System.Random rng)
    {
        float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        int count = 0, batchIndex = 0;
        var stems = new Pile(); var small = new Pile(); var beads = new Pile();
        Mesh bead = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        Mesh smallCap = LensCap();
        void Flush(Transform under)
        {
            batchIndex++;
            Merge(under, "Stems " + batchIndex, stems, stemMat);
            Merge(under, "Small caps " + batchIndex, small, capPale);
            Merge(under, "Glow beads " + batchIndex, beads, coreMat);
        }
        void Shroom(Transform under, Vector3 foot, float height, float capR, Vector3 lean, bool medium)
        {
            Vector3 top = foot + Vector3.up * height + lean * height * 0.25f;
            // Daniel 2026-12-05: caps looked like they floated and the player fell through them. Stems are thicker now,
            // medium caps carry a convex collider, and tall stems a capsule.
            float stemR = Mathf.Max(0.06f, capR * 0.22f);
            stems.parts.Add(new CombineInstance { mesh = Stem(foot, top, stemR), transform = Matrix4x4.identity });
            if (medium && height > 3.5f)
            {
                var trunk = new GameObject("Stalk collider", typeof(CapsuleCollider));
                trunk.transform.SetParent(under, false);
                trunk.transform.SetPositionAndRotation((foot + top) * 0.5f, Quaternion.FromToRotation(Vector3.up, top - foot));
                var cc = trunk.GetComponent<CapsuleCollider>(); cc.radius = stemR; cc.height = (top - foot).magnitude;
            }
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, (Vector3.up + lean * 0.4f).normalized) * Quaternion.Euler(0f, R(0f, 360f), 0f);
            if (medium && capMeshes.Length > 0)
            {
                var go = new GameObject("Colony cap", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.transform.SetPositionAndRotation(top, tilt);
                go.transform.localScale = Vector3.one * capR;
                go.GetComponent<MeshFilter>().sharedMesh = capMeshes[rng.Next(capMeshes.Length)];
                go.GetComponent<MeshRenderer>().sharedMaterial = rng.Next(4) == 0 ? capPale : cap;
                go.AddComponent<MeshCollider>().convex = true;
                // Not batching-static: static batching bakes vertices to world space and the cap pattern is in object space.
            }
            else small.parts.Add(new CombineInstance { mesh = smallCap, transform = Matrix4x4.TRS(top, tilt, new Vector3(capR, capR * 0.8f, capR)) });
            if (rng.Next(3) == 0)
                beads.parts.Add(new CombineInstance { mesh = bead, transform = Matrix4x4.TRS(top - Vector3.up * capR * 0.35f, Quaternion.identity, Vector3.one * capR * 0.22f) });
            count++;
        }
        void Clump(Transform under, Vector2 at, float y, Vector3 outward, int n, float scale)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 q = at + new Vector2(R(-1f, 1f), R(-1f, 1f)) * 0.9f * scale;
                if (!TerrainOrRidge(new Vector3(q.x, y + 8f, q.y), out Vector3 foot)) continue;
                float hgt = R(0.35f, 1.6f) * scale * SizeScale, cr = hgt * R(0.35f, 0.6f);
                Shroom(under, foot - Vector3.up * 0.1f, hgt, cr, (outward + Random3(rng) * 0.4f).normalized * R(0.2f, 0.7f), cr > 0.95f * SizeScale);
            }
        }
        int ridgeIndex = 0;
        foreach (var (line, height) in ridges)
        {
            var under = new GameObject("Colony " + (++ridgeIndex)).transform;
            under.SetParent(parent, false);
            float total = Length(line);
            for (float d = 0.5f; d < total - 0.5f; d += R(0.8f, 1.4f) / Density)
            {
                Vector2 p = PointAt(line, d), t = (PointAt(line, d + 0.5f) - p).normalized, side = new Vector2(-t.y, t.x);
                TerrainY(p, out float g, out _);
                // Both feet of the ridge: clumps hug the rock and lean out of it (they stay within a metre of it).
                foreach (float sgn in new[] { -1f, 1f })
                {
                    Vector2 q = p + side * sgn * R(1.6f, 2.4f);
                    if (Blocked(q, clears, 0.5f)) continue;
                    Clump(under, q, g, new Vector3(side.x * sgn, 0.2f, side.y * sgn), rng.Next(3, 7), R(0.8f, 1.8f));
                }
                // On top: small pale caps and the occasional tall one (a second layer of canopy).
                Clump(under, p, g + height, Vector3.up, rng.Next(2, 5), R(0.5f, 1.0f));
                if (rng.Next(7) == 0 && TerrainOrRidge(new Vector3(p.x, g + height + 6f, p.y), out Vector3 crest))
                    Shroom(under, crest, R(5f, 9f), R(1.6f, 2.6f), Random3(rng) * 0.3f, true);
            }
            Flush(under);
        }
        // Open-floor clumps in wide places (away from routes and the keep-clear areas).
        var open = new GameObject("Open floor clumps").transform;
        open.SetParent(parent, false);
        for (int i = 0; i < (int)(160 * Density); i++)
        {
            Vector2 p = Polar(R(0f, 360f), R(10f, 56f));
            if (Blocked(p, clears, 1.5f) || !FloorAt(p) || !TerrainY(p, out float g, out _)) continue;
            if (Physics.CheckSphere(new Vector3(p.x, g + 1.5f, p.y), 2.5f, ~(1 << world.TerrainLayer), QueryTriggerInteraction.Ignore)) continue;
            Clump(open, p, g, Vector3.up, rng.Next(4, 9), R(0.9f, 2f));
        }
        Flush(open);

        // Outskirts (Daniel 2026-12-05: a bigger mushroom area that reaches out to its neighbours): up the walls and
        // over the rim, furthest to the west towards the flower field, thinning out with distance.
        var outer = new GameObject("Outskirts — colonies over the rim").transform;
        outer.SetParent(parent, false);
        int outerCount = 0;
        for (int i = 0; i < 900; i++)
        {
            float a = R(0f, 360f), westness = Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(a, 190f)) / 70f);
            float rMax = Mathf.Lerp(108f, 132f, westness), r = R(57f, rMax);
            if ((float)rng.NextDouble() > Mathf.Lerp(1f, 0.3f, (r - 57f) / (rMax - 57f))) continue;
            Vector2 p = Polar(a, r);
            if (p.x < 12f || p.y > 138f || Blocked(p, clears, 1.5f) || !TerrainY(p, out float g, out Vector3 n) || n.y < 0.55f) continue;
            if (Physics.CheckSphere(new Vector3(p.x, g + 1.5f, p.y), 3f, ~(1 << world.TerrainLayer), QueryTriggerInteraction.Ignore)) continue;
            Clump(outer, p, g, new Vector3(n.x, 0.3f, n.z), rng.Next(3, 8), R(0.9f, 2f));
            if (rng.Next(5) == 0) Shroom(outer, new Vector3(p.x, g - 0.2f, p.y), R(7f, 14f), R(2.2f, 3.6f), new Vector3(n.x, 0f, n.z) * 0.4f, true);
            outerCount++;
            if (outerCount % 60 == 0) Flush(outer);
        }
        Flush(outer);

        // Giant canopy (Daniel 2026-12-05: the mushrooms felt too short for a big world): 14-30 m mushrooms with solid
        // stalks over the floor and the outskirts; caps are landable (convex colliders), stalks keep off the hard clears.
        var giants = new GameObject("Giant canopy").transform;
        giants.SetParent(parent, false);
        var giantStalks = new Pile();
        var placed = new List<Vector2>();
        int insideCount = 0;
        for (int i = 0; i < 3000 && placed.Count < 50; i++)
        {
            bool inside = i % 2 == 0;
            if (inside && insideCount >= 22) continue;
            Vector2 p = Polar(R(0f, 360f), inside ? R(14f, 54f) : R(60f, 118f));
            if (p.x < 12f || p.y > 138f || placed.Any(o => (o - p).magnitude < 14f) || Blocked(p, clears, inside ? 2.5f : 4f)) continue;
            if (!TerrainY(p, out float g, out Vector3 n) || n.y < 0.7f) continue;
            if (Physics.CheckSphere(new Vector3(p.x, g + 2.5f, p.y), 2f, ~(1 << world.TerrainLayer), QueryTriggerInteraction.Ignore)) continue;
            if (inside) insideCount++;
            float height = inside ? R(16f, 30f) : R(14f, 26f), capR = height * R(0.24f, 0.34f), stalkR = 0.6f + capR * 0.13f;
            Vector3 foot = new Vector3(p.x, g - 0.4f, p.y), lean = Random3(rng) * 0.25f;
            Vector3 top = foot + Vector3.up * height + new Vector3(lean.x, 0f, lean.z) * height * 0.25f;
            giantStalks.parts.Add(new CombineInstance { mesh = Stem(foot, top, stalkR), transform = Matrix4x4.identity });
            var trunk = new GameObject("Giant stalk", typeof(CapsuleCollider));
            trunk.transform.SetParent(giants, false);
            trunk.transform.SetPositionAndRotation((foot + top) * 0.5f, Quaternion.FromToRotation(Vector3.up, top - foot));
            var col = trunk.GetComponent<CapsuleCollider>(); col.radius = stalkR; col.height = (top - foot).magnitude;
            trunk.layer = world.TerrainLayer;
            var go = new GameObject("Giant cap", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(giants, false);
            go.transform.SetPositionAndRotation(top, Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)));
            go.transform.localScale = Vector3.one * capR;
            go.GetComponent<MeshFilter>().sharedMesh = capMeshes[rng.Next(capMeshes.Length)];
            go.GetComponent<MeshRenderer>().sharedMaterial = rng.Next(3) == 0 ? capPale : cap;
            go.AddComponent<MeshCollider>().convex = true;
            // A ring of small caps and beads round the foot so the giants grow out of the colony.
            Clump(giants, p, g, Vector3.up, rng.Next(5, 9), R(1.2f, 2f));
            placed.Add(p);
        }
        Merge(giants, "Giant stalks", giantStalks, stemMat);
        Flush(giants);
        giantCount = placed.Count;
        return count;
    }

    private static Vector3 Random3(System.Random rng) =>
        new Vector3((float)rng.NextDouble() * 2f - 1f, 0f, (float)rng.NextDouble() * 2f - 1f);

    private static bool TerrainOrRidge(Vector3 from, out Vector3 foot)
    {
        foot = default;
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit h, 20f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore)) return false;
        foot = h.point;
        return true;
    }

    private static void Merge(Transform parent, string name, Pile batch, Material material)
    {
        if (batch.parts.Count == 0 || material == null) { batch.parts.Clear(); return; }
        var mesh = new Mesh { name = "Maze_" + BuildStamp + "_" + Safe(parent.name + " " + name), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(batch.parts.ToArray(), true, true);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/" + mesh.name + ".asset");
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        // The merged vertices are in world space, but the basin group sits at (125, -36, 40): without this every merged
        // stem, small cap and bead was drawn 125 m east and 36 m low, leaving the separate caps floating (2026-12-06).
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        foreach (var p in batch.parts) if (p.mesh != null && p.mesh.name == "stem") Object.DestroyImmediate(p.mesh);
        batch.parts.Clear();
    }

    /// <summary>A slightly bent tapered stem in world space (uv.x 0 at the foot to 1 at the top, for the sway).</summary>
    private static Mesh Stem(Vector3 foot, Vector3 top, float r)
    {
        const int Sides = 7, Rows = 5;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var uv1 = new List<Vector2>(); var tri = new List<int>();
        Vector3 axis = top - foot, mid = Vector3.Cross(axis.normalized, Vector3.right).normalized * axis.magnitude * 0.06f;
        Quaternion frame = Quaternion.FromToRotation(Vector3.up, axis.normalized);
        for (int j = 0; j <= Rows; j++)
        {
            float t = j / (float)Rows;
            Vector3 c = foot + axis * t + mid * Mathf.Sin(t * Mathf.PI);
            float rr = r * (1f + 1.2f * Mathf.Pow(1f - t, 6f) - 0.25f * t);
            for (int k = 0; k <= Sides; k++)
            {
                float a = k / (float)Sides * Mathf.PI * 2f;
                v.Add(c + frame * new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr));
                uv.Add(new Vector2(t, k / (float)Sides)); uv1.Add(new Vector2(k / (float)Sides, t * axis.magnitude));
            }
            if (j > 0)
                for (int k = 0; k < Sides; k++)
                {
                    int a = (j - 1) * (Sides + 1) + k, b = j * (Sides + 1) + k;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1); tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
        }
        var mesh = new Mesh { name = "stem" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv1); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    /// <summary>A small low-poly domed cap of unit radius, origin at its underside centre.</summary>
    private static Mesh LensCap()
    {
        const int Sides = 12;
        var v = new List<Vector3> { new Vector3(0f, 0.55f, 0f) }; var tri = new List<int>();
        float[] ringR = { 0.55f, 0.92f, 1f }, ringY = { 0.45f, 0.18f, -0.02f };
        for (int j = 0; j < ringR.Length; j++)
            for (int k = 0; k < Sides; k++)
            {
                float a = k / (float)Sides * Mathf.PI * 2f, wob = 1f + 0.07f * Mathf.Sin(a * 3f);
                v.Add(new Vector3(Mathf.Cos(a) * ringR[j] * wob, ringY[j], Mathf.Sin(a) * ringR[j] * wob));
            }
        int under = v.Count; v.Add(new Vector3(0f, -0.12f, 0f));
        for (int k = 0; k < Sides; k++) { int n = (k + 1) % Sides; tri.Add(0); tri.Add(1 + n); tri.Add(1 + k); }
        for (int j = 0; j < ringR.Length - 1; j++)
            for (int k = 0; k < Sides; k++)
            {
                int n = (k + 1) % Sides, a = 1 + j * Sides, b = 1 + (j + 1) * Sides;
                tri.Add(a + k); tri.Add(a + n); tri.Add(b + k); tri.Add(a + n); tri.Add(b + n); tri.Add(b + k);
            }
        int last = 1 + (ringR.Length - 1) * Sides;
        for (int k = 0; k < Sides; k++) { int n = (k + 1) % Sides; tri.Add(under); tri.Add(last + k); tri.Add(last + n); }
        var mesh = new Mesh { name = "Maze_SmallCap" };
        mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/Maze_SmallCap.asset");
        return mesh;
    }

    // ---------------- Reachability ----------------

    /// <summary>
    /// Walks a 1 m grid from the floor south of the crown: a cell is standable when the first thing below is not too
    /// steep (40 degrees) and has 1.8 m headroom; neighbours connect when the step is at most 0.6 m. Reports which key
    /// places are reached and how much of the floor is enclosed.
    /// </summary>
    private static void Paths(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        const float X0 = 58f, Z0 = -28f; const int N = 136;
        var h = new float[N, N]; var ok = new bool[N, N]; var terrain = new bool[N, N];
        for (int i = 0; i < N; i++)
        for (int j = 0; j < N; j++)
        {
            Vector3 from = new Vector3(X0 + i + 0.5f, -12f, Z0 + j + 0.5f);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)) continue;
            h[i, j] = hit.point.y; terrain[i, j] = hit.collider.transform.IsChildOf(world.transform);
            ok[i, j] = hit.normal.y >= 0.766f && !Physics.CheckCapsule(hit.point + Vector3.up * 0.5f, hit.point + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
        }
        var seen = new bool[N, N]; var queue = new Queue<Vector2Int>();
        Vector2Int start = new Vector2Int(Mathf.RoundToInt(125f - X0), Mathf.RoundToInt(20f - Z0));
        // Nearest standable cell to the start.
        for (int r = 0; r < 20 && queue.Count == 0; r++)
            for (int di = -r; di <= r && queue.Count == 0; di++)
                for (int dj = -r; dj <= r && queue.Count == 0; dj++)
                {
                    int i = start.x + di, j = start.y + dj;
                    if (i >= 0 && j >= 0 && i < N && j < N && ok[i, j] && terrain[i, j]) { seen[i, j] = true; queue.Enqueue(new Vector2Int(i, j)); }
                }
        int reached = 0;
        while (queue.Count > 0)
        {
            var c = queue.Dequeue(); reached++;
            foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
            {
                var n = c + d;
                if (n.x < 0 || n.y < 0 || n.x >= N || n.y >= N || seen[n.x, n.y] || !ok[n.x, n.y]) continue;
                if (Mathf.Abs(h[n.x, n.y] - h[c.x, c.y]) > 0.85f) continue;
                seen[n.x, n.y] = true; queue.Enqueue(n);
            }
        }
        log.Add("standable cells reached " + reached);
        foreach (var k in KeyPlaces)
        {
            int ci = Mathf.RoundToInt(k.p.x - X0), cj = Mathf.RoundToInt(k.p.y - Z0);
            bool hit = false;
            for (int di = -3; di <= 3 && !hit; di++)
                for (int dj = -3; dj <= 3 && !hit; dj++)
                {
                    int i = ci + di, j = cj + dj;
                    hit = i >= 0 && j >= 0 && i < N && j < N && seen[i, j];
                }
            log.Add((hit ? "  reached " : "  NOT REACHED ") + k.name);
        }
        // Rough picture: '#' blocked/unwalkable, '.' reached, ' ' walkable but cut off, every 2 m.
        var sb = new System.Text.StringBuilder();
        for (int j = N - 1; j >= 0; j -= 2)
        {
            for (int i = 0; i < N; i += 2) sb.Append(!ok[i, j] ? '#' : seen[i, j] ? '.' : 'o');
            sb.Append('\n');
        }
        System.IO.File.WriteAllText("Logs/BasinLevelPaths.txt", sb.ToString());
        log.Add("map in Logs/BasinLevelPaths.txt (# not standable, . reached, o cut off)");
    }
}
