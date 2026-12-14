using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Round 6 of the scale decor (2026-12-06; Daniel: "outside the caves and the flower field the player sees a whole
/// region at a glance, so it does not feel like a region"; then "add high and low paths, think how Big Walk does it").
/// The sight study (Editor/WorldSightStudy) showed the south half is one open plain: from the Goo plain the eye reaches
/// 96% of Lantern Grove, 62% of the Hoodoo Field and 54% of the south-east forest; from spawn, 37% of Lantern Grove,
/// 500 m away. These walls split it into valleys, the way a hiking park's ridges do:
/// - Ridge walls (designed lines, not random): steep, 20-32 m, the terrain shader in a strata colour, mesh colliders.
///   Too steep to climb except at a saddle.
/// - High paths: a saddle where the wall drops to 9-11 m and both flanks turn into broad slopes (under 30 degrees),
///   marked by cairns; from the top you see the next valley before you go down into it.
/// - Low paths: a gap in the wall with a short screen wall behind it on each side, so no straight line runs through:
///   the way bends and the next valley opens only once you are through.
/// The walked route from spawn keeps its way past the west wall's north end. The sky island stays visible over every
/// wall, as the landmark.
/// </summary>
public sealed partial class WorldScaleDecor
{
    /// <summary>False: no ridge walls (the round 5 look).</summary>
    public static bool UseRidges = true;

    // x, z, height above the local ground, gentle (0 = steep wall, 1 = walkable saddle).
    private struct WallPoint { public float x, z, h, gentle; public WallPoint(float x, float z, float h, float g = 0f) { this.x = x; this.z = z; this.h = h; gentle = g; } }

    private static readonly (string name, int strata, WallPoint[] line)[] Walls =
    {
        // West wall: spawn forest and Hoodoo Field | Goo plain. Low gap at z -212, saddle at z -165; ends short of the
        // walked route from spawn, which passes north of its end.
        ("West wall south", 2, new[] { new WallPoint(-60f, -272f, 26f), new WallPoint(-62f, -248f, 30f), new WallPoint(-63f, -224f, 26f), new WallPoint(-62f, -218f, 16f) }),
        ("West wall", 2, new[] { new WallPoint(-64f, -206f, 16f), new WallPoint(-66f, -196f, 26f), new WallPoint(-69f, -183f, 20f),
                                 new WallPoint(-71f, -172f, 10f, 1f), new WallPoint(-73f, -158f, 10f, 1f), new WallPoint(-75f, -146f, 22f), new WallPoint(-77f, -128f, 31f),
                                 new WallPoint(-76f, -112f, 26f), new WallPoint(-70f, -102f, 15f) }),
        ("West gap screen W", 2, new[] { new WallPoint(-90f, -224f, 9f), new WallPoint(-91f, -212f, 15f), new WallPoint(-90f, -200f, 9f) }),
        ("West gap screen E", 2, new[] { new WallPoint(-38f, -226f, 8f), new WallPoint(-37f, -214f, 13f), new WallPoint(-38f, -202f, 8f) }),
        // East wall: Goo plain | Lantern Grove and the south-east forest. Low gap at z -199, saddle at z -146.
        ("East wall south", 1, new[] { new WallPoint(72f, -272f, 26f), new WallPoint(74f, -246f, 30f), new WallPoint(76f, -214f, 26f), new WallPoint(77f, -206f, 16f) }),
        ("East wall", 1, new[] { new WallPoint(78f, -192f, 16f), new WallPoint(79f, -182f, 26f), new WallPoint(81f, -166f, 20f),
                                 new WallPoint(82f, -153f, 10f, 1f), new WallPoint(84f, -139f, 10f, 1f), new WallPoint(86f, -127f, 22f), new WallPoint(91f, -108f, 31f),
                                 new WallPoint(98f, -88f, 24f), new WallPoint(106f, -74f, 14f) }),
        ("East gap screen W", 1, new[] { new WallPoint(52f, -211f, 8f), new WallPoint(53f, -199f, 13f), new WallPoint(52f, -187f, 8f) }),
        ("East gap screen E", 1, new[] { new WallPoint(102f, -212f, 9f), new WallPoint(103f, -200f, 15f), new WallPoint(102f, -188f, 9f) }),
        // North-west wall: Rib Spurs | spawn forest, off the west mountain. Saddle at x -203.
        ("North-west wall", 0, new[] { new WallPoint(-266f, -38f, 30f), new WallPoint(-246f, -33f, 28f), new WallPoint(-224f, -28f, 22f),
                                       new WallPoint(-211f, -25f, 10f, 1f), new WallPoint(-197f, -22f, 10f, 1f), new WallPoint(-185f, -19f, 22f), new WallPoint(-166f, -15f, 20f),
                                       new WallPoint(-152f, -12f, 12f) }),
    };

    private int nWalls;
    private float wallLength;
    private readonly List<string> wallNotes = new List<string>();
    private readonly Dictionary<string, int> buried = new Dictionary<string, int>();

    private IEnumerator Ridges(List<string> log)
    {
        if (rock == null) MakeLandMaterials();
        Transform keepLand = landGroup;
        landGroup = new GameObject("Ridges").transform;
        landGroup.SetParent(transform, false);
        // The walls wear the terrain's own material: they are terrain, and read as the mountains' foothills.
        rockNow = null;
        foreach (var w in Walls)
        {
            Wall(w.name, w.line);
            if (Slice()) yield return null;
        }
        Transform ridges = landGroup;
        landGroup = keepLand;
        Physics.SyncTransforms();
        Reseat(ridges);
        var top = new List<KeyValuePair<string, int>>(buried);
        top.Sort((a, b) => b.Value.CompareTo(a.Value));
        var names = new List<string>();
        for (int i = 0; i < top.Count && i < 10; i++) names.Add(top[i].Key + " x" + top[i].Value);
        log.Add("ridges: " + nWalls + " walls, " + wallLength.ToString("0") + " m (" + string.Join("; ", wallNotes) + "); colliders inside them: " +
                (names.Count == 0 ? "nothing" : string.Join(", ", names)) + "; " + reseatNote);
    }

    /// <summary>The terrain floor under a point, ignoring decor and (under the sky island) the island's top.</summary>
    private bool Floor(Vector2 p, out float y)
    {
        float surface = TopSurface(p), generated = WorldMapTerrain.Height(p.x, p.y);
        float start = surface > generated + 25f ? generated + 14f : surface + 2f;
        y = TerrainHeightBelow(p, start, 120f);
        return !float.IsNegativeInfinity(y);
    }

    private static Vector2 CatmullRom(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
        0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

    private void Wall(string name, WallPoint[] line)
    {
        // Resample the control line every 2.5 m (Catmull-Rom), heights and gentleness smoothly between points.
        var pts = new List<Vector2>();
        var hs = new List<float>();
        var gs = new List<float>();
        for (int i = 0; i < line.Length - 1; i++)
        {
            Vector2 a = P(line[Mathf.Max(i - 1, 0)]), b = P(line[i]), c = P(line[i + 1]), d = P(line[Mathf.Min(i + 2, line.Length - 1)]);
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(b, c) / 2.5f));
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                pts.Add(CatmullRom(a, b, c, d, t));
                float e = Mathf.SmoothStep(0f, 1f, t);
                hs.Add(Mathf.Lerp(line[i].h, line[i + 1].h, e));
                gs.Add(Mathf.Lerp(line[i].gentle, line[i + 1].gentle, e));
            }
        }
        pts.Add(P(line[line.Length - 1]));
        hs.Add(line[line.Length - 1].h);
        gs.Add(line[line.Length - 1].gentle);
        int n = pts.Count;
        if (n < 3) return;

        float ph = R(0f, 6.28f), steepSide = rng.Next(2) == 0 ? 1f : -1f;
        const int K = 15;
        var rings = new List<Vector3[]>();
        var crest = new List<Vector3>();
        var widths = new List<float>();
        float length = 0f;
        for (int i = 0; i < n; i++)
        {
            if (i > 0) length += Vector2.Distance(pts[i], pts[i - 1]);
            Vector2 tan = (pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
            Vector2 side = new Vector2(-tan.y, tan.x);
            if (!Floor(pts[i], out float g0)) { wallNotes.Add(name + ": no floor at " + pts[i].ToString("0")); return; }
            // Knobs and notches along the crest, none on a saddle (it stays smooth to walk).
            float knob = 1f + (0.16f * Mathf.Sin(i * 0.43f + ph) + 0.08f * Mathf.Sin(i * 1.31f + ph * 2f)) * (1f - gs[i]);
            float endTaper = Mathf.SmoothStep(0.25f, 1f, Mathf.Min(i, n - 1 - i) / 4f);
            float h = hs[i] * knob * endTaper;
            float gentle = gs[i];
            // Steep wall: 0.45 h out on the cliff side, 0.8 h on the other. Saddle: 3.2 h both ways (about 26 degrees at most).
            float wSteep = Mathf.Lerp(h * 0.45f + 2f, h * 3.2f + 3f, gentle), wOther = Mathf.Lerp(h * 0.8f + 3f, h * 3.2f + 3f, gentle);
            var ring = new Vector3[K + 2];
            float lowest = g0;
            for (int k = 0; k < K; k++)
            {
                float across = Mathf.Lerp(-1f, 1f, k / (float)(K - 1));
                float a = Mathf.Abs(across);
                float w = across * steepSide > 0f ? wSteep : wOther;
                Vector2 q = pts[i] + side * (across * w + w * 0.05f * Mathf.Sin(i * 0.9f + k * 1.7f) * (1f - gentle));
                float gq = Floor(q, out float yq) ? yq : g0;
                lowest = Mathf.Min(lowest, gq);
                // Rock: a blunt blade (steep near the foot). Saddle: a cosine hump, walkable everywhere.
                float rockProfile = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(a, 1.6f)), 0.9f);
                float humpProfile = 0.5f + 0.5f * Mathf.Cos(a * Mathf.PI);
                float prof = Mathf.Lerp(rockProfile, humpProfile, gentle);
                float baseY = Mathf.Lerp(gq, g0, prof); // the flanks follow the ground under them, the crest the centre's
                float y = baseY + h * prof + h * 0.05f * Mathf.Sin(i * 1.7f + k * 2.3f + ph) * (1f - a) * (1f - gentle) - (1f - prof) * 0.2f;
                ring[k + 1] = new Vector3(q.x, y, q.y);
            }
            ring[0] = ring[1] + Vector3.down * 4f;
            ring[K + 1] = ring[K] + Vector3.down * 4f;
            rings.Add(ring);
            crest.Add(new Vector3(pts[i].x, g0 + h, pts[i].y));
            widths.Add(Mathf.Max(wSteep, wOther));
        }

        // What it covers (other work's decor stays where it is; this is to know what is now inside a wall).
        for (int i = 0; i < n; i += 3)
        {
            Vector3 foot = new Vector3(pts[i].x, crest[i].y - hs[i], pts[i].y);
            float r = Mathf.Min(widths[i] * 0.45f, 8f);
            foreach (Collider c in Physics.OverlapCapsule(foot + Vector3.up * r, foot + Vector3.up * Mathf.Max(r, hs[i] * 0.7f), r, ~0, QueryTriggerInteraction.Ignore))
                if (!IsTerrain(c) && !c.transform.IsChildOf(transform)) Tally(buried, c.transform.root.name == c.name ? c.name : c.transform.root.name + "/" + c.name);
        }

        var mb = new MeshBuilder();
        mb.Sweep(rings, true);
        if (RockPiece(name, mb.ToMesh("Ridge wall " + name)) == null) { wallNotes.Add(name + ": broken mesh"); return; }
        for (int i = 0; i < n; i += 2)
        {
            float r = widths[i] * 0.8f + 2f;
            Occupy(new Vector3(pts[i].x, crest[i].y - hs[i], pts[i].y), r);
            for (float x = pts[i].x - r; x <= pts[i].x + r; x += Half)
                for (float z = pts[i].y - r; z <= pts[i].y + r; z += Half)
                    ridgeCells.Add(Key(x, z));
        }
        nWalls++;
        wallLength += length;

        // Crystals on the steep crest; cairns across each saddle, so the high path reads from below.
        float lastCairn = -99f, along = 0f;
        for (int i = 1; i < n - 1; i++)
        {
            along += Vector2.Distance(pts[i], pts[i - 1]);
            Vector2 tan = (pts[i + 1] - pts[i - 1]).normalized;
            Vector2 side = new Vector2(-tan.y, tan.x);
            if (gs[i] < 0.2f && rng.NextDouble() < 0.28)
                AddMerged(rng.Next(2) == 0 ? DecorShapes.Shape.Needles : DecorShapes.Shape.Shards, crest[i] + Vector3.down * 0.4f, Vector3.up, R(1.4f, 3.4f),
                          organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
            if (gs[i] > 0.9f && along - lastCairn > 4f)
            {
                lastCairn = along;
                for (float s = -widths[i] * 0.85f; s <= widths[i] * 0.85f; s += R(3.2f, 4.6f))
                {
                    Vector2 q = pts[i] + side * s + tan * R(-1.2f, 1.2f);
                    if (Physics.Raycast(new Vector3(q.x, crest[i].y + 6f, q.y), Vector3.down, out RaycastHit hit, crest[i].y + 60f, ~0, QueryTriggerInteraction.Ignore) &&
                        hit.collider.transform.IsChildOf(landGroup))
                        AddMerged(DecorShapes.Shape.Cairn, hit.point + Vector3.down * 0.1f, Vector3.up, R(0.6f, 1.1f),
                                  organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
                }
            }
        }
        wallNotes.Add(name + " " + length.ToString("0") + " m");
    }

    private static Vector2 P(WallPoint w) => new Vector2(w.x, w.z);

    /// <summary>Objects the walls were laid over and that now stick out of a flank (decor, plants, eggs): lifted so
    /// they stand on the wall's surface, as if the ground had always been there. Whole objects move (the smallest
    /// ancestor under 30 m across); terrain, the decor's own pieces and things above 6 m over the old ground stay.
    /// <see cref="Reseated"/> lists each move, so the bake can repeat it in the scene.</summary>
    public static readonly List<(Transform target, Vector3 delta)> Reseated = new List<(Transform, Vector3)>();
    private string reseatNote = "";
    private readonly HashSet<long> ridgeCells = new HashSet<long>();
    private readonly Dictionary<Transform, float> spans = new Dictionary<Transform, float>();

    private void Reseat(Transform ridges)
    {
        Reseated.Clear();
        Transform tutorialRoot = null;
        var scene = gameObject.scene;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != WorldMapTerrain.TutorialRootName) continue;
            tutorialRoot = root.transform;
            break;
        }

        var units = new HashSet<Transform>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.gameObject.scene != scene) continue;
            Transform t = r.transform;
            // The cave's walkable meshes and contents share a separate authored scene root.
            if (t.IsChildOf(transform) || t.IsChildOf(world.transform) ||
                (tutorialRoot != null && t.IsChildOf(tutorialRoot))) continue;
            Vector3 c = r.bounds.center;
            if (!ridgeCells.Contains(Key(c.x, c.z))) continue; // cheap first test: only cells the walls took
            // Climb to the whole object: the highest ancestor still under 30 m across.
            Transform unit = t;
            while (unit.parent != null && Span(unit.parent) < 30f) unit = unit.parent;
            units.Add(unit);
        }
        int lifted = 0, inside = 0;
        float most = 0f;
        foreach (Transform unit in units)
        {
            Bounds b = Extent(unit);
            if (b.size == Vector3.zero) continue;
            float oldGround = WorldMapTerrain.Height(b.center.x, b.center.z);
            if (b.min.y > oldGround + 6f && b.min.y > TopSurface(new Vector2(b.center.x, b.center.z)) + 6f) continue; // not standing on the ground
            // The wall's surface under the object's middle.
            float top = float.NegativeInfinity;
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 60f, b.center.z), Vector3.down, b.size.y + 120f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.transform.IsChildOf(ridges) && hit.point.y > top) top = hit.point.y;
            if (float.IsNegativeInfinity(top) || top <= b.min.y + 0.25f) continue;
            float lift = top - b.min.y - 0.15f;
            if (lift > b.size.y + 18f) { inside++; continue; } // deep inside a wall: out of sight, left alone
            Vector3 delta = Vector3.up * lift;
            unit.position += delta;
            Reseated.Add((unit, delta));
            lifted++;
            most = Mathf.Max(most, lift);
        }
        Physics.SyncTransforms();
        reseatNote = "lifted " + lifted + " objects onto the walls (up to " + most.ToString("0.0") + " m), " + inside + " left deep inside";
    }

    private float Span(Transform t)
    {
        if (spans.TryGetValue(t, out float s)) return s;
        Bounds b = Extent(t);
        s = Mathf.Max(b.size.x, b.size.z);
        spans[t] = s;
        return s;
    }

    private static Bounds Extent(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
