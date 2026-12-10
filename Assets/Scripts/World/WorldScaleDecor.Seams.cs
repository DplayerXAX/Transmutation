using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Round 5 of the scale decor (2026-12-06; Daniel: "the seams between regions, mushroom basin to flower field above
/// all, turn too abruptly; not enough decor lines; shape the terrain more"). Works only in the bands between regions,
/// never inside them (the flower field, the basin, the forests and the Goo plain have their own owners):
/// - Swells: low terrain mounds (the terrain's own material and collider, so they read and walk as ground) that turn
///   the flat gap between two regions into rolling ground.
/// - Mixed clumps: an ecotone, where each region's plants and colours drift out and mix; the nearer region wins more often.
/// - Drift lines: winding ribbons of small decor that run from one region to the next, following the fall of the ground,
///   their colour shifting from the first region's palette to the second's.
/// Nothing touches the scene file or the baked terrain.
/// </summary>
public sealed partial class WorldScaleDecor
{
    /// <summary>False: no seam swells, mixed clumps or drift lines (the round 4 look).</summary>
    public static bool UseSeams = true;

    private const float SeamReach = 50f;

    private sealed class Kit
    {
        public string name;
        public Material[] organic, stone;
        public DecorShapes.Shape[] medium, small;
        public float tall = 3.4f; // tallest medium piece; the basin's mushrooms run bigger, bridging the field's flowers and its giant caps
    }

    private sealed class Region
    {
        public string name;
        public Vector2 centre;
        public System.Func<Vector2, float> outside; // metres outside the region (negative inside)
        public Kit kit;
    }

    private Region[] regions;
    // Seam pieces are merged apart from the rest, under their own "Seams" group (the capture hides it for "before").
    private bool toSeams;
    private readonly Dictionary<(long cell, Material material), (List<CombineInstance> list, Vector3 centre)> seamCells =
        new Dictionary<(long, Material), (List<CombineInstance>, Vector3)>();
    private readonly List<Material> seamMaterials = new List<Material>();
    private readonly Dictionary<string, int> seamPairs = new Dictionary<string, int>();
    private int nSwells, nMixed, nMixedPieces, nTrails, nTrailPieces;

    /// <summary>Where seam clumps and drift lines landed, by region pair ("flower field / mushroom basin"); the capture aims its seam views here.</summary>
    public static readonly List<(string pair, Vector3 at)> SeamSpots = new List<(string pair, Vector3 at)>();
    private float trailLength;

    private static float Box(Vector2 p, float x0, float x1, float z0, float z1)
    {
        float dx = Mathf.Max(x0 - p.x, 0f, p.x - x1), dz = Mathf.Max(z0 - p.y, 0f, p.y - z1);
        float outside = Mathf.Sqrt(dx * dx + dz * dz);
        if (outside > 0f) return outside;
        return -Mathf.Min(p.x - x0, x1 - p.x, p.y - z0, z1 - p.y);
    }

    private Material SeamTint(Material from, string name, Color lit, Color shade)
    {
        Material m = Tint(from, name, lit, shade);
        seamMaterials.Add(m);
        return m;
    }

    private void DestroySeamMaterials()
    {
        foreach (Material m in seamMaterials) if (m != null) Destroy(m);
        seamMaterials.Clear();
    }

    private void MakeRegions()
    {
        // Each region's palette, taken from what already grows there: the meadow's violets and ice, the basin's honey
        // and plum, the spawn forest's blue caps, the Goo plain's rose and teal, and the landform zones' strata colours.
        var violet = SeamTint(organic, "violet", new Color(0.62f, 0.45f, 1f), new Color(0.2f, 0.12f, 0.42f));
        var periwinkle = SeamTint(organic, "periwinkle", new Color(0.58f, 0.68f, 1f), new Color(0.15f, 0.2f, 0.45f));
        var honey = SeamTint(organic, "honey", new Color(1f, 0.74f, 0.32f), new Color(0.45f, 0.24f, 0.07f));
        var plum = SeamTint(organic, "plum", new Color(0.72f, 0.42f, 0.7f), new Color(0.27f, 0.1f, 0.26f));
        var frill = SeamTint(organic, "frill orange", new Color(1f, 0.55f, 0.28f), new Color(0.44f, 0.15f, 0.06f));
        var capBlue = SeamTint(organic, "cap blue", new Color(0.45f, 0.78f, 0.95f), new Color(0.08f, 0.24f, 0.36f));
        var plumStone = SeamTint(stone, "plum stone", new Color(0.78f, 0.6f, 0.78f), new Color(0.28f, 0.16f, 0.3f));
        var honeyStone = SeamTint(stone, "honey stone", new Color(0.98f, 0.82f, 0.56f), new Color(0.42f, 0.27f, 0.12f));
        var coral = organicTints[0]; var teal = organicTints[1]; var amber = organicTints[2]; var lilac = organicTints[3]; var rose = organicTints[4];
        var ice = stoneTints[0]; var jade = stoneTints[1]; var sand = stoneTints[2];

        Kit flower = new Kit
        {
            name = "flower field", organic = new[] { violet, periwinkle, lilac }, stone = new[] { ice }, tall = 3f,
            medium = new[] { DecorShapes.Shape.Flower, DecorShapes.Shape.Bladders, DecorShapes.Shape.Fronds, DecorShapes.Shape.Flower },
            small = new[] { DecorShapes.Shape.Flower, DecorShapes.Shape.Polyps, DecorShapes.Shape.Bladders },
        };
        Kit basin = new Kit
        {
            name = "mushroom basin", organic = new[] { honey, plum, frill }, stone = new[] { honeyStone, plumStone }, tall = 7f,
            medium = new[] { DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Creepers, DecorShapes.Shape.Fronds },
            small = new[] { DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Creepers, DecorShapes.Shape.Pebbles },
        };
        Kit forest = new Kit
        {
            name = "spawn forest", organic = new[] { capBlue, teal }, stone = new[] { ice, jade }, tall = 5f,
            medium = new[] { DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Needles, DecorShapes.Shape.Bladders },
            small = new[] { DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Needles, DecorShapes.Shape.Pebbles },
        };
        Kit goo = new Kit
        {
            name = "Goo plain", organic = new[] { rose, teal }, stone = new[] { jade, sand },
            medium = new[] { DecorShapes.Shape.Polyps, DecorShapes.Shape.Bladders, DecorShapes.Shape.Creepers },
            small = new[] { DecorShapes.Shape.Polyps, DecorShapes.Shape.Bladders, DecorShapes.Shape.Pebbles },
        };
        Kit roseStrata = new Kit
        {
            name = "rose strata", organic = new[] { coral, rose }, stone = new[] { sand },
            medium = new[] { DecorShapes.Shape.Shards, DecorShapes.Shape.Cairn, DecorShapes.Shape.Fronds },
            small = new[] { DecorShapes.Shape.Pebbles, DecorShapes.Shape.Shards, DecorShapes.Shape.Polyps },
        };
        Kit tealStrata = new Kit
        {
            name = "teal strata", organic = new[] { teal, capBlue }, stone = new[] { ice, jade },
            medium = new[] { DecorShapes.Shape.Shards, DecorShapes.Shape.Needles, DecorShapes.Shape.Bladders },
            small = new[] { DecorShapes.Shape.Pebbles, DecorShapes.Shape.Needles, DecorShapes.Shape.Polyps },
        };
        Kit amberStrata = new Kit
        {
            name = "amber strata", organic = new[] { amber, frill }, stone = new[] { honeyStone, sand },
            medium = new[] { DecorShapes.Shape.Shards, DecorShapes.Shape.Cairn, DecorShapes.Shape.Creepers },
            small = new[] { DecorShapes.Shape.Pebbles, DecorShapes.Shape.Shards, DecorShapes.Shape.Creepers },
        };

        Region Zoned(Zone z, Kit k) => new Region { name = z.name, centre = z.centre, kit = k, outside = p => Vector2.Distance(p, z.centre) - z.radius };
        regions = new[]
        {
            new Region { name = "flower field", centre = WorldMapTerrain.FlowerCentre, kit = flower,
                         outside = p => (Oval(p, WorldMapTerrain.FlowerCentre, 95f, 85f) - 0.45f) * 88f },
            new Region { name = "mushroom basin", centre = WorldMapTerrain.MushroomCentre, kit = basin,
                         outside = p => Vector2.Distance(p, WorldMapTerrain.MushroomCentre) - 112f }, // its outskirts colonies reach about 112 m
            new Region { name = "spawn forest", centre = new Vector2(-125f, -110f), kit = forest, outside = p => Box(p, -170f, -80f, -160f, -60f) },
            new Region { name = "south-east forest", centre = new Vector2(142f, -172f), kit = forest, outside = p => Box(p, 95f, 190f, -225f, -120f) },
            new Region { name = "Goo plain", centre = new Vector2(6f, -130f), kit = goo, outside = p => Box(p, -51f, 63f, -238f, -22f) },
            Zoned(West, roseStrata), Zoned(SouthWest, amberStrata), Zoned(SouthEast, amberStrata), Zoned(East, tealStrata), Zoned(NorthEast, tealStrata),
        };
    }

    /// <summary>
    /// Like Excluded, but the flower field and the basin count only from their inner cores (flower oval 0.45, basin 70 m),
    /// so the seam can run up their facing edges: the field's outer meadow and the basin's west flank are the transition
    /// (the basin's outskirts colonies already reach x 10, so the free band is the field's east slope, x -10..10).
    /// The field's petal labyrinth (46 m round its centre) and the Sky Fall foot stay clear.
    /// </summary>
    private bool SeamExcluded(Vector2 p, float margin)
    {
        if (WorldMapTerrain.OverlapsBasiltRavine(p, margin)) return true;
        if (Mathf.Abs(p.x) > 275f - margin * 0.5f || Mathf.Abs(p.y) > 315f - margin * 0.5f) return true;
        if (Vector2.Distance(p, WorldMapTerrain.Spawn) < 30f + margin) return true;
        if (Vector2.Distance(p, WorldMapTerrain.CaveMouth) < WorldMapTerrain.GooMouthRadius + 10f + margin) return true;
        if (WorldMapTerrain.CanyonDistance(p) < 12f + margin) return true;
        if (Vector2.Distance(p, WorldMapTerrain.MushroomCentre) < 70f + margin) return true;
        if (Oval(p, WorldMapTerrain.FlowerCentre, 95f, 85f) < 0.45f) return true;
        if (Vector2.Distance(p, WorldMapTerrain.FlowerCentre) < 44f + margin) return true;
        if (Vector2.Distance(p, new Vector2(-64f, 52f)) < 16f + margin) return true;
        if (p.y > 140f && Mathf.Abs(p.x) < 200f) return true;
        foreach (var route in Routes)
            for (int i = 1; i < route.Length; i++)
                if (WorldMapTerrain.Distance(p, route[i - 1], route[i], out _) < 6f + margin) return true;
        return false;
    }

    /// <summary>The two nearest regions to p (by distance outside them), or false if p is not in a band between two.</summary>
    private bool Seam(Vector2 p, out Region a, out Region b, out float da, out float db)
    {
        a = b = null; da = db = float.MaxValue;
        foreach (Region r in regions)
        {
            float d = r.outside(p);
            if (d < da) { b = a; db = da; a = r; da = d; }
            else if (d < db) { b = r; db = d; }
        }
        // Skip pairs that are really one place (the same kit on both sides).
        if (a == null || b == null || a.kit == b.kit) return false;
        return da > -4f && db < SeamReach;
    }

    /// <summary>Share of the way from region a to region b at this point: 0 at a's edge, 1 at b's.</summary>
    private static float Toward(float da, float db) => Mathf.Clamp01((da + 4f) / Mathf.Max(1f, da + db + 8f));

    private Kit Pick(Region a, Region b, float t) => rng.NextDouble() < t ? b.kit : a.kit;

    private static string PairKey(Region a, Region b) =>
        string.CompareOrdinal(a.name, b.name) < 0 ? a.name + " / " + b.name : b.name + " / " + a.name;

    private void PairCount(Region a, Region b)
    {
        string key = PairKey(a, b);
        seamPairs.TryGetValue(key, out int n);
        seamPairs[key] = n + 1;
    }

    private IEnumerator Seams(List<string> log)
    {
        if (rock == null) MakeLandMaterials();
        Transform keepLand = landGroup;
        landGroup = new GameObject("Seams").transform; // RockPiece parents the swells here
        landGroup.SetParent(transform, false);
        MakeRegions();
        rockNow = null; // swells wear the terrain's own material
        toSeams = true;

        // 1. Swells first: they shape the ground the rest stands on.
        // Long ones run from one region toward the other, so the ground itself leads across the seam.
        for (int tries = 0; nSwells < 64 && tries < 7000; tries++)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-262f, 262f), R(-300f, 290f));
            if (!Seam(p, out Region a, out Region b, out float da, out float db)) continue;
            if (rng.NextDouble() > 1f - db / SeamReach) continue;
            float radius = R(7f, 17f);
            if (Swell(p, radius, Mathf.Min(radius * 0.25f, R(1.4f, 4.4f)), b.centre - a.centre)) { nSwells++; PairCount(a, b); }
        }

        // The seam Daniel named first, flower field to mushroom basin (the field's east slope, under the sky island),
        // gets its own passes before the rest of the world takes the room.
        for (int tries = 0, made = 0; made < 12 && tries < 2000; tries++)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-30f, 30f), R(-25f, 105f));
            if (!Seam(p, out Region a, out Region b, out float da, out float db) || da > 10f) continue;
            if (Trail(p, a, b)) { made++; nTrails++; PairCount(a, b); }
        }
        for (int tries = 0, made = 0; made < 70 && tries < 4000; tries++)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-30f, 30f), R(-25f, 105f));
            if (!Seam(p, out Region a, out Region b, out float da, out float db)) continue;
            if (MixedClump(p, a, b, Toward(da, db))) { made++; nMixed++; PairCount(a, b); }
        }

        // 2. Drift lines: each starts at one region's edge and winds toward the next, downhill where it can.
        for (int tries = 0; nTrails < 48 && tries < 4000; tries++)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-262f, 262f), R(-300f, 290f));
            if (!Seam(p, out Region a, out Region b, out float da, out float db) || da > 10f) continue;
            if (Trail(p, a, b)) { nTrails++; PairCount(a, b); }
        }

        // 3. Mixed clumps through the bands, thickest where the two regions are both near.
        for (int tries = 0; nMixed < 230 && tries < 12000; tries++)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-262f, 262f), R(-300f, 290f));
            if (!Seam(p, out Region a, out Region b, out float da, out float db)) continue;
            if (rng.NextDouble() > 1f - db / SeamReach) continue;
            if (MixedClump(p, a, b, Toward(da, db))) { nMixed++; PairCount(a, b); }
        }

        toSeams = false;
        Transform seamGroup = landGroup;
        landGroup = keepLand;
        long vertices = FlushMerged(seamCells, "Seam decor");
        Transform decor = transform.Find("Seam decor");
        if (decor != null) decor.SetParent(seamGroup, false);
        var pairs = new List<string>();
        foreach (var kv in seamPairs) pairs.Add(kv.Key + " " + kv.Value);
        log.Add("seams: " + nSwells + " swells, " + nMixed + " mixed clumps (" + nMixedPieces + " pieces), " + nTrails + " drift lines (" +
                trailLength.ToString("0") + " m, " + nTrailPieces + " pieces; " + (vertices / 1000) + "k vertices); by seam: " + string.Join(", ", pairs) +
                "; swell misses: " + Reasons(swellWhy));
    }

    /// <summary>The seam region a point lies in, or null (between regions, or before the seams were built). For the sight study.</summary>
    public static string RegionAt(Vector2 p)
    {
        WorldScaleDecor d = Root != null ? Root.GetComponent<WorldScaleDecor>() : null;
        if (d == null || d.regions == null) return null;
        foreach (Region r in d.regions) if (r.outside(p) < 0f) return r.name;
        return null;
    }

    /// <summary>Diagnostics for the capture batch: why points in an area take no seam pieces.</summary>
    public static string ProbeSeams(float x0, float x1, float z0, float z1, float step)
    {
        WorldScaleDecor d = Root != null ? Root.GetComponent<WorldScaleDecor>() : null;
        if (d == null || d.regions == null) return "no decor";
        var why = new Dictionary<string, int>();
        for (float x = x0; x <= x1; x += step)
            for (float z = z0; z <= z1; z += step)
            {
                var p = new Vector2(x, z);
                if (d.SeamExcluded(p, 0f)) { Tally(why, "excluded"); continue; }
                if (!d.Seam(p, out Region a, out Region b, out float da, out float db)) { Tally(why, "not a seam"); continue; }
                d.world.ColumnHeights(new Vector3(x, 0f, z), out float surface, out _, out _);
                bool island = surface > WorldMapTerrain.Height(x, z) + 25f;
                if (!d.Ground(p, out Vector3 g, out Vector3 n)) { Tally(why, island ? "no ground (under island)" : "no ground"); continue; }
                if (n.y < 0.72f) { Tally(why, "steep"); continue; }
                if (d.busy.Contains(Key(x, z))) { Tally(why, "decor cell: " + (d.busyBy.TryGetValue(Key(x, z), out string by) ? by : "new piece")); continue; }
                Tally(why, "free (" + a.name + "/" + b.name + ")" + (island ? " under island" : ""));
            }
        var list = new List<KeyValuePair<string, int>>(why);
        list.Sort((p1, p2) => p2.Value.CompareTo(p1.Value));
        var parts = new List<string>();
        for (int i = 0; i < list.Count && i < 14; i++) parts.Add(list[i].Key + " x" + list[i].Value);
        return string.Join(", ", parts);
    }

    /// <summary>A low, lobed mound draped on the ground: buried rim, soft top, terrain material and collider.</summary>
    private readonly Dictionary<string, int> swellWhy = new Dictionary<string, int>();

    private bool Swell(Vector2 c, float radius, float height, Vector2 along)
    {
        if (SeamExcluded(c, radius * 0.5f)) { Tally(swellWhy, "excluded"); return false; }
        if (!Ground(c, out Vector3 g, out Vector3 n)) { Tally(swellWhy, "no ground"); return false; }
        if (n.y < 0.74f) { Tally(swellWhy, "steep"); return false; }
        // Stretched along the line between the two regions (a few degrees off, so they do not all point the same way).
        float a1 = R(0f, 6.28f), a2 = R(0f, 6.28f), stretch = R(1.3f, 2.4f);
        float turn = -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg + R(-25f, 25f);
        Quaternion spin = Quaternion.Euler(0f, turn, 0f);
        // Bare ground under its body, the inner 60% of the (stretched) footprint: the outer rim is only a few
        // centimetres high, so things there are not buried.
        float body = radius * 0.6f, longR = body * Mathf.Sqrt(stretch) * 1.17f, shortR = body / Mathf.Sqrt(stretch) * 1.17f;
        for (float u = -1f; u <= 1.001f; u += 0.125f)
            for (float v = -1f; v <= 1.001f; v += 0.25f)
            {
                if (u * u + v * v > 1f) continue;
                Vector3 o = spin * new Vector3(u * longR, 0f, v * shortR);
                if (busy.Contains(Key(c.x + o.x, c.y + o.z))) { Tally(swellWhy, "decor cell"); return false; }
            }
        foreach (var (centre, r) in placed)
            if (new Vector2(centre.x - c.x, centre.z - c.y).magnitude < r + longR) { Tally(swellWhy, "placed"); return false; }
        foreach (Collider col in Physics.OverlapCapsule(g + Vector3.up * (body + 0.3f), g + Vector3.up * (body + height + 1f), body, ~0, QueryTriggerInteraction.Ignore))
            if (!IsTerrain(col)) { Tally(swellWhy, "collider"); return false; }
        {
            Vector3 tip = spin * new Vector3(longR, 0f, 0f);
            foreach (Collider col in Physics.OverlapCapsule(g - tip + Vector3.up * (shortR + 0.3f), g + tip + Vector3.up * (shortR + 0.3f), shortR, ~0, QueryTriggerInteraction.Ignore))
                if (!IsTerrain(col)) { Tally(swellWhy, "collider"); return false; }
        }

        const int Rings = 8, Sectors = 30;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        verts.Add(new Vector3(c.x, g.y + height, c.y));
        for (int i = 1; i <= Rings + 1; i++)
        {
            // The last ring is the buried skirt, a little outside the footprint.
            float u = i <= Rings ? i / (float)Rings : 1.12f;
            for (int j = 0; j < Sectors; j++)
            {
                float th = j / (float)Sectors * Mathf.PI * 2f;
                float lobe = 1f + 0.17f * Mathf.Sin(2f * th + a1) + 0.09f * Mathf.Sin(3f * th + a2);
                Vector3 off = spin * new Vector3(Mathf.Cos(th) * stretch, 0f, Mathf.Sin(th) / stretch) * (radius * u * lobe / Mathf.Sqrt(stretch));
                var q = new Vector2(c.x + off.x, c.y + off.z);
                if (!Ground(q, out Vector3 gq, out _)) { Tally(swellWhy, "rim off the ground"); return false; }
                float y;
                if (u > 1f) y = gq.y - 1.6f;
                else
                {
                    float rise = Mathf.Pow(1f - u * u, 1.7f);
                    float ripple = 1f + 0.12f * Mathf.Sin(th * 5f + a2 + u * 3f) * u;
                    // Rest on the ground under each vertex, so the mound follows the slope it sits on.
                    y = gq.y + height * rise * ripple - (1f - rise) * 0.15f;
                }
                verts.Add(new Vector3(q.x, y, q.y));
            }
        }
        for (int j = 0; j < Sectors; j++)
        {
            int j2 = (j + 1) % Sectors;
            tris.Add(0); tris.Add(1 + j2); tris.Add(1 + j);
        }
        for (int i = 0; i < Rings; i++)
            for (int j = 0; j < Sectors; j++)
            {
                int j2 = (j + 1) % Sectors;
                int a = 1 + i * Sectors + j, b = 1 + i * Sectors + j2, a2i = a + Sectors, b2i = b + Sectors;
                tris.Add(a); tris.Add(b); tris.Add(a2i);
                tris.Add(b); tris.Add(b2i); tris.Add(a2i);
            }
        var mesh = new Mesh { name = "Seam swell" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (RockPiece("Swell " + nSwells, mesh) == null) return false;
        Occupy(g, radius * Mathf.Sqrt(stretch) * 0.9f);
        return true;
    }

    /// <summary>One ecotone clump: 3-7 pieces, each from region a's or b's planting by how far across the band it stands.</summary>
    private bool MixedClump(Vector2 p, Region a, Region b, float t)
    {
        if (SeamExcluded(p, 1f) || !Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.75f || !Free(g, 3f)) return false;
        int members = rng.Next(3, 8), got = 0;
        for (int k = 0; k < members * 3 && got < members; k++)
        {
            float d = R(0f, 6.5f), ang = R(0f, 6.28f);
            var q = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * d;
            if (SeamExcluded(q, 0f) || !Ground(q, out Vector3 gq, out Vector3 nq) || nq.y < 0.7f) continue;
            Kit kit = Pick(a, b, t);
            // Size falls off from the clump's middle, and with distance from the piece's own region (its strays are small).
            float home = kit == a.kit ? 1f - t : t;
            float h = R(0.9f, kit.tall) * Mathf.Lerp(1f, 0.55f, d / 6.5f) * Mathf.Lerp(0.5f, 1f, home);
            if (!Free(gq, h)) continue;
            AddMerged(kit.medium[rng.Next(kit.medium.Length)], gq, nq, h, kit.organic[rng.Next(kit.organic.Length)], kit.stone[rng.Next(kit.stone.Length)]);
            got++;
        }
        if (got < 2) return false;
        // A skirt of the small things of both sides.
        for (int k = 0; k < 8; k++)
        {
            float d = R(3f, 8f), ang = R(0f, 6.28f);
            var q = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * d;
            if (SeamExcluded(q, 0f) || !Ground(q, out Vector3 gq, out Vector3 nq) || nq.y < 0.7f) continue;
            float h = R(0.4f, 1.2f);
            if (!Free(gq, h)) continue;
            Kit kit = Pick(a, b, t);
            AddMerged(kit.small[rng.Next(kit.small.Length)], gq, nq, h, kit.organic[rng.Next(kit.organic.Length)], kit.stone[rng.Next(kit.stone.Length)]);
            got++;
        }
        nMixedPieces += got;
        Occupy(g, 4f);
        SeamSpots.Add((PairKey(a, b), g));
        return true;
    }

    /// <summary>A winding ribbon of small decor from region a toward region b, its colours shifting from a's to b's.</summary>
    private bool Trail(Vector2 start, Region a, Region b)
    {
        Vector2 dir = (b.centre - start).normalized;
        float seed = R(0f, 100f), widthSeed = R(0f, 100f);
        var steps = new List<(Vector3 g, Vector3 n, Vector2 side)>();
        Vector2 p = start;
        const float Step = 1.8f;
        for (int i = 0; i < 90; i++)
        {
            if (SeamExcluded(p, 0f) || !Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.72f) break;
            if (b.outside(p) < -6f) break; // a few metres into the next region, then it ends
            steps.Add((g, n, new Vector2(-dir.y, dir.x)));
            // Downhill, from the ground either side.
            Vector2 down = Vector2.zero;
            if (Ground(p + new Vector2(3f, 0f), out Vector3 gx1, out _) && Ground(p - new Vector2(3f, 0f), out Vector3 gx0, out _) &&
                Ground(p + new Vector2(0f, 3f), out Vector3 gz1, out _) && Ground(p - new Vector2(0f, 3f), out Vector3 gz0, out _))
                down = -new Vector2(gx1.y - gx0.y, gz1.y - gz0.y);
            Vector2 toB = (b.centre - p).normalized;
            Vector2 want = toB * 0.6f + (down.sqrMagnitude > 0.01f ? down.normalized * 0.4f : Vector2.zero);
            // Meander: a slow turn from noise, so the line never runs straight.
            want = Rotate(want.normalized, (Mathf.PerlinNoise(seed + i * 0.09f, 3.3f) - 0.5f) * 110f);
            dir = Vector2.Lerp(dir, want, 0.3f).normalized;
            p += dir * Step;
        }
        if (steps.Count < 14) return false;

        var pieces = new List<(DecorShapes.Shape shape, Vector3 g, Vector3 n, float h, Material o, Material st)>();
        for (int i = 0; i < steps.Count; i++)
        {
            float s = i / (float)(steps.Count - 1);
            // Width swells and pinches along the line; a few gaps break it up.
            float width = 1f + 3f * Mathf.PerlinNoise(widthSeed + i * 0.13f, 7.1f);
            if (Mathf.PerlinNoise(widthSeed + i * 0.21f, 1.9f) < 0.18f) continue;
            int count = 2 + (rng.NextDouble() < 0.6 ? 1 : 0) + (width > 2.4f ? 1 : 0);
            var (g, _, side) = steps[i];
            for (int k = 0; k < count; k++)
            {
                Vector2 q = new Vector2(g.x, g.z) + side * R(-width, width) + new Vector2(side.y, -side.x) * R(-1f, 1f);
                if (!Ground(q, out Vector3 gq, out Vector3 nq) || nq.y < 0.7f) continue;
                // Knee to head high, with a taller stem now and then: big enough to read as a line from across the seam.
                Kit near = s < 0.5f ? a.kit : b.kit;
                bool tall = rng.NextDouble() < 0.22;
                float h = tall ? R(2f, Mathf.Max(2.6f, near.tall * 0.75f)) : R(0.7f, 1.9f);
                if (!Free(gq, h)) continue;
                bool crowded = false;
                foreach (var other in pieces)
                    if ((other.g - gq).sqrMagnitude < Mathf.Pow((other.h + h) * 0.4f, 2f)) { crowded = true; break; }
                if (crowded) continue;
                // Colour: the first region's at the start, the second's at the end, mixed in between.
                Kit kit = rng.NextDouble() < Mathf.SmoothStep(0f, 1f, s) ? b.kit : a.kit;
                var shapes = tall ? kit.medium : kit.small;
                pieces.Add((shapes[rng.Next(shapes.Length)], gq, nq, h, kit.organic[rng.Next(kit.organic.Length)], kit.stone[rng.Next(kit.stone.Length)]));
            }
        }
        if (pieces.Count < 16) return false;
        foreach (var piece in pieces) AddMerged(piece.shape, piece.g, piece.n, piece.h, piece.o, piece.st);
        int made = pieces.Count;
        for (int i = 0; i < steps.Count; i += 3) busy.Add(Key(steps[i].g.x, steps[i].g.z));
        SeamSpots.Add((PairKey(a, b), steps[steps.Count / 2].g));
        nTrailPieces += made;
        trailLength += steps.Count * Step;
        return true;
    }
}
