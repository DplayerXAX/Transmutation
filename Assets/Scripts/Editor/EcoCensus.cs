using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Request-file census of Scene_World's creatures while Play runs (no menu). Write a number of seconds to
/// Temp/EcoCensus.request, then start Play (or let StallCapture start it): after that many seconds of Play it writes
/// Logs/EcoCensus.txt with every creature (asleep ones too) by type and by region, plus a 40 m grid of positions.
/// </summary>
[InitializeOnLoad]
public static class EcoCensus
{
    private const string Request = "Temp/EcoCensus.request", Report = "Logs/EcoCensus.txt";
    private static double at = -1;

    static EcoCensus()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += c => { if (c == PlayModeStateChange.EnteredPlayMode) at = -1; };
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || !File.Exists(Request)) return;
        if (at < 0)
        {
            at = EditorApplication.timeSinceStartup + (double.TryParse(File.ReadAllText(Request).Trim(), out double s) ? s : 20.0);
            return;
        }
        if (EditorApplication.timeSinceStartup < at) return;
        File.Delete(Request);
        Write();
    }

    public static string RegionOf(Vector3 p)
    {
        var q = new Vector2(p.x, p.z);
        if (p.y > 60f) return "sky";
        Vector3 gooLow = WorldMapTerrain.GooOffset + WorldMapTerrain.GooLower, gooHigh = WorldMapTerrain.GooOffset + WorldMapTerrain.GooUpper;
        if (p.y < -6f && p.x > gooLow.x && p.x < gooHigh.x && p.z > gooLow.z && p.z < gooHigh.z) return "goo cave";
        if (p.y < -12f) return "underground";
        if (Vector2.Distance(q, WorldMapTerrain.Spawn) < 45f) return "spawn";
        if (Vector2.Distance(q, WorldMapTerrain.FlowerCentre) < 70f) return "flower field";
        if (Vector2.Distance(q, WorldMapTerrain.MushroomCentre) < WorldMapTerrain.MushroomRadius + 5f) return "mushroom basin";
        if (Vector2.Distance(q, WorldMapTerrain.SpireSpot) < 60f) return "tower";
        if (WorldMapTerrain.CanyonDistance(q) < 20f) return "canyon";
        string ns = p.z > 120f ? "north" : p.z < -60f ? "south" : "mid";
        string ew = p.x > 60f ? "east" : p.x < -100f ? "west" : "centre";
        return ns + "-" + ew;
    }

    private static void Write()
    {
        var all = Object.FindObjectsByType<Creature>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.gameObject.scene.IsValid()).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("Eco census " + System.DateTime.Now + "  creatures " + all.Count);
        sb.AppendLine("By type (active/total):");
        foreach (var g in all.GroupBy(c => c.GetType().Name).OrderByDescending(g => g.Count()))
            sb.AppendLine("  " + g.Key.PadRight(24) + g.Count(c => c.isActiveAndEnabled) + "/" + g.Count());
        sb.AppendLine("By region:");
        foreach (var r in all.GroupBy(c => RegionOf(c.transform.position)).OrderBy(r => r.Key))
            sb.AppendLine("  " + r.Key.PadRight(16) + string.Join(", ", r.GroupBy(c => c.GetType().Name).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
        sb.AppendLine("Grid (40 m cells, surface only, y > -12):");
        foreach (var cell in all.Where(c => c.transform.position.y > -12f && c.transform.position.y < 60f)
                     .GroupBy(c => (Mathf.FloorToInt(c.transform.position.x / 40f), Mathf.FloorToInt(c.transform.position.z / 40f)))
                     .OrderBy(c => c.Key.Item2).ThenBy(c => c.Key.Item1))
            sb.AppendLine("  (" + cell.Key.Item1 * 40 + "," + cell.Key.Item2 * 40 + ") " + string.Join(", ", cell.GroupBy(c => c.GetType().Name).Select(g => g.Key + " " + g.Count())));
        sb.AppendLine("Water: volumes " + WaterSystem.Volumes.Count + ", near water " + WaterSystem.NearWater.Count + " (" +
                      string.Join(", ", WaterSystem.NearWater.GroupBy(c => c.GetType().Name).OrderByDescending(g => g.Count()).Take(6).Select(g => g.Key + " " + g.Count())) + ")");
        foreach (var v in WaterSystem.Volumes.OrderByDescending(v => v.WaterBounds.size.sqrMagnitude).Take(6))
            sb.AppendLine("  " + v.GetType().Name + " " + ((v as Component) != null ? ((Component)v).name : "") + " size " + v.WaterBounds.size.ToString("0") + " at " + v.WaterBounds.center.ToString("0"));
        File.WriteAllText(Report, sb.ToString());
    }
}
