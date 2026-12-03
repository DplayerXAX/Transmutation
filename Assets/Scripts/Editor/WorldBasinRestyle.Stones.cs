using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The floating-stone climb to the crystal island, re-routed (2026-12-01) to start on the ground between the flower
/// field and the mushroom basin: a wobbling spiral up beside the basin, a wandering line west along the island's south
/// side over the field, a second spiral west of the field, and the last leg to the unchanged altar on the island's west
/// edge. Low stones are broad with short hops; higher up they shrink, gaps widen and rises grow, with bubble-flower
/// crossings in the upper half. The previous arrays are kept in Backups/basin-amber-2026-12-01/stones_before.txt
/// ("stones-restore" puts them back).
/// </summary>
public static partial class WorldBasinRestyle
{
    private static void Stones(Scene scene, List<string> log)
    {
        world = Object.FindFirstObjectByType<ProceduralWorld>();
        var islands = Object.FindObjectsByType<SkyIslands>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (islands == null) { log.Add("no SkyIslands"); return; }
        Directory.CreateDirectory(Backup);
        string before = Backup + "/stones_before.txt";
        if (!File.Exists(before))
            File.WriteAllLines(before, Enumerable.Range(0, islands.stones.Length).Select(i =>
                islands.stones[i].x + "," + islands.stones[i].y + "," + islands.stones[i].z + "," + islands.radii[i] + "," + (islands.scenery[i] ? 1 : 0)));
        rng = new System.Random(20261202);

        // Altar: the old route's last route stone stays where it was.
        Vector3 altar = islands.stones[islands.stones.Length - 1];
        float altarR = islands.radii[islands.radii.Length - 1];
        Vector2 ic = new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z);
        float Radial(Vector2 p) => WorldMapBuild.IslandRadial(p.x - ic.x, p.y - ic.y);

        // Guide line: dense xz points.
        var line = new List<Vector2>();
        Vector2 start = new Vector2(47f, -3f);
        Vector2 ca = new Vector2(40f, -23f); float a0 = Mathf.Atan2(start.y - ca.y, start.x - ca.x);
        float sweepA = Mathf.Deg2Rad * 450f;
        for (float a = 0f; a <= sweepA; a += 0.02f)
        {
            float r = 20.5f + 3.5f * Mathf.Sin(a * 2.3f + 0.4f) + 1.5f * Mathf.Sin(a * 5.1f);
            line.Add(ca + new Vector2(Mathf.Cos(a0 + a), Mathf.Sin(a0 + a)) * r);
        }
        void Leg(params Vector2[] points)
        {
            foreach (var target in points)
            {
                Vector2 from = line[line.Count - 1];
                int n = Mathf.CeilToInt(Vector2.Distance(from, target) / 0.4f);
                for (int k = 1; k <= n; k++)
                {
                    float f = k / (float)n;
                    Vector2 dir = (target - from).normalized, side = new Vector2(-dir.y, dir.x);
                    line.Add(Vector2.Lerp(from, target, f) + side * Mathf.Sin(f * Mathf.PI) * Mathf.Sin(f * 9f + target.x) * 3f);
                }
            }
        }
        Leg(new Vector2(-12f, -27f), new Vector2(-40f, -6f), new Vector2(-70f, -15f), new Vector2(-94f, 4f));
        Vector2 cb = new Vector2(-108f, 22f); float b0 = Mathf.Atan2(line[line.Count - 1].y - cb.y, line[line.Count - 1].x - cb.x);
        float sweepB = Mathf.Repeat(Mathf.PI * 0.5f - b0, Mathf.PI * 2f) + Mathf.PI * 2f;
        for (float a = 0.02f; a <= sweepB; a += 0.02f)
        {
            float r = 21f + 3f * Mathf.Sin(a * 2.7f + 1.1f) + 1.2f * Mathf.Sin(a * 6.3f);
            line.Add(cb + new Vector2(Mathf.Cos(b0 + a), Mathf.Sin(b0 + a)) * r);
        }
        Leg(new Vector2(-98f, 78f), new Vector2(-82f, 106f), new Vector2(altar.x - altarR - 3f, altar.z + 1f));
        var arc = new float[line.Count];
        for (int i = 1; i < line.Count; i++) arc[i] = arc[i - 1] + Vector2.Distance(line[i - 1], line[i]);
        float total = arc[arc.Length - 1];
        Vector2 At(float s)
        {
            int i = System.Array.BinarySearch(arc, s); if (i < 0) i = ~i;
            i = Mathf.Clamp(i, 1, arc.Length - 1);
            return Vector2.Lerp(line[i - 1], line[i], Mathf.InverseLerp(arc[i - 1], arc[i], s));
        }

        float startY = Ground(start.x, start.y) + 1.6f;
        var stones = new List<Vector3> { new Vector3(start.x, startY, start.y) };
        var radii = new List<float> { 3.8f };
        float sNow = 0f; int guard = 0;
        while (guard++ < 400)
        {
            Vector3 last = stones[stones.Count - 1]; float lastR = radii[radii.Count - 1];
            float d = Mathf.Clamp01((last.y - startY) / (altar.y - startY));
            int idx = stones.Count;
            float radius = Mathf.Lerp(4.2f, 1.9f, d) * R(0.75f, 1.3f);
            if (d < 0.55f && idx % 6 == 0) radius = R(5.5f, 8f);
            else if (d >= 0.55f && idx % 11 == 0) radius = R(3.6f, 4.8f);
            float gap = Mathf.Lerp(0.9f, 4.4f, Mathf.Pow(d, 1.1f)) * R(0.75f, 1.15f);
            float step = lastR + gap + radius;
            float sNext = sNow + step;
            if (sNext > total - altarR - 1f) break;
            Vector2 p = At(sNext);
            // Sideways wander grows with height.
            Vector2 tangent = (At(Mathf.Min(sNext + 1f, total)) - At(Mathf.Max(sNext - 1f, 0f))).normalized;
            p += new Vector2(-tangent.y, tangent.x) * R(-1f, 1f) * Mathf.Lerp(1f, 3.5f, d);
            // Height follows the remaining climb spread over the remaining length, with uneven rises.
            float remaining = altar.y - last.y, left = total - sNow;
            float rise = remaining * step / Mathf.Max(left, step) * R(0.65f, 1.3f);
            rise = Mathf.Clamp(rise, 0.25f, Mathf.Lerp(1.25f, 1.7f, d));
            float y = last.y + rise;
            float floor = Ground(p.x, p.y);
            if (y < floor + 2.5f) y = Mathf.Min(floor + 2.5f, last.y + 1.7f);
            stones.Add(new Vector3(p.x, y, p.y)); radii.Add(radius);
            sNow = sNext;
        }
        stones.Add(altar); radii.Add(altarR);
        int path = stones.Count;

        // Stones that would sit in the underside of a higher stone are narrowed.
        int narrowed = 0;
        for (int i = 0; i < path - 1; i++)
            for (int j = i + 2; j < path - 1; j++)
            {
                float dxz = Vector2.Distance(new Vector2(stones[i].x, stones[i].z), new Vector2(stones[j].x, stones[j].z));
                int lo = stones[i].y < stones[j].y ? i : j, hi = lo == i ? j : i;
                float dy = stones[hi].y - stones[lo].y;
                if (dxz < radii[lo] + radii[hi] * 0.65f && dy < radii[hi] * 2.2f + 2.5f)
                {
                    float fit = Mathf.Max(1.4f, Mathf.Min(dxz - radii[hi] * 0.65f - 0.3f, (dy - 2.5f) / 2.2f));
                    if (fit < radii[lo]) { radii[lo] = Mathf.Max(1.4f, dxz - radii[hi] * 0.65f - 0.3f); narrowed++; }
                }
            }

        // Bubble crossings in the upper half: drop a stone where the open gap stays crossable with a guided bubble.
        int thinned = 0;
        for (int i = path - 3; i >= 3; i--)
        {
            float d = (stones[i].y - startY) / (altar.y - startY);
            if (d < 0.45f || i % 4 != 1) continue;
            float g = Vector2.Distance(new Vector2(stones[i - 1].x, stones[i - 1].z), new Vector2(stones[i + 1].x, stones[i + 1].z)) - radii[i - 1] - radii[i + 1];
            float rise = stones[i + 1].y - stones[i - 1].y;
            if (g < 6f || g > 15f || rise > 3.4f) continue;
            stones.RemoveAt(i); radii.RemoveAt(i); thinned++; path--;
        }

        float maxRise = 0f, maxGap = 0f; var bridges = new List<int>(); int island = 0;
        for (int i = 1; i < path; i++)
        {
            float rise = stones[i].y - stones[i - 1].y;
            float gap = Vector2.Distance(new Vector2(stones[i].x, stones[i].z), new Vector2(stones[i - 1].x, stones[i - 1].z)) - radii[i] - radii[i - 1];
            maxRise = Mathf.Max(maxRise, rise); maxGap = Mathf.Max(maxGap, gap);
            if (gap > 5.4f || rise > 1.75f) bridges.Add(i - 1);
            if (i < path - 1 && Radial(new Vector2(stones[i].x, stones[i].z)) < WorldMapTerrain.IslandRadius + 4f) island++;
        }
        var scenery = Enumerable.Repeat(false, stones.Count).ToList();

        // Outlying stones round the new route (none over the basin's tree tops or under the island).
        int decoys = 0;
        for (int k = 0; k < 400 && decoys < 22; k++)
        {
            Vector3 near = stones[rng.Next(path - 1)];
            float radius = rng.NextDouble() < 0.22 ? R(6f, 10f) : rng.NextDouble() < 0.5 ? R(3.5f, 6f) : R(1.5f, 3f);
            Vector3 decoy = near + new Vector3(R(-40f, 40f), R(-8f, 10f), R(-40f, 40f));
            float g = Ground(decoy.x, decoy.z);
            if (decoy.y < g + Mathf.Min(radius * 2.4f, 14f)) continue;
            Vector2 d2 = new Vector2(decoy.x, decoy.z);
            if (Radial(d2) < WorldMapTerrain.IslandRadius + 6f && decoy.y < altar.y + 4f) continue;
            if (Vector2.Distance(d2, Centre) < BasinR + 8f && decoy.y < 12f) continue;
            bool clear = true;
            for (int i = 0; i < stones.Count && clear; i++)
            {
                float dxz = Vector2.Distance(d2, new Vector2(stones[i].x, stones[i].z)), dy = Mathf.Abs(decoy.y - stones[i].y);
                if (dxz < radius + radii[i] + 5f && dy < Mathf.Max(radius, radii[i]) * 2.4f + 4f) clear = false;
            }
            if (!clear) continue;
            stones.Insert(stones.Count - 1, decoy); radii.Insert(radii.Count - 1, radius); scenery.Insert(scenery.Count - 1, true); decoys++;
        }

        Undo.RecordObject(islands, "Move floating stones");
        islands.stones = stones.ToArray(); islands.radii = radii.ToArray(); islands.scenery = scenery.ToArray();
        islands.Rebuild();
        EditorUtility.SetDirty(islands);

        // Ground decor that the low stones would sit in steps aside (kept at its height above the ground).
        int moved = 0;
        var decorRoot = Find(scene, "09 Region decor — WorldDecor prefabs");
        if (decorRoot != null)
            foreach (Transform piece in decorRoot.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && t.parent.parent == decorRoot))
            {
                var rend = piece.GetComponentsInChildren<Renderer>(true);
                if (rend.Length == 0) continue;
                for (int i = 0; i < path - 1; i++)
                {
                    Bounds b = rend[0].bounds; foreach (var r in rend) b.Encapsulate(r.bounds);
                    var stone = new Bounds(stones[i] + Vector3.down * radii[i] * 0.9f, new Vector3(radii[i] * 2f + 1f, radii[i] * 2.2f + 3f, radii[i] * 2f + 1f));
                    if (!b.Intersects(stone)) continue;
                    Vector3 away = piece.position - stones[i]; away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                    float push = radii[i] + Mathf.Max(b.extents.x, b.extents.z) + 1.5f - away.magnitude;
                    Vector3 to = piece.position + away.normalized * Mathf.Max(push, 1f);
                    float lift = piece.position.y - Ground(piece.position.x, piece.position.z);
                    to.y = Ground(to.x, to.z) + lift;
                    Undo.RecordObject(piece, "Move floating stones");
                    piece.position = to; moved++; i = -1; // recheck against every stone
                    if (moved > 40) break;
                }
            }

        // Bubble flowers: one on each assisted crossing's departure stone, the rest spread over the upper route.
        var flowers = islands.GetComponentsInChildren<BubbleFlower>(true);
        if (flowers.Length > 0)
            while (flowers.Length < bridges.Count)
            {
                Object.Instantiate(flowers[0].gameObject, islands.transform).name = "Bridge bubble flower";
                flowers = islands.GetComponentsInChildren<BubbleFlower>(true);
            }
        var guide = islands.GetComponentInChildren<SkyIslandBubbleGuide>(true);
        if (guide != null) { Undo.RecordObject(guide, "Move floating stones"); guide.lanes.Clear(); }
        var flowerStones = new List<int>(bridges);
        var upper = Enumerable.Range(0, path - 1).Where(i => !flowerStones.Contains(i) && (stones[i].y - startY) / (altar.y - startY) > 0.4f).ToList();
        for (int f = flowerStones.Count; f < flowers.Length && upper.Count > 0; f++)
            flowerStones.Add(upper[Mathf.Min(upper.Count - 1, (f - bridges.Count) * upper.Count / Mathf.Max(1, flowers.Length - bridges.Count))]);
        for (int f = 0; f < flowers.Length; f++)
        {
            Undo.RecordObject(flowers[f].gameObject, "Move floating stones"); Undo.RecordObject(flowers[f].transform, "Move floating stones");
            if (f >= flowerStones.Count) { flowers[f].gameObject.SetActive(false); continue; }
            flowers[f].gameObject.SetActive(true);
            int i = flowerStones[f];
            int next = i + 1; while (next < stones.Count && scenery[next]) next++;
            flowers[f].transform.position = stones[i] + new Vector3(radii[i] * 0.3f, 0.12f, 0f);
            if (guide != null && next < stones.Count)
                guide.lanes.Add(new SkyIslandBubbleGuide.Lane { flower = flowers[f], target = Vector3.Lerp(stones[i], stones[next], 0.55f) });
        }
        if (guide != null) EditorUtility.SetDirty(guide);

        // Tentacles hanging under the stones follow to new route stones well above the ground.
        var tentacles = Object.FindObjectsByType<WorldMapHangingTentacle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var hosts = Enumerable.Range(4, path - 6).Where(i => stones[i].y - radii[i] * 2.2f > Ground(stones[i].x, stones[i].z) + 7f && radii[i] >= 2.4f).ToList();
        for (int t = 0; t < tentacles.Length && hosts.Count > 0; t++)
        {
            int i = hosts[Mathf.Min(hosts.Count - 1, (t + 1) * hosts.Count / (tentacles.Length + 1))];
            Undo.RecordObject(tentacles[t], "Move floating stones"); Undo.RecordObject(tentacles[t].transform, "Move floating stones");
            tentacles[t].StoneIndex = i;
            float bottom = stones[i].y - radii[i] * 1.6f;
            if (islands.Built != null && i < islands.Built.childCount)
            {
                var col = islands.Built.GetChild(i).GetComponent<Collider>();
                if (col != null) bottom = col.bounds.min.y;
            }
            tentacles[t].transform.position = new Vector3(stones[i].x, bottom - 1.35f, stones[i].z);
            tentacles[t].gameObject.name = "Hanging tentacle — sky stone " + i;
            EditorUtility.SetDirty(tentacles[t]);
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        log.Add("stones: route " + path + " (" + startY.ToString("0") + " m to " + altar.y.ToString("0") + " m, guide " + total.ToString("0") +
            " m), largest rise " + maxRise.ToString("0.0") + ", widest gap " + maxGap.ToString("0.0") + ", " + bridges.Count + " bubble crossings, " +
            thinned + " thinned, " + narrowed + " narrowed, " + island + " under the island rim, " + decoys + " outlying, " + flowers.Length +
            " flowers, " + tentacles.Length + " tentacles, " + moved + " ground decor moves");
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < stones.Count; i++) sb.AppendLine(i + " " + stones[i].ToString("0.0") + " r" + radii[i].ToString("0.0") + (scenery[i] ? " deco" : "") +
            " ground " + Ground(stones[i].x, stones[i].z).ToString("0"));
        File.WriteAllText("Temp/Basin.stones.txt", sb.ToString());
    }

    private static void StonesRestore(Scene scene, List<string> log)
    {
        var islands = Object.FindObjectsByType<SkyIslands>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        string before = Backup + "/stones_before.txt";
        if (islands == null || !File.Exists(before)) { log.Add("nothing to restore"); return; }
        var rows = File.ReadAllLines(before).Select(l => l.Split(',').Select(float.Parse).ToArray()).ToArray();
        islands.stones = rows.Select(r => new Vector3(r[0], r[1], r[2])).ToArray();
        islands.radii = rows.Select(r => r[3]).ToArray();
        islands.scenery = rows.Select(r => r[4] > 0.5f).ToArray();
        islands.Rebuild(); EditorUtility.SetDirty(islands);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        log.Add("stones restored (bubble flowers and tentacles keep their new places; rerun WorldMapDress.Stones to match)");
    }

    // ---------------- Capture ----------------

    /// <summary>After a domain reload the terrain has no layout, so captures and ground probes would see nothing.</summary>
    private static void EnsureTerrain(List<string> log)
    {
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (world == null) { log.Add("no ProceduralWorld"); return; }
        bool had = world.LayoutReady && world.transform.childCount > 0; // a reload can leave an empty layout that still says ready
        if (!had) typeof(ProceduralWorld).GetMethod("PreviewInEditor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(world, null);
        Physics.SyncTransforms();
        log.Add("terrain chunks " + world.transform.childCount + " ready " + world.LayoutReady + " complete " + world.GenerationComplete + (had ? "" : " (generated now)"));
    }

    private static void Capture(Scene scene, List<string> log)
    {
        Directory.CreateDirectory("ArtCaptures/WorldBasin");
        EnsureTerrain(log);
        Vector3 c = new Vector3(Centre.x, -36f, Centre.y);
        var shots = new (string name, Vector3 from, Vector3 look, float fov)[]
        {
            ("01_basin_eye_level", c + new Vector3(-30f, 3f, -22f), c + new Vector3(10f, 8f, 12f), 62f),
            ("02_basin_eye_level_b", c + new Vector3(28f, 2.5f, -8f), c + new Vector3(-12f, 9f, 18f), 62f),
            ("03_basin_from_rim", c + new Vector3(-70f, 46f, -50f), c + new Vector3(0f, 4f, 6f), 55f),
            ("04_stones_from_field", new Vector3(-10f, 30f, 60f), new Vector3(30f, 25f, -25f), 60f),
            ("05_stones_overview", new Vector3(10f, 150f, -150f), new Vector3(-20f, 40f, 30f), 60f),
            ("06_stones_start", new Vector3(30f, 12f, 25f), new Vector3(42f, 14f, -20f), 60f),
            ("07_rim_south", new Vector3(118f, 4f, -40f), new Vector3(125f, -12f, 30f), 62f),
            ("08_floor_lowest", c + new Vector3(-12f, -5f, -8f), c + new Vector3(20f, 2f, 20f), 62f),
        };
        var list = shots.ToList();
        foreach (string hero in new[] { "Hero Veil", "Hero Cage", "Hero Crown", "Hero Terrace" })
        {
            var t = Find(scene, hero);
            if (t == null) continue;
            float angle = 2.2f;
            Vector3 toCentre = new Vector3(Centre.x - t.position.x, 0f, Centre.y - t.position.z).normalized;
            Vector3 at = t.position + toCentre * 19f + Vector3.Cross(Vector3.up, toCentre) * angle;
            at.y = WorldMapTerrain.Height(at.x, at.z) + 3f;
            list.Add(("2_base_" + hero.Replace(' ', '_'), t.position + toCentre * 8f + Vector3.up * 3.5f, t.position + Vector3.up * 0.5f, 60f));
            list.Add(("1_" + hero.Replace(' ', '_'), at, t.position + Vector3.up * 9f, 62f));
        }
        shots = list.ToArray();
        var go = new GameObject("Basin capture camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        var main = Camera.main;
        if (main != null) { camera.CopyFrom(main); camera.targetTexture = null; }
        camera.nearClipPlane = 0.1f; camera.farClipPlane = 1200f;
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        try
        {
            foreach (var shot in shots)
            {
                camera.transform.position = shot.from; camera.transform.LookAt(shot.look); camera.fieldOfView = shot.fov;
                camera.targetTexture = rt; camera.Render();
                RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
                File.WriteAllBytes("ArtCaptures/WorldBasin/" + shot.name + ".png", image.EncodeToPNG());
            }
            log.Add("captured " + shots.Length);
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = async;
            RenderTexture.active = null; camera.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(image);
        }
    }
}
