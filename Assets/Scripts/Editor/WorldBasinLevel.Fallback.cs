using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The fallback way out of the mushroom basin (2026-12-08): a slow stair of shelf-fungus brackets that a plain jump
/// climbs (rise at most about 2.6 m, a plain jump with the lip pull reaches about 3.9 m), so a player with no creature
/// tools is never shut in. The creature routes stay the quick ways. Its own group "06f Basin fallback exit" beside the
/// level group, so `build` does not remove it. Commands: fallbackprobe (read-only), fallback (build), fallbackcheck,
/// fallbackrestore. Design: World/README.md, "Mushroom basin level".
/// </summary>
public static partial class WorldBasinLevel
{
    private const string FallbackGroup = "06f Basin fallback exit (2026-12-08)";
    private const string FallbackMeshes = "Assets/Generated/WorldMap/BasinFallback";

    // Grid for the walk maps: 1 m cells over the basin and its rim.
    private const float GX0 = 15f, GZ0 = -75f; private const int GW = 220, GH = 230;
    private const float StepUp = 0.85f, MaxSlopeCos = 0.766f;

    /// <summary>Every standable height in a cell (several where caps, shelves or ledges stand over the ground).</summary>
    private static List<float>[,] StandMap()
    {
        var map = new List<float>[GW, GH];
        for (int i = 0; i < GW; i++)
        for (int j = 0; j < GH; j++)
        {
            var list = new List<float>();
            Vector3 from = new Vector3(GX0 + i + 0.5f, 80f, GZ0 + j + 0.5f);
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.normal.y < MaxSlopeCos) continue;
                if (Physics.CheckCapsule(h.point + Vector3.up * 0.5f, h.point + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                list.Add(h.point.y);
            }
            map[i, j] = list;
        }
        return map;
    }

    /// <summary>Walks the stand map from the seed nodes; returns the reached nodes per cell.</summary>
    private static HashSet<float>[,] Flood(List<float>[,] map, IEnumerable<(int i, int j, float y)> seeds)
    {
        var seen = new HashSet<float>[GW, GH];
        var queue = new Queue<(int i, int j, float y)>();
        foreach (var s in seeds)
        {
            seen[s.i, s.j] ??= new HashSet<float>();
            if (seen[s.i, s.j].Add(s.y)) queue.Enqueue(s);
        }
        var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var (di, dj) in dirs)
            {
                int i = c.i + di, j = c.j + dj;
                if (i < 0 || j < 0 || i >= GW || j >= GH) continue;
                foreach (float y in map[i, j])
                {
                    // Up a step of at most StepUp; down any drop up to 3 m (a short fall, not a jump).
                    float d = y - c.y;
                    if (d > StepUp || d < -3f) continue;
                    seen[i, j] ??= new HashSet<float>();
                    if (seen[i, j].Add(y)) queue.Enqueue((i, j, y));
                }
            }
        }
        return seen;
    }

    private static Vector2 CellCentre(int i, int j) => new Vector2(GX0 + i + 0.5f, GZ0 + j + 0.5f);

    private static (HashSet<float>[,] inside, HashSet<float>[,] outside) Walks(List<float>[,] map)
    {
        // Inside: from the floor near the crown's south side (as the level's own path check).
        Vector2Int s = new Vector2Int(Mathf.FloorToInt(125f - GX0), Mathf.FloorToInt(20f - GZ0));
        var inSeeds = new List<(int, int, float)>();
        for (int r = 0; r < 20 && inSeeds.Count == 0; r++)
            for (int di = -r; di <= r; di++)
            for (int dj = -r; dj <= r; dj++)
            {
                int i = s.x + di, j = s.y + dj;
                if (i < 0 || j < 0 || i >= GW || j >= GH) continue;
                foreach (float y in map[i, j]) if (y < -25f) inSeeds.Add((i, j, y));
            }
        // Outside: every standable node more than 108 m from the centre (the world beyond the rim).
        var outSeeds = new List<(int, int, float)>();
        for (int i = 0; i < GW; i++)
        for (int j = 0; j < GH; j++)
            if (Vector2.Distance(CellCentre(i, j), Centre) > 108f)
                foreach (float y in map[i, j]) if (y > -12f) outSeeds.Add((i, j, y));
        return (Flood(map, inSeeds), Flood(map, outSeeds));
    }

    /// <summary>Per angle: the highest node a walker from the floor reaches, and the lowest one a walker from outside reaches.</summary>
    private static void FallbackProbe(List<string> log)
    {
        EnsureTerrain(log);
        if (world == null) return;
        var map = StandMap();
        var (inside, outside) = Walks(map);
        int inCount = inside.Cast<HashSet<float>>().Where(h => h != null).Sum(h => h.Count);
        int outCount = outside.Cast<HashSet<float>>().Where(h => h != null).Sum(h => h.Count);
        log.Add($"inside nodes {inCount}, outside nodes {outCount}");
        bool joined = false;
        for (int i = 0; i < GW && !joined; i++)
            for (int j = 0; j < GH && !joined; j++)
                if (inside[i, j] != null && outside[i, j] != null && inside[i, j].Overlaps(outside[i, j])) joined = true;
        log.Add(joined ? "WALKABLE WAY OUT EXISTS (inside meets outside)" : "no walkable way out: inside and outside never meet");
        for (int a = 0; a < 360; a += 10)
        {
            float inHigh = float.NegativeInfinity, outLow = float.PositiveInfinity; float inR = 0f, outR = 0f;
            for (int i = 0; i < GW; i++)
            for (int j = 0; j < GH; j++)
            {
                Vector2 p = CellCentre(i, j) - Centre;
                float ang = Mathf.Repeat(Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, 360f);
                if (Mathf.Abs(Mathf.DeltaAngle(ang, a)) > 5f) continue;
                float r = p.magnitude;
                if (r < 40f || r > 112f) continue;
                if (inside[i, j] != null) foreach (float y in inside[i, j]) if (y > inHigh) { inHigh = y; inR = r; }
                if (outside[i, j] != null) foreach (float y in outside[i, j]) if (y < outLow) { outLow = y; outR = r; }
            }
            log.Add($"a{a}: floor walk tops out {inHigh:0.0} (r {inR:0}), outside walk reaches down to {outLow:0.0} (r {outR:0}), climb {outLow - inHigh:0.0}");
        }
        // Picture: '#' none standable, '.' inside reach, 'x' outside reach, '*' both, 'o' standable but neither.
        var sb = new StringBuilder();
        for (int j = GH - 1; j >= 0; j -= 2)
        {
            for (int i = 0; i < GW; i += 2)
            {
                bool any = map[i, j].Count > 0, a = inside[i, j] != null, b = outside[i, j] != null;
                sb.Append(!any ? '#' : a && b ? '*' : a ? '.' : b ? 'x' : 'o');
            }
            sb.Append('\n');
        }
        File.WriteAllText("Logs/BasinFallbackMap.txt", sb.ToString());
        log.Add("map in Logs/BasinFallbackMap.txt (x " + GX0 + ".." + (GX0 + GW) + ", z " + GZ0 + ".." + (GZ0 + GH) + ", 2 m per char, north up)");
    }

    // ---------------- Build ----------------

    // West wall (towards the flower field): the smallest climb round the basin (about 17 m, probe 2026-12-08), and
    // above it the -10 band is walkable all the way out. The stair winds clockwise-from-above along the wall.
    private const float FallbackStart = 158f, FallbackTurn = 4.4f, MaxRise = 2.45f;

    /// <summary>Highest node the floor walk reaches (or lowest the outside walk reaches) within 2 degrees of an angle.</summary>
    private static float Extreme(HashSet<float>[,] reach, float angle, bool highest)
    {
        float best = highest ? float.NegativeInfinity : float.PositiveInfinity;
        for (int i = 0; i < GW; i++)
        for (int j = 0; j < GH; j++)
        {
            if (reach[i, j] == null) continue;
            Vector2 p = CellCentre(i, j) - Centre;
            if (p.magnitude < 40f || p.magnitude > 112f) continue;
            if (Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, angle)) > 2f) continue;
            foreach (float y in reach[i, j]) best = highest ? Mathf.Max(best, y) : Mathf.Min(best, y);
        }
        return best;
    }

    /// <summary>The basin wall itself (terrain chunks, not ridges, stalks or shelves that share the layer).</summary>
    private static bool WallFace(float angle, float y, out RaycastHit hit)
    {
        Vector2 from = Polar(angle, 40f), dir = (Polar(angle, 41f) - from).normalized;
        hit = Physics.RaycastAll(new Vector3(from.x, y, from.y), new Vector3(dir.x, 0f, dir.y), 90f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.transform.IsChildOf(world.transform)).OrderBy(h => h.distance).FirstOrDefault();
        return hit.collider != null;
    }

    private static void BuildFallback(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        if (world == null) return;
        Transform parent = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name.StartsWith(ParentName));
        if (parent == null) { log.Add("no " + ParentName); return; }
        RemoveFallback(scene, log);
        Physics.SyncTransforms();

        var map = StandMap();
        var (inside, outside) = Walks(map);
        float foot = Extreme(inside, FallbackStart, true);
        // Steps until the band: the end angle depends on the count, so settle it in two passes.
        int n = 1; float band = 0f;
        for (int pass = 0; pass < 3; pass++)
        {
            band = Extreme(outside, FallbackStart + FallbackTurn * n, false);
            n = Mathf.Max(1, Mathf.CeilToInt((band - 0.4f - foot) / MaxRise));
        }
        log.Add($"fallback: foot {foot:0.0} at a{FallbackStart}, band {band:0.0} at a{FallbackStart + FallbackTurn * n:0.0}, {n} steps");
        if (float.IsInfinity(foot) || float.IsInfinity(band)) { log.Add("no foot or band found"); return; }

        cap = AssetDatabase.LoadAssetAtPath<Material>(AlienFolder + "Alien_Cap.mat");
        Directory.CreateDirectory(FallbackMeshes);
        var group = new GameObject(FallbackGroup).transform;
        group.SetParent(parent, false);
        var rng = new System.Random(8);
        var steps = new List<Step>();
        float rise = (band - 0.4f - foot) / n;
        for (int k = 1; k <= n; k++)
        {
            float angle = FallbackStart + FallbackTurn * k;
            var s = new Step { name = "Fallback step " + k, angle = angle, top = foot + rise * k, width = 4.8f, depth = 3.6f, thickness = 1.2f };
            if (!WallFace(angle, s.top - 0.5f, out RaycastHit face)) { log.Add("no wall for " + s.name); continue; }
            Vector2 inward = (Centre - new Vector2(face.point.x, face.point.z)).normalized;
            Vector3 origin = new Vector3(face.point.x, s.top, face.point.z);
            Quaternion yaw = Quaternion.LookRotation(new Vector3(inward.x, 0f, inward.y));
            Mesh mesh = Bracket(s.name, s.width, s.depth, 1.6f, s.thickness, rng, FallbackMeshes);
            var go = new GameObject(s.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(group, false);
            go.transform.SetPositionAndRotation(origin, yaw);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = cap;
            var mc = go.GetComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            s.go = go;
            steps.Add(s);
            log.Add($"{s.name}: top {s.top:0.0} at a{angle:0.0} (wall r {Vector2.Distance(Centre, new Vector2(face.point.x, face.point.z)):0.0})");
        }
        // Glow sacs on every other step so the stair reads from the floor; veils and creepers under the brackets.
        Hang(group, steps, rng);
        var glow = new GameObject("Fallback glow (no colliders)").transform;
        glow.SetParent(group, false);
        for (int k = 0; k < steps.Count; k += 2)
        {
            Transform t = steps[k].go.transform;
            Decor(glow, "Decor_GlowSacs_" + rng.Next(3), t.position + t.rotation * new Vector3(steps[k].width * 0.42f * (k % 4 == 0 ? 1f : -1f), -0.1f, 0.6f), 0.45f, rng);
        }
        EditorSceneManagerMarkDirty(scene);
    }

    private static void RemoveFallback(Scene scene, List<string> log)
    {
        Transform old = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == FallbackGroup);
        if (old != null) { Object.DestroyImmediate(old.gameObject); log.Add("old fallback group removed"); EditorSceneManagerMarkDirty(scene); }
        if (Directory.Exists(FallbackMeshes))
            foreach (string f in Directory.GetFiles(FallbackMeshes, "*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
    }

    // ---------------- Check ----------------

    /// <summary>
    /// Walk plus plain jumps: from every reached node, also a node up to <paramref name="jump"/> higher within 2.5 m.
    /// Reports whether the floor walk now meets the outside walk, and the step-by-step rises and gaps.
    /// </summary>
    private static void CheckFallback(Scene scene, List<string> log, float jump)
    {
        EnsureTerrain(log);
        if (world == null) return;
        Physics.SyncTransforms();
        var map = StandMap();
        var (_, outside) = Walks(map);
        // Inside again, now with jumps.
        var seen = new HashSet<float>[GW, GH];
        var queue = new Queue<(int i, int j, float y)>();
        Vector2Int s = new Vector2Int(Mathf.FloorToInt(125f - GX0), Mathf.FloorToInt(20f - GZ0));
        foreach (float y in map[s.x, s.y].Where(y => y < -25f)) { seen[s.x, s.y] = new HashSet<float> { y }; queue.Enqueue((s.x, s.y, y)); }
        if (queue.Count == 0) { log.Add("no floor at the start cell"); return; }
        bool met = false; Vector2 metAt = default;
        while (queue.Count > 0 && !met)
        {
            var c = queue.Dequeue();
            for (int di = -3; di <= 3; di++)
            for (int dj = -3; dj <= 3; dj++)
            {
                int i = c.i + di, j = c.j + dj;
                if (i < 0 || j < 0 || i >= GW || j >= GH || (di == 0 && dj == 0)) continue;
                bool adjacent = Mathf.Abs(di) + Mathf.Abs(dj) == 1;
                if (!adjacent && di * di + dj * dj > 6.25f) continue;
                foreach (float y in map[i, j])
                {
                    float d = y - c.y;
                    bool ok = adjacent ? d <= StepUp && d >= -3f : d > -3f && d <= jump;
                    if (!ok) continue;
                    seen[i, j] ??= new HashSet<float>();
                    if (!seen[i, j].Add(y)) continue;
                    queue.Enqueue((i, j, y));
                    if (outside[i, j] != null && outside[i, j].Contains(y)) { met = true; metAt = CellCentre(i, j); }
                }
            }
        }
        log.Add(met ? $"WAY OUT with plain jumps up to {jump} m: floor meets the outside at {metAt.x:0},{metAt.y:0}"
                    : $"still shut in with plain jumps up to {jump} m");
        Transform group = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == FallbackGroup);
        if (group == null) { log.Add("fallback not built"); return; }
        Bounds? prev = null;
        foreach (MeshCollider c in group.GetComponentsInChildren<MeshCollider>(true).OrderBy(c => c.bounds.max.y))
        {
            Bounds b = c.bounds;
            bool head = Physics.CheckSphere(new Vector3(b.center.x, b.max.y + 1.7f, b.center.z), 0.5f, ~0, QueryTriggerInteraction.Ignore);
            string gap = prev.HasValue ? $" rise {b.max.y - prev.Value.max.y:0.0} edge gap {EdgeGap(prev.Value, b):0.0}" : "";
            log.Add($"{c.name}: top {b.max.y:0.0}{gap}{(head ? " HEADROOM BLOCKED" : "")}");
            prev = b;
        }
    }
}
