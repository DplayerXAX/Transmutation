using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Mid-height landforms and tall flora for Scene_World's open belts (2026-12-05 round 4: "still no medium-to-tall
/// structures, terrain, plants and decor; look at it as a terrain designer"). Laid out zone by zone, each zone with
/// one hero form, supporting forms and a planting that is dense at its heart and thins out:
///   - West "Rib Spurs": rock spurs running off the west wall with tall groves in the valleys between, and an arch.
///   - South-west "Hoodoo Field": three clusters of banded rock spires around a flat-topped butte planted on top.
///   - South-east "Lantern Grove": the densest stand of tall flora, with a butte and two low spurs at its edge.
///   - East "Arch Gate": a big arch flanked by spurs and spires.
///   - North-east: spires and a scattering of tall flora on the mountain foot.
///   - Everywhere: boulder talus where flat ground meets a slope, and a light scatter of tall flora between zones.
/// Rock forms use the terrain's own material and colliders (terrain layer), so they read as part of the ground; the
/// colour comes from flora and small crystal/moss accents. Sightlines from spawn to the island, the basin and the
/// flower field are kept free of tall pieces. <see cref="UseLandforms"/> = false leaves them out.
/// </summary>
public sealed partial class WorldScaleDecor
{
    /// <summary>False: no landforms or tall flora (the round 3 decor only).</summary>
    public static bool UseLandforms = true;

    /// <summary>The hero landforms built this run (arches, buttes): name, ground centre, size across, height and the side
    /// to see them from (toward the middle of the map). Read by the capture batch to frame them.</summary>
    public static readonly List<(string name, Vector3 centre, float size, float height, Vector2 viewSide)> Heroes =
        new List<(string, Vector3, float, float, Vector2)>();

    private Material rock;
    // Coloured strata for the rock forms (rose, teal, amber): the terrain's own contour shader with a dusky body,
    // coloured lines and facet shading, so spurs, arches and buttes stand apart from the near-black ground and mountains.
    private Material[] rockTints;
    private Material rockNow;
    private Material[] barkTints;
    // Tall flora and boulders, merged per 64 m cell and material (always drawn: they are what the eye measures by).
    private readonly Dictionary<(long cell, Material material), List<CombineInstance>> treeCells = new Dictionary<(long, Material), List<CombineInstance>>();
    private readonly Dictionary<long, List<CombineInstance>> boulderCells = new Dictionary<long, List<CombineInstance>>();
    private Transform landGroup, colliderGroup;
    private int nRidges, nArches, nSpires, nButtes, nTrees, nBoulders;
    private readonly List<string> landNotes = new List<string>();
    private readonly Dictionary<string, int> ridgeWhy = new Dictionary<string, int>();

    private struct Zone { public string name; public Vector2 centre; public float radius; }

    // Zones sit on the flat floor (about 5 m) next to the mountain foot, read off the survey's height map: the west
    // belt (x -215..-150), the strip under the south wall (z -170..-215), the east belt (x 175..240) and two pockets.
    // The middle is the spawn forest, the flower field, the basin, the Goo plain and the island; the north is the ruins'.
    private static readonly Zone West = new Zone { name = "Rib Spurs", centre = new Vector2(-188f, 45f), radius = 60f };
    private static readonly Zone SouthWest = new Zone { name = "Hoodoo Field", centre = new Vector2(-110f, -192f), radius = 38f };
    private static readonly Zone SouthEast = new Zone { name = "Lantern Grove", centre = new Vector2(130f, -205f), radius = 36f };
    private static readonly Zone East = new Zone { name = "Arch Gate", centre = new Vector2(192f, -72f), radius = 45f };
    private static readonly Zone NorthEast = new Zone { name = "North-east pocket", centre = new Vector2(190f, 115f), radius = 38f };
    private static readonly Zone[] Zones = { West, SouthWest, SouthEast, East, NorthEast };

    // Views to keep open: nothing over 10 m within 22 m of these lines.
    private static readonly (Vector2 a, Vector2 b)[] Sightlines =
    {
        (WorldMapTerrain.Spawn, new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z)),
        (WorldMapTerrain.Spawn, WorldMapTerrain.MushroomCentre),
        (WorldMapTerrain.SpawnExit, WorldMapTerrain.FlowerCentre),
    };

    private bool InSightline(Vector2 p)
    {
        foreach (var (a, b) in Sightlines)
            if (WorldMapTerrain.Distance(p, a, b, out _) < 22f) return true;
        return false;
    }

    /// <summary>Hero forms (arches, buttes) stand on the open floor (about 5 m), not up a mountainside where they vanish.</summary>
    private const float FloorTop = 20f;

    private bool TallSpot(Vector2 p, float margin) => !Excluded(p, margin, true) && !InSightline(p);

    private Vector2 InZone(Zone z, float spread = 1f)
    {
        float a = R(0f, Mathf.PI * 2f), d = z.radius * spread * Mathf.Sqrt((float)rng.NextDouble());
        return z.centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
    }

    private IEnumerator Landforms(List<string> log)
    {
        MakeLandMaterials();
        Heroes.Clear();
        landGroup = new GameObject("Landforms").transform;
        landGroup.SetParent(transform, false);
        colliderGroup = new GameObject("Tall flora colliders").transform;
        colliderGroup.SetParent(landGroup, false);

        // Hero forms first, so they get the best ground.
        Arch(East, 30f, 42f, 20f, 30f);
        Arch(West, 24f, 34f, 16f, 24f);
        Arch(SouthWest, 16f, 24f, 11f, 16f);
        Arch(NorthEast, 20f, 30f, 14f, 20f);
        Arch(SouthEast, 18f, 26f, 12f, 18f);
        if (Slice()) yield return null;
        Butte(West, 11f, 15f, 14f, 20f);
        Butte(East, 10f, 14f, 12f, 18f);
        Butte(NorthEast, 9f, 12f, 10f, 15f);
        if (Slice()) yield return null;

        rockNow = RockFor(West);
        // West spurs: start on the west wall's foot (16-40 m up) and run out onto the floor, fanning a little.
        for (int i = 0, tries = 0; i < 7 && tries < 1500; tries++)
        {
            var start = new Vector2(R(-245f, -212f), R(-40f, 130f));
            Vector2 dir = Rotate(new Vector2(1f, 0f), R(-25f, 25f) + (start.y - 45f) * -0.12f);
            if (Ridge(start, dir, R(25f, 60f), R(9f, 17f))) i++;
        }
        rockNow = RockFor(East);
        // East spurs the same way off the east wall.
        for (int i = 0, tries = 0; i < 4 && tries < 1000; tries++)
        {
            var start = new Vector2(R(222f, 248f), R(-150f, 20f));
            Vector2 dir = Rotate(new Vector2(-1f, 0f), R(-25f, 25f));
            if (Ridge(start, dir, R(22f, 48f), R(8f, 15f))) i++;
        }
        rockNow = RockFor(SouthWest);
        // South spurs off the south wall's foot, west of the Goo plain, running north.
        for (int i = 0, tries = 0; i < 3 && tries < 800; tries++)
        {
            var start = new Vector2(R(-205f, -70f), R(-222f, -200f));
            Vector2 dir = Rotate(new Vector2(0f, 1f), R(-30f, 30f));
            if (Ridge(start, dir, R(22f, 45f), R(7f, 13f))) i++;
        }
        if (Slice()) yield return null;
        // Supporting spurs at the other zones' edges.
        foreach (var (z, n) in new[] { (SouthEast, 1), (SouthWest, 1), (NorthEast, 1) })
            for (int i = 0, tries = 0; i < n && tries < 200; tries++)
            {
                rockNow = RockFor(z);
                Vector2 start = InZone(z, 1.1f);
                Vector2 outward = (start - z.centre).normalized;
                if (outward.sqrMagnitude < 0.5f) continue;
                Vector2 dir = Rotate(new Vector2(-outward.y, outward.x), R(-35f, 35f));
                if (Ridge(start, dir, R(28f, 55f), R(6f, 12f))) i++;
            }
        if (Slice()) yield return null;

        rockNow = RockFor(SouthWest);
        // Hoodoo clusters: a tall central spire with lower ones round it.
        for (int c = 0, tries = 0; c < 3 && tries < 200; tries++)
        {
            Vector2 centre = InZone(SouthWest, 0.95f);
            if (!TallSpot(centre, 6f)) continue;
            int made = 0;
            if (Spire(centre, R(30f, 42f), true)) made++;
            for (int k = 0; k < 14 && made < 9; k++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(7f, 22f);
                if (Spire(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, R(10f, 26f) * Mathf.Lerp(1f, 0.6f, d / 22f), rng.Next(2) == 0)) made++;
            }
            if (made > 2) c++;
        }
        foreach (var (z, n) in new[] { (East, 7), (NorthEast, 10), (SouthEast, 4), (West, 4) })
        {
            rockNow = RockFor(z);
            for (int i = 0, tries = 0; i < n && tries < 120; tries++)
                if (Spire(InZone(z, 1f), R(12f, 30f), rng.Next(3) == 0)) i++;
        }
        if (Slice()) yield return null;

        // Tall flora: dense at each grove's heart, thinning outward (probability falls with distance).
        Grove(West, 60, 0.6f);
        if (Slice()) yield return null;
        Grove(East, 45, 0.6f);
        if (Slice()) yield return null;
        Grove(SouthEast, 30, 0.7f);
        Grove(SouthWest, 18, 1f);
        Grove(NorthEast, 22, 0.8f);
        if (Slice()) yield return null;
        // A light scatter between the zones, so groves don't end at a hard line.
        for (int i = 0, tries = 0; i < 45 && tries < 3000; tries++)
        {
            var p = new Vector2(R(-262f, 262f), R(-300f, 290f));
            float near = float.MaxValue;
            foreach (Zone z in Zones) near = Mathf.Min(near, Vector2.Distance(p, z.centre) - z.radius);
            if (near < 0f || rng.NextDouble() > Mathf.Exp(-near / 60f)) continue;
            if (Tree(p, R(7f, 15f))) i++;
        }
        if (Slice()) yield return null;

        // Talus: boulders gathered where flat ground breaks into a slope, all round the world.
        for (int i = 0, tries = 0; i < 70 && tries < 6000; tries++)
        {
            var p = new Vector2(R(-265f, 265f), R(-305f, 300f));
            if (Excluded(p, 0f, false) || !FootOfSlope(p, out Vector2 up)) continue;
            if (Talus(p, up)) i++;
            if (Slice()) yield return null;
        }

        landNotes.Add("spur misses: " + Reasons(ridgeWhy));
        FlushLandforms();
        log.Add("landforms: " + nArches + " arches, " + nButtes + " buttes, " + nRidges + " spurs, " + nSpires + " spires, " +
                nTrees + " tall flora, " + nBoulders + " boulders (" + string.Join("; ", landNotes) + ")");
    }

    private static void Tally(Dictionary<string, int> why, string reason)
    {
        why.TryGetValue(reason, out int n);
        why[reason] = n + 1;
    }

    private static string Reasons(Dictionary<string, int> why)
    {
        var list = new List<KeyValuePair<string, int>>(why);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        var parts = new List<string>();
        for (int i = 0; i < list.Count && i < 5; i++) parts.Add(list[i].Key + " x" + list[i].Value);
        return string.Join(", ", parts);
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // ---------------- Rock forms ----------------

    /// <summary>A mesh with a NaN or infinite corner crashes culling: never hand one to a renderer.</summary>
    private static bool Finite(Mesh mesh)
    {
        Bounds b = mesh.bounds;
        float sum = b.center.x + b.center.y + b.center.z + b.extents.x + b.extents.y + b.extents.z;
        return !float.IsNaN(sum) && !float.IsInfinity(sum) && b.extents.magnitude < 2000f;
    }

    private GameObject RockPiece(string name, Mesh mesh)
    {
        if (!Finite(mesh)) { UnityEngine.Debug.LogWarning("World Scale Decor: skipped a broken landform mesh (" + name + ")"); Destroy(mesh); return null; }
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(landGroup, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = rockNow != null ? rockNow : rock;
        go.layer = TerrainLayer;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    /// <summary>A hogback spur: an asymmetric rock blade following a gently curving line, tallest a fifth of the way along.</summary>
    private bool Ridge(Vector2 start, Vector2 dir, float length, float height)
    {
        int n = Mathf.Max(10, Mathf.RoundToInt(length / 2.5f));
        float bend = R(-0.45f, 0.45f), wiggle = R(0.03f, 0.08f), ph = R(0f, 6.28f);
        var pts = new Vector2[n];
        var ground = new float[n];
        var hs = new float[n];
        var ws = new float[n];
        Vector2 p = start, d = dir.normalized;
        float step = length / (n - 1);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            pts[i] = p;
            if (!TallSpot(p, 3f)) { Tally(ridgeWhy, "excluded"); return false; }
            if (!Ground(p, out Vector3 g, out _)) { Tally(ridgeWhy, "no ground"); return false; }
            ground[i] = g.y;
            float shape = Mathf.SmoothStep(0f, 1f, t / 0.15f) * (1f - 0.7f * Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f));
            // Saddles and knobs along the crest.
            shape *= 1f + 0.22f * Mathf.Sin(t * 17f + ph) + 0.1f * Mathf.Sin(t * 41f + ph * 2f);
            hs[i] = Mathf.Max(0.6f, height * shape);
            ws[i] = hs[i] * R(0.55f, 0.75f) + 1.5f;
            if (WorldMapTerrain.OverlapsBasiltRavine(p, ws[i] * 1.1f)) { Tally(ridgeWhy, "Basilt ravine"); return false; }
            d = Rotate(d, bend * Mathf.Rad2Deg / n + Mathf.Sin(t * 9f + ph) * wiggle * Mathf.Rad2Deg / 4f);
            p += d * step;
        }
        for (int i = 0; i < n; i += 2)
            if (!Clear(new Vector3(pts[i].x, ground[i], pts[i].y), hs[i], Mathf.Max(ws[i] * 0.55f, 2f))) { Tally(ridgeWhy, clearFail); return false; }

        // Cross-section: two buried feet, then a crest profile that is steep on one side and gentle on the other.
        const int K = 11;
        float steep = rng.Next(2) == 0 ? 1f : -1f;
        var mb = new MeshBuilder();
        var rings = new List<Vector3[]>();
        for (int i = 0; i < n; i++)
        {
            Vector2 tan = (pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
            var side = new Vector3(-tan.y, 0f, tan.x);
            var c = new Vector3(pts[i].x, ground[i], pts[i].y);
            var ring = new Vector3[K + 2];
            float endTaper = Mathf.Min(1f, Mathf.Min(i, n - 1 - i) / 2f) * 0.8f + 0.2f;
            for (int k = 0; k < K; k++)
            {
                float across = Mathf.Lerp(-1f, 1f, k / (float)(K - 1));
                float a = Mathf.Abs(across);
                float y = hs[i] * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Min(a, 1f), 1.6f)), 0.9f);
                float x = across * ws[i] * (across * steep > 0f ? 0.55f : 1f) * endTaper;
                y += hs[i] * 0.07f * Mathf.Sin(i * 1.7f + k * 2.3f + ph) * (1f - a);
                x += ws[i] * 0.06f * Mathf.Sin(i * 2.9f + k * 1.3f);
                ring[k + 1] = c + side * x + Vector3.up * y;
            }
            ring[0] = ring[1] + Vector3.down * 4f;
            ring[K + 1] = ring[K] + Vector3.down * 4f;
            rings.Add(ring);
        }
        mb.Sweep(rings, true);
        RockPiece("Spur " + nRidges, mb.ToMesh("Landform spur"));
        for (int i = 0; i < n; i += 2) Occupy(new Vector3(pts[i].x, ground[i], pts[i].y), ws[i] * 0.8f + 2f);

        // Colour on the rock: crystals along the crest, moss and polyps at its feet.
        for (int i = 2; i < n - 2; i++)
        {
            Vector2 tan = (pts[i + 1] - pts[i - 1]).normalized;
            var side = new Vector3(-tan.y, 0f, tan.x);
            if (rng.NextDouble() < 0.35)
            {
                Vector3 crest = new Vector3(pts[i].x, ground[i] + hs[i] * 0.97f, pts[i].y);
                AddMerged(rng.Next(2) == 0 ? DecorShapes.Shape.Needles : DecorShapes.Shape.Shards, crest, Vector3.up, R(1.2f, 3f),
                          organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
            }
            if (rng.NextDouble() < 0.4)
            {
                float sgn = rng.Next(2) == 0 ? 1f : -1f;
                Vector2 q = pts[i] + new Vector2(side.x, side.z) * sgn * (ws[i] * (sgn * steep > 0f ? 0.55f : 1f) + R(0.5f, 2.5f));
                if (Ground(q, out Vector3 gq, out Vector3 nq) && Free(gq, 1f))
                    AddMerged(rng.Next(2) == 0 ? DecorShapes.Shape.Creepers : DecorShapes.Shape.Polyps, gq, nq, R(0.8f, 2.2f),
                              organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
            }
        }
        nRidges++;
        return true;
    }

    /// <summary>A natural arch in a zone: two buried legs and a span that thins at its crown. Walkable underneath.</summary>
    private void Arch(Zone z, float spanMin, float spanMax, float heightMin, float heightMax)
    {
        rockNow = RockFor(z);
        var why = new Dictionary<string, int>();
        for (int tries = 0; tries < 600; tries++)
        {
            // Start in the zone's heart and widen the search if it is crowded.
            Vector2 c = InZone(z, 0.9f + tries / 600f * 0.4f);
            float span = R(spanMin, spanMax), height = R(heightMin, heightMax);
            Vector2 d = Rotate(Vector2.right, R(0f, 180f));
            Vector2 a2 = c - d * span * 0.5f, b2 = c + d * span * 0.5f;
            bool ok = true;
            var grounds = new float[7];
            for (int k = 0; k < 7 && ok; k++)
            {
                Vector2 q = Vector2.Lerp(a2, b2, k / 6f);
                if (!TallSpot(q, 2f)) { Tally(why, "excluded"); ok = false; }
                else if (!Ground(q, out Vector3 g, out Vector3 nrm)) { Tally(why, "no ground"); ok = false; }
                else if ((k == 0 || k == 6) && nrm.y < 0.45f) { Tally(why, "steep"); ok = false; }
                else if (g.y > FloorTop) { Tally(why, "on the mountain"); ok = false; }
                else grounds[k] = g.y;
            }
            if (!ok) continue;
            float lowA = LowestUnder(a2, 4f), lowB = LowestUnder(b2, 4f);
            if (float.IsNaN(lowA) || float.IsNaN(lowB)) { Tally(why, "no ground"); continue; }
            float top = Mathf.Max(grounds[0], grounds[3], grounds[6]) + height;
            float legR = R(4.5f, 6.5f) * span / 40f + 1.5f, crownR = legR * R(0.5f, 0.65f);
            bool clear = Clear(new Vector3(a2.x, lowA, a2.y), height, legR) && Clear(new Vector3(b2.x, lowB, b2.y), height, legR);
            for (int k = 1; k < 6 && clear; k++)
            {
                Vector2 q = Vector2.Lerp(a2, b2, k / 6f);
                clear = Clear(new Vector3(q.x, grounds[k], q.y), top - grounds[k] + crownR, crownR);
            }
            if (!clear) { Tally(why, clearFail); continue; }
            var path = new List<Vector3>();
            const int N = 44;
            float lean = R(-0.12f, 0.12f) * span;
            var sideDir = new Vector3(-d.y, 0f, d.x);
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1), th = t * Mathf.PI;
                Vector2 q = Vector2.Lerp(a2, b2, 0.5f - 0.5f * Mathf.Cos(th) * 1.04f);
                float baseY = Mathf.Lerp(lowA, lowB, t) - 5f;
                float y = baseY + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.7f) * (top - baseY);
                path.Add(new Vector3(q.x, y, q.y) + sideDir * (Mathf.Sin(th) * lean * 0.3f));
            }
            var mb = new MeshBuilder();
            mb.Tube(path, t => Mathf.Lerp(legR, crownR, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 1.5f)), 16, 0.16f, rng, 0f, 1f);
            RockPiece("Arch " + z.name, mb.ToMesh("Landform arch"));
            Occupy(new Vector3(a2.x, lowA, a2.y), legR + 3f);
            Occupy(new Vector3(b2.x, lowB, b2.y), legR + 3f);
            Occupy(new Vector3(c.x, grounds[3], c.y), span * 0.35f);
            // Hanging creepers and polyps on the arch's feet.
            for (int k = 0; k < 6; k++)
            {
                Vector2 foot = (k % 2 == 0 ? a2 : b2) + Rotate(Vector2.right, R(0f, 360f)) * (legR + R(0.5f, 3f));
                if (Ground(foot, out Vector3 gq, out Vector3 nq) && Free(gq, 1.2f))
                    AddMerged(rng.Next(2) == 0 ? DecorShapes.Shape.Fronds : DecorShapes.Shape.Polyps, gq, nq, R(1.2f, 3f),
                              organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
            }
            Vector2 face = new Vector2(sideDir.x, sideDir.z);
            if (Vector2.Dot(face, -c) < 0f) face = -face;
            Heroes.Add(("arch_" + nArches, new Vector3(c.x, grounds[3], c.y), span, height, face));
            nArches++;
            landNotes.Add("arch " + z.name + " at " + c.ToString("0") + " span " + span.ToString("0") + " m, " + height.ToString("0") + " m high");
            return;
        }
        landNotes.Add("no room for the " + z.name + " arch (" + Reasons(why) + ")");
    }

    /// <summary>A banded rock spire (hoodoo), slightly bowed, optionally with a wide caprock.</summary>
    private bool Spire(Vector2 p, float height, bool cap)
    {
        if (!TallSpot(p, 2f)) return false;
        float r0 = Mathf.Clamp(height * R(0.1f, 0.15f), 1.2f, 6f);
        float low = LowestUnder(p, r0 * 1.2f);
        if (float.IsNaN(low) || !Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.7f || g.y - low > r0 * 1.5f) return false;
        var foot = new Vector3(p.x, low - r0 * 0.6f, p.y);
        if (!Clear(foot, height + r0 * 2f, r0 * (cap ? 2.4f : 1.2f))) return false;
        Vector3 bow = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(0.02f, 0.07f) * height;
        var path = new List<Vector3>();
        for (int i = 0; i < 26; i++)
        {
            float t = i / 25f;
            path.Add(foot + Vector3.up * (t * (height + r0 * 0.6f)) + bow * Mathf.Sin(t * Mathf.PI * 0.8f));
        }
        int bands = rng.Next(3, 7);
        float ph = R(0f, 6.28f), neck = R(0.32f, 0.55f);
        float Radius(float t) => r0 * Mathf.Lerp(1f, neck, Mathf.Pow(t, 0.9f)) * (1f + 0.5f * Mathf.Exp(-t * 12f))
                                 * (1f + 0.16f * Mathf.Sin(t * bands * Mathf.PI * 2f + ph));
        var mb = new MeshBuilder();
        mb.Tube(path, Radius, 14, 0.12f, rng, 0f, 1f);
        Vector3 top = path[path.Count - 1];
        if (cap) mb.Lens(top + Vector3.up * r0 * 0.2f, Vector3.up, Radius(1f) * R(2.2f, 3.2f), r0 * R(0.45f, 0.7f), rng);
        RockPiece("Spire " + nSpires, mb.ToMesh("Landform spire"));
        Occupy(foot, r0 * (cap ? 2.4f : 1.6f) + 1f);
        for (int k = 0; k < 2; k++)
        {
            Vector2 q = p + Rotate(Vector2.right, R(0f, 360f)) * (r0 * 1.6f + R(0.4f, 1.5f));
            if (rng.NextDouble() < 0.6 && Ground(q, out Vector3 gq, out Vector3 nq) && Free(gq, 1f))
                AddMerged(rng.Next(2) == 0 ? DecorShapes.Shape.Polyps : DecorShapes.Shape.Creepers, gq, nq, R(1f, 2.4f),
                          organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
        }
        nSpires++;
        return true;
    }

    /// <summary>A flat-topped butte with stepped, outward-sloping sides; tall flora and colour planted on its top.</summary>
    private void Butte(Zone z, float rMin, float rMax, float hMin, float hMax)
    {
        rockNow = RockFor(z);
        var why = new Dictionary<string, int>();
        for (int tries = 0; tries < 500; tries++)
        {
            Vector2 c = InZone(z, 0.85f + tries / 500f * 0.4f);
            float rt = R(rMin, rMax), h = R(hMin, hMax);
            if (!TallSpot(c, 6f)) { Tally(why, "excluded"); continue; }
            float low = LowestUnder(c, rt * 1.35f);
            if (float.IsNaN(low) || !Ground(c, out Vector3 g, out _)) { Tally(why, "no ground"); continue; }
            float high = g.y;
            for (int k = 0; k < 6; k++)
                if (Ground(c + Rotate(Vector2.right, k * 60f) * rt * 1.35f, out Vector3 gk, out _)) high = Mathf.Max(high, gk.y);
            if (high - low > h * 1.1f) { Tally(why, "uneven"); continue; }
            if (high > FloorTop) { Tally(why, "on the mountain"); continue; }
            if (!Clear(new Vector3(c.x, low, c.y), h, rt * 1.15f)) { Tally(why, clearFail); continue; }
            float topY = high + h;
            float a1 = R(0f, 6.28f), a2 = R(0f, 6.28f), a3 = R(0f, 6.28f);
            float Edge(float th) => rt * (1f + 0.16f * Mathf.Sin(3f * th + a1) + 0.09f * Mathf.Sin(5f * th + a2) + 0.05f * Mathf.Sin(9f * th + a3));
            const int Sides = 56, Levels = 12;
            var rings = new List<Vector3[]>();
            int terraces = rng.Next(2, 4);
            for (int l = 0; l <= Levels; l++)
            {
                float f = l / (float)Levels;
                float y = Mathf.Lerp(low - 3f, topY, f);
                // Wider at the foot, with a couple of steps on the way up; a crisp lip at the top.
                float widen = 1f + 0.45f * Mathf.Pow(1f - f, 1.6f) + 0.07f * Mathf.Floor((1f - f) * terraces) / terraces;
                var ring = new Vector3[Sides];
                for (int j = 0; j < Sides; j++)
                {
                    float th = j / (float)Sides * Mathf.PI * 2f;
                    float r = Edge(th) * widen * (1f + 0.05f * Mathf.Sin(th * 13f + l * 1.9f));
                    ring[j] = new Vector3(c.x + Mathf.Cos(th) * r, y + (l == Levels ? 0.4f * Mathf.Sin(th * 7f + a1) : 0f), c.y + Mathf.Sin(th) * r);
                }
                rings.Add(ring);
            }
            var mb = new MeshBuilder();
            mb.Ring(rings, new Vector3(c.x, topY + 0.6f, c.y));
            RockPiece("Butte " + z.name, mb.ToMesh("Landform butte"));
            Occupy(new Vector3(c.x, low, c.y), rt * 1.5f);
            // Planting on top: a few tall flora and bright clumps, kept back from the lip.
            int trees = rng.Next(3, 6);
            for (int k = 0; k < trees; k++)
            {
                Vector2 q = c + Rotate(Vector2.right, R(0f, 360f)) * rt * R(0f, 0.55f);
                TreeAt(new Vector3(q.x, topY, q.y), R(7f, 14f));
            }
            for (int k = 0; k < 10; k++)
            {
                Vector2 q = c + Rotate(Vector2.right, R(0f, 360f)) * rt * R(0.1f, 0.75f);
                AddMerged(MediumShapes[rng.Next(MediumShapes.Length)], new Vector3(q.x, topY, q.y), Vector3.up, R(1f, 3f),
                          organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
            }
            Heroes.Add(("butte_" + nButtes, new Vector3(c.x, low, c.y), rt * 2f, h, (-c).normalized));
            nButtes++;
            landNotes.Add("butte " + z.name + " at " + c.ToString("0") + " top " + (rt * 2f).ToString("0") + " m across, " + h.ToString("0") + " m high");
            return;
        }
        landNotes.Add("no room for the " + z.name + " butte (" + Reasons(why) + ")");
    }

    /// <summary>True where flat ground meets a rise (a slope 6-30 m higher within 14 m); up is the way the slope climbs.</summary>
    private bool FootOfSlope(Vector2 p, out Vector2 up)
    {
        up = Vector2.zero;
        if (!Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.85f) return false;
        float best = 0f;
        for (int k = 0; k < 8; k++)
        {
            Vector2 dir = Rotate(Vector2.right, k * 45f);
            float h = TopSurface(new Vector2(p.x + dir.x * 14f, p.y + dir.y * 14f));
            if (h - g.y > best) { best = h - g.y; up = dir; }
        }
        return best > 6f && best < 30f;
    }

    /// <summary>A spill of boulders at a slope's foot, biggest against the slope.</summary>
    private bool Talus(Vector2 p, Vector2 up)
    {
        int count = rng.Next(3, 9), made = 0;
        var taken = new List<(Vector2 at, float r)>();
        for (int k = 0; k < count; k++)
        {
            float along = R(-9f, 9f), outward = R(0f, 8f);
            Vector2 q = p + new Vector2(-up.y, up.x) * along - up * outward;
            float r = R(1.2f, 4.5f) * Mathf.Lerp(1f, 0.45f, outward / 8f);
            if (Excluded(q, r, false) || !Ground(q, out Vector3 g, out _)) continue;
            float low = LowestUnder(q, r * 0.8f);
            if (float.IsNaN(low)) continue;
            var centre = new Vector3(q.x, low + r * R(0.15f, 0.4f), q.y);
            bool apart = true;
            foreach (var (at, rr) in taken) if (Vector2.Distance(at, q) < (rr + r) * 0.8f) apart = false;
            if (!apart || !Free(new Vector3(q.x, low, q.y), r * 2f)) continue;
            taken.Add((q, r));
            var mb = new MeshBuilder();
            mb.Blob(centre, r, R(0.5f, 0.85f), rng);
            long key = ((long)Mathf.FloorToInt(q.x / 64f) << 32) ^ (uint)Mathf.FloorToInt(q.y / 64f);
            if (!boulderCells.TryGetValue(key, out var list)) boulderCells[key] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = mb.ToMesh("Boulder"), transform = Matrix4x4.identity });
            if (rng.NextDouble() < 0.35 && Ground(q - up * (r + 0.8f), out Vector3 gm, out Vector3 nm))
                AddMerged(rng.Next(2) == 0 ? DecorShapes.Shape.Pebbles : DecorShapes.Shape.Creepers, gm, nm, R(0.6f, 1.6f),
                          organicTints[rng.Next(organicTints.Length)], stoneTints[rng.Next(stoneTints.Length)]);
            made++;
            nBoulders++;
        }
        foreach (var (at, _) in taken) busy.Add(Key(at.x, at.y));
        return made > 0;
    }

    // ---------------- Tall flora ----------------

    private void Grove(Zone z, int count, float core)
    {
        for (int i = 0, tries = 0; i < count && tries < count * 40; tries++)
        {
            Vector2 p = InZone(z, 1.15f);
            float d = Vector2.Distance(p, z.centre) / z.radius;
            // Full density inside the core, then a soft fall-off to the zone's edge.
            if (d > core && rng.NextDouble() > Mathf.Exp(-(d - core) * 3.5f)) continue;
            float height = R(9f, 26f) * Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(d));
            if (Tree(p, height)) i++;
        }
    }

    private bool Tree(Vector2 p, float height)
    {
        if (height > 10f ? !TallSpot(p, 1f) : Excluded(p, 1f, false)) return false;
        if (!Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.8f) return false;
        float trunk = Mathf.Max(0.28f, height * R(0.025f, 0.04f));
        float low = LowestUnder(p, trunk * 1.6f);
        if (float.IsNaN(low)) return false;
        var foot = new Vector3(p.x, low, p.y);
        // Trunk column, then the crown's reach (about a fifth of the height) higher up.
        if (!Clear(foot, height, trunk * 2f) || !Clear(foot + Vector3.up * height * 0.55f, height * 0.5f, height * 0.17f)) return false;
        TreeAt(foot, height);
        return true;
    }

    /// <summary>One tall plant: a stalk with a cap, weeping strands or a halo (Colossus), or a candelabra of pods.</summary>
    private void TreeAt(Vector3 foot, float height)
    {
        float trunk = Mathf.Max(0.28f, height * R(0.025f, 0.04f));
        Material bark = barkTints[rng.Next(barkTints.Length)];
        Material crownMat = organicTints[rng.Next(organicTints.Length)];
        Mesh body, crown;
        Vector3 top;
        int kind = rng.Next(5);
        if (kind < 3)
        {
            Vector3 lean = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
            body = Colossus(foot + Vector3.down * trunk * 0.8f, lean, height, trunk, kind == 0 ? 0 : kind == 1 ? 1 : rng.Next(3), out crown, out top);
        }
        else body = Candelabra(foot + Vector3.down * trunk * 0.8f, height, trunk, out crown, out top);
        AddTreeMesh(body, bark, foot);
        if (crown != null) AddTreeMesh(crown, crownMat, foot);
        // Collider on the lower trunk, so the player bumps into it.
        var col = new GameObject("Trunk");
        col.transform.SetParent(colliderGroup, false);
        Vector3 mid = Vector3.Lerp(foot, top, 0.25f);
        col.transform.SetPositionAndRotation(mid, Quaternion.FromToRotation(Vector3.up, (top - foot).normalized));
        var capsule = col.AddComponent<CapsuleCollider>();
        capsule.radius = trunk * 1.1f;
        capsule.height = Mathf.Max(trunk * 2.2f, (top - foot).magnitude * 0.5f);
        // Only a footprint (not whole busy cells), so small clumps may still gather round the trunk.
        placed.Add((foot, Mathf.Max(trunk * 3f, 2.5f)));
        nTrees++;
    }

    private void AddTreeMesh(Mesh mesh, Material mat, Vector3 at)
    {
        if (!Finite(mesh)) { Destroy(mesh); return; }
        long key = ((long)Mathf.FloorToInt(at.x / 64f) << 32) ^ (uint)Mathf.FloorToInt(at.z / 64f);
        if (!treeCells.TryGetValue((key, mat), out var list)) treeCells[(key, mat)] = list = new List<CombineInstance>();
        list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
    }

    /// <summary>A trunk that splits into 3-6 upturned branches, each ending in a swollen pod.</summary>
    private Mesh Candelabra(Vector3 foot, float height, float trunk, out Mesh crown, out Vector3 top)
    {
        float split = R(0.45f, 0.62f);
        Vector3 bow = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(0.02f, 0.06f) * height;
        var path = new List<Vector3>();
        for (int i = 0; i < 20; i++)
        {
            float t = i / 19f;
            path.Add(foot + Vector3.up * (t * height * split) + bow * Mathf.Sin(t * 2f));
        }
        top = path[path.Count - 1];
        var body = new MeshBuilder();
        body.Tube(path, t => trunk * Mathf.Lerp(1f, 0.7f, t) * (1f + 0.6f * Mathf.Exp(-t * 14f)), 12, 0.08f, rng, 0f, split);
        var c = new MeshBuilder();
        int branches = rng.Next(3, 7);
        float spin = R(0f, 360f);
        for (int b = 0; b < branches; b++)
        {
            Vector3 outDir = Quaternion.Euler(0f, spin + b * 360f / branches + R(-20f, 20f), 0f) * Vector3.forward;
            float reach = height * R(0.12f, 0.24f), rise = height * (1f - split) * R(0.55f, 1f);
            var br = new List<Vector3>();
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                br.Add(top + outDir * (reach * Mathf.Sin(t * Mathf.PI * 0.5f)) + Vector3.up * (rise * t * t));
            }
            float w = trunk * 0.6f;
            body.Tube(br, t => w * (1f - 0.4f * t), 8, 0.06f, rng, split, 0.95f);
            float pod = Mathf.Max(0.5f, height * R(0.04f, 0.07f));
            c.Lens(br[9] + Vector3.up * pod * 0.4f, Vector3.up, pod, pod * R(1.1f, 1.6f), rng);
        }
        crown = c.ToMesh("Candelabra pods");
        return body.ToMesh("Candelabra");
    }

    // ---------------- Materials and merging ----------------

    private void MakeLandMaterials()
    {
        // The terrain's own surface material, so rock forms carry the same flowing contour lines as the ground.
        foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.Contains("BlackFlowContours")) { rock = r.sharedMaterial; break; }
        if (rock == null)
            foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial != null) { rock = r.sharedMaterial; break; }
        if (rock == null) rock = stone;
        barkTints = new[]
        {
            Tint(organic, "bark plum", new Color(0.5f, 0.4f, 0.55f), new Color(0.13f, 0.1f, 0.17f)),
            Tint(organic, "bark slate", new Color(0.4f, 0.52f, 0.56f), new Color(0.09f, 0.14f, 0.17f)),
            Tint(organic, "bark bone", new Color(0.78f, 0.74f, 0.66f), new Color(0.24f, 0.22f, 0.24f)),
        };
        foreach (Material m in barkTints) { m.SetFloat("_RingCount", 14f); m.SetFloat("_RingKeep", 0.6f); m.SetFloat("_SwayAmount", 0.25f); }
        rockTints = new[]
        {
            Strata("rose strata", new Color(0.2f, 0.1f, 0.15f), new Color(0.98f, 0.62f, 0.56f), new Color(1f, 0.88f, 0.78f)),
            Strata("teal strata", new Color(0.06f, 0.15f, 0.19f), new Color(0.5f, 0.92f, 0.9f), new Color(0.88f, 1f, 1f)),
            Strata("amber strata", new Color(0.19f, 0.12f, 0.06f), new Color(1f, 0.76f, 0.4f), new Color(1f, 0.95f, 0.8f)),
        };
    }

    private Material Strata(string name, Color body, Color lines, Color dots)
    {
        var m = new Material(rock) { name = "Landform " + name };
        if (!m.HasProperty("_BackgroundColor")) return m;
        m.SetColor("_BackgroundColor", body);
        m.SetColor("_LineColor", lines);
        m.SetColor("_DotColor", dots);
        m.SetFloat("_FacetStrength", 0.5f);
        m.SetFloat("_LineWidth", 0.011f);
        return m;
    }

    /// <summary>Which strata a zone's rock forms wear.</summary>
    private Material RockFor(Zone z)
    {
        if (rockTints == null) return null;
        if (z.name == West.name) return rockTints[0];
        if (z.name == East.name || z.name == NorthEast.name) return rockTints[1];
        return rockTints[2];
    }

    private void FlushLandforms()
    {
        foreach (var kv in treeCells)
        {
            var merged = new Mesh { name = "Tall flora", indexFormat = IndexFormat.UInt32 };
            merged.CombineMeshes(kv.Value.ToArray(), true, true);
            merged.RecalculateBounds();
            foreach (var ci in kv.Value) Destroy(ci.mesh);
            var go = new GameObject("Tall flora", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(landGroup, false);
            go.GetComponent<MeshFilter>().sharedMesh = merged;
            go.GetComponent<MeshRenderer>().sharedMaterial = kv.Key.material;
        }
        foreach (var kv in boulderCells)
        {
            var merged = new Mesh { name = "Talus", indexFormat = IndexFormat.UInt32 };
            merged.CombineMeshes(kv.Value.ToArray(), true, true);
            merged.RecalculateBounds();
            foreach (var ci in kv.Value) Destroy(ci.mesh);
            rockNow = null;
            RockPiece("Talus", merged);
        }
        treeCells.Clear();
        boulderCells.Clear();
    }

    private void DestroyLandMaterials()
    {
        if (barkTints != null) foreach (Material m in barkTints) if (m != null) Destroy(m);
        if (rockTints != null) foreach (Material m in rockTints) if (m != null) Destroy(m);
    }

    private sealed partial class MeshBuilder
    {
        /// <summary>Joins cross-sections (each the same vertex count) into a surface; closeEnds fans both ends shut.</summary>
        public void Sweep(IList<Vector3[]> rings, bool closeEnds)
        {
            int k = rings[0].Length, start = v.Count;
            for (int i = 0; i < rings.Count; i++)
                for (int j = 0; j < k; j++) { v.Add(rings[i][j]); uv.Add(new Vector2(i / (float)(rings.Count - 1), pieceRandom)); }
            for (int i = 0; i < rings.Count - 1; i++)
                for (int j = 0; j < k - 1; j++)
                {
                    int a = start + i * k + j, b = a + 1;
                    tri.Add(a); tri.Add(b); tri.Add(a + k);
                    tri.Add(b); tri.Add(b + k); tri.Add(a + k);
                }
            if (!closeEnds) return;
            for (int e = 0; e < 2; e++)
            {
                Vector3[] ring = rings[e == 0 ? 0 : rings.Count - 1];
                Vector3 centre = Vector3.zero;
                foreach (Vector3 p in ring) centre += p;
                centre /= k;
                int c = v.Count, first = start + (e == 0 ? 0 : (rings.Count - 1) * k);
                v.Add(centre); uv.Add(new Vector2(e, pieceRandom));
                for (int j = 0; j < k - 1; j++)
                {
                    if (e == 0) { tri.Add(c); tri.Add(first + j + 1); tri.Add(first + j); }
                    else { tri.Add(c); tri.Add(first + j); tri.Add(first + j + 1); }
                }
            }
        }

        /// <summary>Closed rings stacked bottom to top (same vertex count), capped at the top with a fan to topCentre.</summary>
        public void Ring(IList<Vector3[]> rings, Vector3 topCentre)
        {
            int k = rings[0].Length, start = v.Count;
            for (int i = 0; i < rings.Count; i++)
                for (int j = 0; j < k; j++) { v.Add(rings[i][j]); uv.Add(new Vector2(i / (float)(rings.Count - 1), pieceRandom)); }
            for (int i = 0; i < rings.Count - 1; i++)
                for (int j = 0; j < k; j++)
                {
                    int a = start + i * k + j, b = start + i * k + (j + 1) % k;
                    tri.Add(a); tri.Add(a + k); tri.Add(b);
                    tri.Add(b); tri.Add(a + k); tri.Add(b + k);
                }
            int c = v.Count, last = start + (rings.Count - 1) * k;
            v.Add(topCentre); uv.Add(new Vector2(1f, pieceRandom));
            for (int j = 0; j < k; j++) { tri.Add(last + j); tri.Add(c); tri.Add(last + (j + 1) % k); }
        }

        /// <summary>A lumpy, squashed rock.</summary>
        public void Blob(Vector3 centre, float radius, float squash, System.Random random)
        {
            const int Rings = 9, Sides = 14;
            int start = v.Count;
            float p1 = (float)random.NextDouble() * 6.28f, p2 = (float)random.NextDouble() * 6.28f, yaw = (float)random.NextDouble() * 360f;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i <= Rings; i++)
            {
                float polar = i / (float)Rings * Mathf.PI;
                for (int j = 0; j < Sides; j++)
                {
                    float az = j / (float)Sides * Mathf.PI * 2f;
                    float bump = 1f + 0.18f * Mathf.Sin(az * 3f + p1) * Mathf.Sin(polar * 2f + p2) + 0.08f * Mathf.Sin(az * 7f + polar * 5f + p1)
                                 + 0.06f * ((float)random.NextDouble() - 0.5f);
                    var local = new Vector3(Mathf.Sin(polar) * Mathf.Cos(az), Mathf.Cos(polar) * squash, Mathf.Sin(polar) * Mathf.Sin(az)) * radius * bump;
                    if (local.y < 0f) local.y *= 1.6f; // a deeper root, so it sits in the ground
                    v.Add(centre + turn * local);
                    uv.Add(new Vector2(1f - i / (float)Rings, pieceRandom));
                }
            }
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = start + i * Sides + j, b = start + i * Sides + (j + 1) % Sides;
                    tri.Add(a); tri.Add(b); tri.Add(a + Sides);
                    tri.Add(b); tri.Add(b + Sides); tri.Add(a + Sides);
                }
        }
    }
}
