using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch map of where Scene_World has decoration (isolated copy only): -executeMethod WorldDecorSurvey.Run.
/// Enters Play, waits for the world, then sorts every renderer that is not terrain, sky, player or a creature by size
/// (small under 1.5 m, medium to 12 m, large to 40 m, giant beyond) and writes a top-down map,
/// ArtCaptures/WorldScale/decor_map.png (1 px = 1 m, north up; grey = ground height, green/yellow/orange/red dots =
/// small/medium/large/giant), plus Logs/DecorSurvey.txt (counts per 40 m cell). Instanced flora (lilies) is not seen.
/// </summary>
[InitializeOnLoad]
public static class WorldDecorSurvey
{
    private const string Key = "WorldDecorSurvey.Active";
    private static bool subscribed;
    private static double started = -1;

    static WorldDecorSurvey() { if (SessionState.GetBool(Key, false)) Subscribe(); }

    public static void Run()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        SessionState.SetBool(Key, true);
        Subscribe();
        EditorApplication.EnterPlaymode();
    }

    private static void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup > 900) { File.WriteAllText("Logs/DecorSurvey.txt", "TIMEOUT"); EditorApplication.Exit(2); }
        if (!EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (started < 0) started = now;
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        if ((world == null || !world.GenerationComplete || now - started < 20) && now - started < 300) return;
        try { Survey(world); }
        catch (System.Exception e) { File.WriteAllText("Logs/DecorSurvey.txt", e.ToString()); }
        SessionState.SetBool(Key, false);
        EditorApplication.Exit(0);
    }

    private static void Survey(ProceduralWorld world)
    {
        const int X0 = -280, Z0 = -320, W = 560, H = 640, Cell = 40;
        var player = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        var counts = new int[W / Cell, H / Cell, 4];
        var dots = new List<(Vector3 p, int size)>();
        var byGroup = new Dictionary<string, int[]>();
        int skipped = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is SkinnedMeshRenderer && r.GetComponentInParent<Creature>(true) != null) { skipped++; continue; }
            Transform t = r.transform;
            if (world != null && t.IsChildOf(world.transform)) { skipped++; continue; }
            if (player != null && t.IsChildOf(player.transform)) { skipped++; continue; }
            if (r.GetComponentInParent<Creature>(true) != null) { skipped++; continue; }
            if (r.GetComponentInParent<Camera>(true) != null) { skipped++; continue; }
            Bounds b = r.bounds;
            float extent = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (extent > 400f || extent < 0.05f) { skipped++; continue; }
            int size = extent < 1.5f ? 0 : extent < 12f ? 1 : extent < 40f ? 2 : 3;
            Vector3 c = b.center;
            int cx = Mathf.FloorToInt((c.x - X0) / Cell), cz = Mathf.FloorToInt((c.z - Z0) / Cell);
            if (cx < 0 || cz < 0 || cx >= W / Cell || cz >= H / Cell) continue;
            counts[cx, cz, size]++;
            dots.Add((c, size));
            Transform top = t; while (top.parent != null) top = top.parent;
            if (!byGroup.TryGetValue(top.name, out var g)) byGroup[top.name] = g = new int[4];
            g[size]++;
        }

        // Map: ground height in grey, decor dots on top.
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        var pixels = new Color32[W * H];
        for (int z = 0; z < H; z++)
            for (int x = 0; x < W; x++)
            {
                float surface = 0f;
                if (world != null) world.ColumnHeights(new Vector3(X0 + x + 0.5f, 0f, Z0 + z + 0.5f), out surface, out _, out _);
                byte v = (byte)Mathf.Clamp(40 + (surface + 40f) * 1.3f, 20, 200);
                bool grid = x % Cell == 0 || z % Cell == 0;
                pixels[z * W + x] = grid ? new Color32((byte)(v + 25), (byte)(v + 25), (byte)(v + 40), 255) : new Color32(v, v, v, 255);
            }
        Color32[] colours = { new Color32(80, 230, 90, 255), new Color32(250, 220, 60, 255), new Color32(255, 140, 40, 255), new Color32(255, 40, 60, 255) };
        foreach (var (p, size) in dots.OrderBy(d => d.size))
        {
            int px = Mathf.RoundToInt(p.x - X0), pz = Mathf.RoundToInt(p.z - Z0), rad = size == 0 ? 0 : size;
            for (int dz = -rad; dz <= rad; dz++)
                for (int dx = -rad; dx <= rad; dx++)
                {
                    int x = px + dx, z = pz + dz;
                    if (x >= 0 && z >= 0 && x < W && z < H) pixels[z * W + x] = colours[size];
                }
        }
        tex.SetPixels32(pixels); tex.Apply();
        Directory.CreateDirectory("ArtCaptures/WorldScale");
        File.WriteAllBytes("ArtCaptures/WorldScale/decor_map.png", tex.EncodeToPNG());

        var sb = new StringBuilder();
        sb.AppendLine("Decor survey, renderers by size (small <1.5 m, medium <12, large <40, giant). Skipped (terrain, creatures, player, particles): " + skipped);
        sb.AppendLine("Totals: small " + dots.Count(d => d.size == 0) + ", medium " + dots.Count(d => d.size == 1) + ", large " + dots.Count(d => d.size == 2) + ", giant " + dots.Count(d => d.size == 3));
        sb.AppendLine();
        sb.AppendLine("Per 40 m cell, north at top; each cell 'medium+large+giant' (small in brackets when > 0). x from " + X0 + ", z from " + Z0 + ".");
        for (int cz = H / Cell - 1; cz >= 0; cz--)
        {
            sb.Append((Z0 + cz * Cell).ToString().PadLeft(5)).Append(' ');
            for (int cx = 0; cx < W / Cell; cx++)
            {
                int big = counts[cx, cz, 1] + counts[cx, cz, 2] + counts[cx, cz, 3];
                sb.Append(big.ToString().PadLeft(5));
            }
            sb.AppendLine();
        }
        sb.Append("      ");
        for (int cx = 0; cx < W / Cell; cx++) sb.Append((X0 + cx * Cell).ToString().PadLeft(5));
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine("By root group (small, medium, large, giant):");
        foreach (var kv in byGroup.OrderByDescending(k => k.Value.Sum()))
            sb.AppendLine("  " + kv.Key + ": " + string.Join(", ", kv.Value));
        File.WriteAllText("Logs/DecorSurvey.txt", sb.ToString());
    }
}
