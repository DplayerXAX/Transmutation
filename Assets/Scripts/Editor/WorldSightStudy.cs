using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Sight study for Scene_World (2026-12-06; Daniel: "outside the caves and the flower field the player sees a whole
/// region at a glance, so it does not feel like a region"). From standpoints at eye height it casts a ray to every
/// 4 m ground cell and records which cells are in view (nothing with a collider in between), then writes one map per
/// standpoint (ArtCaptures/WorldSight/*.png) and, per standpoint, how much of each region is in view.
/// Called by WorldScaleCapture with -sightOnly, in Play after the world and the scale decor are built.
/// Plants without colliders do not block a ray, so foliage cover is under-counted; terrain and rock are exact.
/// </summary>
public static class WorldSightStudy
{
    private const float Cell = 4f, Eye = 1.75f, TargetUp = 1.5f;
    private const float X0 = -280f, X1 = 280f, Z0 = -320f, Z1 = 320f;
    private const string OutDir = "ArtCaptures/WorldSight";

    private static readonly (string name, Vector2 at)[] Stands =
    {
        ("spawn", WorldMapTerrain.Spawn),
        ("spawn_exit", WorldMapTerrain.SpawnExit),
        ("flower_east", new Vector2(-10f, 50f)),
        ("flower_west", new Vector2(-110f, 60f)),
        ("basin_rim_west", new Vector2(65f, 45f)),
        ("basin_floor", WorldMapTerrain.MushroomCentre),
        ("goo_plain", new Vector2(6f, -130f)),
        ("west_zone", new Vector2(-188f, 45f)),
        ("east_zone", new Vector2(192f, -72f)),
        ("south_east_forest", new Vector2(142f, -172f)),
    };

    /// <summary>The ground (any collider) under a point; under the sky island, the ground below it, not its top.</summary>
    public static bool Ground(Vector2 p, out float y)
    {
        float generated = WorldMapTerrain.Height(p.x, p.y);
        var hits = Physics.RaycastAll(new Vector3(p.x, 260f, p.y), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore);
        y = float.MinValue;
        foreach (var h in hits)
            if (h.point.y < generated + 25f && h.point.y > y) y = h.point.y;
        return y > float.MinValue;
    }

    private static string RegionOf(Vector2 p, float ground)
    {
        if (p.y > 140f && Mathf.Abs(p.x) < 200f) return "north ruins";
        string r = WorldScaleDecor.RegionAt(p);
        if (r != null) return r;
        return ground > 20f ? "mountain" : "between";
    }

    public static void Run(List<string> log)
    {
        Directory.CreateDirectory(OutDir);
        int nx = Mathf.RoundToInt((X1 - X0) / Cell), nz = Mathf.RoundToInt((Z1 - Z0) / Cell);
        var ground = new float[nx, nz];
        var region = new string[nx, nz];
        var has = new bool[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                var p = new Vector2(X0 + (i + 0.5f) * Cell, Z0 + (k + 0.5f) * Cell);
                has[i, k] = Ground(p, out ground[i, k]);
                region[i, k] = has[i, k] ? RegionOf(p, ground[i, k]) : null;
            }
        var regionNames = new List<string>();
        foreach (string r in region) if (r != null && !regionNames.Contains(r)) regionNames.Add(r);
        var total = new Dictionary<string, int>();
        foreach (string r in region) if (r != null) { total.TryGetValue(r, out int n); total[r] = n + 1; }

        foreach (var (name, at) in Stands)
        {
            if (!Ground(at, out float g0)) { log.Add("sight " + name + ": no ground"); continue; }
            Vector3 eye = new Vector3(at.x, g0 + Eye, at.y);
            string home = RegionOf(at, g0);
            var seen = new bool[nx, nz];
            var count = new Dictionary<string, int>();
            float far = 0f;
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    if (!has[i, k]) continue;
                    var t = new Vector3(X0 + (i + 0.5f) * Cell, ground[i, k] + TargetUp, Z0 + (k + 0.5f) * Cell);
                    Vector3 to = t - eye;
                    float d = to.magnitude;
                    if (d < 1f || !Physics.Raycast(eye, to / d, d - 0.6f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        seen[i, k] = true;
                        count.TryGetValue(region[i, k], out int n);
                        count[region[i, k]] = n + 1;
                        if (region[i, k] != "mountain") far = Mathf.Max(far, d);
                    }
                }
            var parts = new List<string>();
            foreach (string r in regionNames)
            {
                count.TryGetValue(r, out int n);
                if (n == 0 || r == "mountain") continue;
                parts.Add(r + " " + Mathf.RoundToInt(100f * n / total[r]) + "%");
            }
            log.Add("sight " + name + " (in " + home + ", eye y " + eye.y.ToString("0") + ", farthest floor cell seen " + far.ToString("0") + " m): " + string.Join(", ", parts));
            Draw(name, at, nx, nz, ground, region, has, seen);
        }
    }

    private static Color Tint(string r)
    {
        switch (r)
        {
            case null: return Color.black;
            case "mountain": return new Color(0.16f, 0.17f, 0.2f);
            case "between": return new Color(0.09f, 0.09f, 0.1f);
            case "north ruins": return new Color(0.25f, 0.22f, 0.15f);
            case "flower field": return new Color(0.35f, 0.25f, 0.5f);
            case "mushroom basin": return new Color(0.5f, 0.3f, 0.2f);
            case "spawn forest": return new Color(0.15f, 0.35f, 0.3f);
            case "south-east forest": return new Color(0.15f, 0.3f, 0.35f);
            case "Goo plain": return new Color(0.3f, 0.4f, 0.15f);
        }
        float h = (r.GetHashCode() & 0xffff) / 65535f;
        return Color.HSVToRGB(h, 0.45f, 0.4f);
    }

    private static void Draw(string name, Vector2 at, int nx, int nz, float[,] ground, string[,] region, bool[,] has, bool[,] seen)
    {
        const int S = 2; // pixels per cell
        var tex = new Texture2D(nx * S, nz * S, TextureFormat.RGB24, false);
        var px = new Color[nx * S * nz * S];
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                Color c = Tint(region[i, k]);
                if (has[i, k]) c *= Mathf.Lerp(0.7f, 1.3f, Mathf.InverseLerp(-30f, 40f, ground[i, k]));
                if (seen[i, k]) c = Color.Lerp(c, new Color(1f, 0.6f, 0.2f), 0.75f);
                for (int a = 0; a < S; a++)
                    for (int b = 0; b < S; b++)
                        px[(k * S + b) * nx * S + i * S + a] = c;
            }
        int si = Mathf.RoundToInt((at.x - X0) / Cell), sk = Mathf.RoundToInt((at.y - Z0) / Cell);
        for (int a = -3; a <= 3; a++)
            for (int b = -3; b <= 3; b++)
            {
                int x = si * S + a, y = sk * S + b;
                if (x >= 0 && y >= 0 && x < nx * S && y < nz * S) px[y * nx * S + x] = Color.white;
            }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
