using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The mushroom basin level in Scene_World ("plant your way out", Daniel 2026-12-05). The basin floor is about 27 m
/// below a shelf all round; getting out takes two creature uses: a lower gate (a planted Mushroom Tree's bounce cap,
/// or goo-coated hands from the Recycle colony by the lake) and an upper gate (a carried BounceShroom, or a jump
/// boosted by Mushroom Essence). Everything is saved in the scene under "06e Basin level" (under "06 Mushroom basin");
/// marcus's pieces that would be ready-made stairs are switched off, not deleted.
/// Request file, no menu: Temp/BasinLevel.request with Scene_World open, result in Temp/BasinLevel.status.
/// Batch: -executeMethod WorldBasinLevel.Batch -basinLevel "probe" (result in Logs/BasinLevel.status).
/// Commands: state, probe, build, check, capture, save, restore. Design: World/README.md, "Mushroom basin level".
/// </summary>
[InitializeOnLoad]
public static partial class WorldBasinLevel
{
    private const string Request = "Temp/BasinLevel.request", Status = "Temp/BasinLevel.status";
    private const string GroupName = "06e Basin level (2026-12-05)", ParentName = "06 Mushroom basin";
    private static readonly Vector2 Centre = new Vector2(125f, 40f);

    static WorldBasinLevel() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling) return;
        string command = File.ReadAllText(Request).Trim();
        if (EditorApplication.isPlayingOrWillChangePlaymode && command != "greens" && !command.StartsWith("find:") && !command.StartsWith("play")) return;
        File.Delete(Request);
        File.WriteAllText(Status, Run(SceneManager.GetActiveScene(), command));
    }

    public static void Batch()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-basinLevel");
        string command = i >= 0 && i + 1 < args.Length ? args[i + 1] : "state";
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity", OpenSceneMode.Single);
        File.WriteAllText("Logs/BasinLevel.status", Run(scene, command));
    }

    private static string Run(Scene scene, string command)
    {
        var log = new List<string>();
        try
        {
            if (!scene.path.EndsWith("Scene_World.unity") && command != "greens" && !command.StartsWith("find:") && !command.StartsWith("play")) return "open Scene_World first";
            if (command == "play") { EditorApplication.isPlaying = true; return "OK play (entering)"; }
            if (command == "playstop") { EditorApplication.isPlaying = false; return "OK playstop"; }
            if (command == "playshots") { Capture(log); return "OK playshots" + System.Environment.NewLine + string.Join(System.Environment.NewLine, log); }
            if (command.StartsWith("find:")) { Find(command.Substring(5), log); return "OK " + command + System.Environment.NewLine + string.Join(System.Environment.NewLine, log); }
            if (command == "greens") { Greens(log); return "OK greens" + System.Environment.NewLine + string.Join(System.Environment.NewLine, log); }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "busy: Play mode";
            foreach (string c in command.Split(' '))
            {
                if (c == "state") log.Add("dirty " + scene.isDirty);
                else if (c == "probe") Probe(log);
                else if (c == "build") Build(scene, log);
                else if (c == "check") Check(scene, log);
                else if (c == "maze") Maze(scene, log);
                else if (c == "paths") Paths(scene, log);
                else if (c == "fallbackprobe") FallbackProbe(log);
                else if (c == "fallback") BuildFallback(scene, log);
                else if (c == "fallbackcheck") CheckFallback(scene, log, MaxRise + 0.15f);
                else if (c.StartsWith("fallbackcheck:")) CheckFallback(scene, log, float.Parse(c.Substring(14), System.Globalization.CultureInfo.InvariantCulture));
                else if (c == "fallbackrestore") RemoveFallback(scene, log);
                else if (c == "colours") { EnsureTerrain(log); Colours(scene, log); }
                else if (c == "recolour") Recolour(scene, log);
                else if (c == "floaters") Floaters(scene, log, false);
                else if (c == "ground") Floaters(scene, log, true);
                else if (c.StartsWith("ray:")) Rays(c.Substring(4), log);
                else if (c == "stemcheck") Stems(scene, log, false);
                else if (c == "debuggiants") DebugGiants(scene, log);
                else if (c == "debugmissing") DebugMissing(scene, log);
                else if (c.StartsWith("debugstem:")) DebugStem(c.Substring(10), scene, log);
                else if (c == "stemfix") Stems(scene, log, true);
                else if (c == "capture") Capture(log);
                else if (c == "save") { AssetDatabase.SaveAssets(); log.Add("saved " + EditorSceneManager.SaveScene(scene)); }
                else if (c == "restore") Restore(scene, log);
                else log.Add("unknown " + c);
            }
            return "OK " + command + "\n" + string.Join("\n", log);
        }
        catch (System.Exception e) { return "error " + command + "\n" + string.Join("\n", log) + "\n" + e; }
    }

    // ---------------- Terrain ----------------

    private static ProceduralWorld world;

    private static void EnsureTerrain(List<string> log)
    {
        world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (world == null) { log.Add("no ProceduralWorld"); return; }
        bool had = world.LayoutReady && world.transform.childCount > 0;
        if (!had) typeof(ProceduralWorld).GetMethod("PreviewInEditor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(world, null);
        Physics.SyncTransforms();
        log.Add("terrain chunks " + world.transform.childCount + " complete " + world.GenerationComplete);
    }

    /// <summary>Highest terrain surface at (x, z) below <paramref name="from"/>.</summary>
    private static bool Ground(float x, float z, out RaycastHit hit, float from = 40f)
    {
        hit = default;
        if (world == null) return false;
        return Physics.Raycast(new Vector3(x, from, z), Vector3.down, out hit, from + 120f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Any collider (terrain, caps, rocks) below a point.</summary>
    private static bool Standable(Vector3 from, out RaycastHit hit, float down = 60f) =>
        Physics.Raycast(from, Vector3.down, out hit, down, ~0, QueryTriggerInteraction.Ignore);

    private static Vector2 Polar(float angleDeg, float r) =>
        Centre + new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad)) * r;

    /// <summary>Radial height profiles round the basin, to place the gates on the real wall.</summary>
    private static void Probe(List<string> log)
    {
        EnsureTerrain(log);
        for (int a = 0; a < 360; a += 15)
        {
            var sb = new StringBuilder("a" + a + ":");
            for (float r = 50f; r <= 104f; r += 3f)
            {
                Vector2 p = Polar(a, r);
                sb.Append(Ground(p.x, p.y, out RaycastHit h) ? " " + h.point.y.ToString("0") : " -");
            }
            log.Add(sb.ToString());
        }
        log.Add("(r 50..104 step 3)");
        var floor = new StringBuilder("floor grid x 70..180 step 10, z -20..100 step 10:\n");
        for (float z = 100f; z >= -20f; z -= 10f)
        {
            for (float x = 70f; x <= 180f; x += 10f)
                floor.Append(Ground(x, z, out RaycastHit h) ? h.point.y.ToString("0").PadLeft(5) : "    -");
            floor.Append("   z" + z + "\n");
        }
        log.Add(floor.ToString());
    }
}
